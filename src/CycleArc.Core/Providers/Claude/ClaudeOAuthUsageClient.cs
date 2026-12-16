using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using CycleArc.Services;

namespace CycleArc.Providers.Claude;

/// <summary>Read-only first-party quota requests using Desktop-owned access credentials.
/// Never refreshes or writes credentials, follows redirects, sends model input, or reads cookies.</summary>
public sealed class ClaudeOAuthUsageClient : IClaudeLiveUsageClient
{
    private static readonly HttpClient SharedClient = new(new HttpClientHandler
        { AllowAutoRedirect = false, UseCookies = false }) { Timeout = Timeout.InfiniteTimeSpan };
    private readonly IClaudeDesktopCredentialSource _credentials;
    private readonly HttpClient _http;
    private readonly IClock _clock;
    public ClaudeOAuthUsageClient(IClaudeDesktopCredentialSource credentials, HttpClient? http = null, IClock? clock = null)
    { _credentials = credentials; _http = http ?? SharedClient; _clock = clock ?? SystemClock.Instance; }

    public async Task<ClaudeLiveUsageResponse> FetchAsync(ClaudeConnectionBinding binding, CancellationToken token)
    {
        using var bounded = CancellationTokenSource.CreateLinkedTokenSource(token);
        bounded.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            var credentials = _credentials.Read(_clock.UtcNow);
            if (credentials.Credentials.Count == 0) return new(null, credentials.Failure ?? "claude-live-auth-required");
            var mismatch = false;
            var sawExpired = false;
            var attempted = false;
            foreach (var credential in credentials.Credentials.Take(4))
            {
                if (credential.ExpiresAt <= _clock.UtcNow) { sawExpired = true; continue; }
                attempted = true;
                using var profileReply = await SendAsync("profile", credential.AccessToken, bounded.Token).ConfigureAwait(false);
                if (profileReply.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden) continue;
                if (!profileReply.IsSuccessStatusCode) return Failure(profileReply);
                using var profile = await ReadAsync(profileReply, bounded.Token).ConfigureAwait(false);
                var identity = ParseIdentity(profile.RootElement);
                if (!ClaudeIdentityBinding.Matches(identity, binding)) { mismatch = true; continue; }
                using var usageReply = await SendAsync("usage", credential.AccessToken, bounded.Token).ConfigureAwait(false);
                if (!usageReply.IsSuccessStatusCode) return Failure(usageReply);
                using var usage = await ReadAsync(usageReply, bounded.Token).ConfigureAwait(false);
                var sample = ParseUsage(usage.RootElement, _clock.UtcNow);
                return new(sample);
            }
            return new(null, mismatch ? "claude-live-identity-mismatch"
                : !attempted && sawExpired ? ClaudeDesktopSession.ExpiredFailure : "claude-live-auth-required");
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or HttpRequestException
            or OperationCanceledException or JsonException or InvalidOperationException or FormatException or ArgumentException or KeyNotFoundException)
        { return new(null, ex is JsonException or InvalidDataException or FormatException or InvalidOperationException or KeyNotFoundException
            ? "claude-live-unavailable" : "claude-live-request-failed"); }
    }

    private async Task<HttpResponseMessage> SendAsync(string resource, string accessToken, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.anthropic.com/api/oauth/" + resource);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.Add("anthropic-beta", "oauth-2025-04-20");
        request.Headers.Accept.Add(new("application/json"));
        request.Headers.CacheControl = new() { NoCache = true };
        request.Headers.UserAgent.ParseAdd("CycleArc/0.5.9");
        return await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
    }

    private ClaudeLiveUsageResponse Failure(HttpResponseMessage response)
    {
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
            return new(null, "claude-live-rate-limited", response.Headers.RetryAfter?.Date
                ?? _clock.UtcNow.Add(response.Headers.RetryAfter?.Delta ?? TimeSpan.FromMinutes(1)));
        return new(null, response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
            ? "claude-live-auth-required" : "claude-live-request-failed");
    }

    private static async Task<JsonDocument> ReadAsync(HttpResponseMessage response, CancellationToken token)
    {
        const int limit = 65536;
        if (response.Content.Headers.ContentLength > limit) throw new InvalidDataException("Oversized Claude response.");
        await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        using var data = new MemoryStream();
        var buffer = new byte[4096];
        int read;
        while ((read = await stream.ReadAsync(buffer, token).ConfigureAwait(false)) != 0)
        {
            if (data.Length + read > limit) throw new InvalidDataException("Oversized Claude response.");
            data.Write(buffer, 0, read);
        }
        return JsonDocument.Parse(data.ToArray(), new JsonDocumentOptions { MaxDepth = 16 });
    }

    public static ClaudeAuthentication ParseIdentity(JsonElement root)
    {
        Object(root);
        var account = root.GetProperty("account"); Object(account);
        var organization = root.GetProperty("organization"); Object(organization);
        var email = Text(account, "email", 320) ?? Text(account, "email_address", 320);
        var org = Text(organization, "uuid", 200);
        if (string.IsNullOrWhiteSpace(email) || !Guid.TryParseExact(org, "D", out _)) throw new InvalidDataException("Invalid Claude identity.");
        var plan = account.TryGetProperty("has_claude_max", out var max) && max.ValueKind == JsonValueKind.True ? "max"
            : account.TryGetProperty("has_claude_pro", out var pro) && pro.ValueKind == JsonValueKind.True ? "pro" : null;
        return new(ClaudeAuthStatus.SignedIn, email, plan, ClaudeIdentity.StableFingerprint(email, org), org);
    }

    public static ClaudeLiveUsageSample ParseUsage(JsonElement root, DateTimeOffset observedAt)
    {
        Object(root);
        var sample = new ClaudeLiveUsageSample(observedAt, Window(root, "five_hour"), Window(root, "seven_day"));
        try { sample = sample with { ExtraUsage = ExtraUsage(root, observedAt) }; }
        catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException or FormatException
            or KeyNotFoundException or ArgumentException)
        { sample = sample with { ExtraUsageFailure = "claude-extra-usage-unavailable" }; }
        try { sample = sample with { ResetCredits = ClaudeResetCreditInventory.Parse(root, observedAt) }; }
        catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException or FormatException
            or KeyNotFoundException or ArgumentException or OverflowException)
        { sample = sample with { ResetCreditsFailure = "claude-reset-credits-unavailable" }; }
        // Optional: an unreadable or unexpected list shows no per-model row, never a failed check.
        try { sample = sample with { ModelLimits = ModelLimits(root, sample.SevenDay) }; }
        catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException or FormatException
            or KeyNotFoundException or ArgumentException or OverflowException)
        { sample = sample with { ModelLimits = null }; }
        if (!ClaudeLiveUsageCollector.ValidSample(sample, observedAt)) throw new InvalidDataException("Invalid Claude usage.");
        return sample;
    }

    private static ClaudeExtraUsage? ExtraUsage(JsonElement root, DateTimeOffset observedAt)
    {
        if (!root.TryGetProperty("extra_usage", out var value) || value.ValueKind == JsonValueKind.Null) return null;
        Object(value);
        if (!value.TryGetProperty("is_enabled", out var enabled)
            || enabled.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new InvalidDataException("Invalid Claude extra usage.");
        // The installed official client schema requires nullable amounts and
        // utilization. Its display treats an explicit null monthly_limit as
        // unlimited only when enabled; missing fields do not establish that state.
        var rawLimit = NullableAmount(value, "monthly_limit");
        var rawUsed = NullableAmount(value, "used_credits");
        if (!value.TryGetProperty("utilization", out var utilization))
            throw new InvalidDataException("Missing Claude extra usage utilization.");
        double? usedPercentage = null;
        if (utilization.ValueKind != JsonValueKind.Null)
        {
            if (utilization.ValueKind != JsonValueKind.Number || !utilization.TryGetDouble(out var percent)
                || !double.IsFinite(percent) || percent < 0)
                throw new InvalidDataException("Invalid Claude extra usage utilization.");
            usedPercentage = percent;
        }
        // Official Claude Code's currency formatter uses minor units, except
        // JPY/KRW/VND, and its extra-usage display defaults omitted/null currency to USD.
        var currency = (Text(value, "currency", 3) ?? "USD").ToUpperInvariant();
        if (currency.Length != 3 || currency.Any(c => c is < 'A' or > 'Z'))
            throw new InvalidDataException("Invalid Claude extra usage currency.");
        var divisor = currency is "JPY" or "KRW" or "VND" ? 1m : 100m;
        return new(enabled.GetBoolean(), rawUsed / divisor, rawLimit / divisor,
            enabled.GetBoolean() && rawLimit is null, currency, usedPercentage, observedAt);
    }

    private static decimal? NullableAmount(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value)) throw new InvalidDataException("Missing Claude extra usage amount.");
        if (value.ValueKind == JsonValueKind.Null) return null;
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetDecimal(out var amount) || amount < 0)
            throw new InvalidDataException("Invalid Claude extra usage amount.");
        return amount;
    }

    // limits[] repeats the session and weekly windows and adds the limits that count one model
    // only ("weekly_scoped", named by scope.model.display_name). weekly_scoped_shares[] points
    // back by position and carries the part of the weekly limit that model may use.
    private static IReadOnlyList<ClaudeModelLimit>? ModelLimits(JsonElement root, ClaudeLiveUsageWindow? week)
    {
        if (!root.TryGetProperty("limits", out var limits) || limits.ValueKind == JsonValueKind.Null) return null;
        if (limits.ValueKind != JsonValueKind.Array || limits.GetArrayLength() > 32)
            throw new InvalidDataException("Invalid Claude limits.");
        var shares = new Dictionary<int, double>();
        if (root.TryGetProperty("weekly_scoped_shares", out var rawShares) && rawShares.ValueKind == JsonValueKind.Array
            && rawShares.GetArrayLength() <= 32)
            foreach (var share in rawShares.EnumerateArray())
                if (share.ValueKind == JsonValueKind.Object
                    && share.TryGetProperty("limit_index", out var at) && at.ValueKind == JsonValueKind.Number
                    && at.TryGetInt32(out var position)
                    && share.TryGetProperty("allowance_percent_of_weekly", out var allowance)
                    && allowance.ValueKind == JsonValueKind.Number && allowance.TryGetDouble(out var part)
                    && double.IsFinite(part) && part is > 0 and <= 100)
                    shares[position] = part;
        var result = new List<ClaudeModelLimit>();
        var index = -1;
        foreach (var item in limits.EnumerateArray())
        {
            index++;
            Object(item);
            var kind = Text(item, "kind", 40);
            if (kind is not ("weekly_all" or "weekly_scoped")) continue;
            if (!item.TryGetProperty("percent", out var percent) || percent.ValueKind != JsonValueKind.Number
                || !percent.TryGetDouble(out var used) || !double.IsFinite(used) || used is < 0 or > 100)
                throw new InvalidDataException("Invalid Claude limit percent.");
            if (kind == "weekly_all")
            {
                // The same weekly limit as seven_day.utilization. If the two disagree, this list
                // is on a scale this build does not know, so none of it is shown.
                if (week is not null && Math.Abs(week.UsedPercentage - used) > 1)
                    throw new InvalidDataException("Unknown Claude limit scale.");
                continue;
            }
            if (!item.TryGetProperty("scope", out var scope) || scope.ValueKind != JsonValueKind.Object
                || !scope.TryGetProperty("model", out var model) || model.ValueKind != JsonValueKind.Object) continue;
            var name = Text(model, "display_name", 200)?.Trim();
            if (!ClaudeModelLimit.ValidName(name)
                || result.Any(limit => string.Equals(limit.Model, name, StringComparison.OrdinalIgnoreCase))) continue;
            if (result.Count == ClaudeModelLimit.MaxCount) break;
            result.Add(new(name!, used, ResetTime(item), shares.TryGetValue(index, out var weeklyShare) ? weeklyShare : null));
        }
        return result.Count == 0 ? null : result;
    }

    private static ClaudeLiveUsageWindow? Window(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null) return null;
        Object(value);
        if (!value.TryGetProperty("utilization", out var percent) || percent.ValueKind != JsonValueKind.Number
            || !percent.TryGetDouble(out var used) || !double.IsFinite(used) || used is < 0 or > 100)
            throw new InvalidDataException("Invalid Claude utilization.");
        return new(used, ResetTime(value));
    }

    private static DateTimeOffset? ResetTime(JsonElement value)
    {
        var rawReset = Text(value, "resets_at", 80);
        if (rawReset is null) return null;
        if (!DateTimeOffset.TryParse(rawReset, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            || parsed <= DateTimeOffset.UnixEpoch || (!rawReset.EndsWith('Z')
                && !System.Text.RegularExpressions.Regex.IsMatch(rawReset, @"[+-]\d{2}:\d{2}$")))
            throw new InvalidDataException("Invalid Claude reset time.");
        return parsed;
    }

    private static void Object(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object || element.EnumerateObject().GroupBy(property => property.Name).Any(group => group.Count() > 1))
            throw new InvalidDataException("Invalid Claude response shape.");
    }
    private static string? Text(JsonElement parent, string name, int limit)
    {
        if (!parent.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null) return null;
        if (value.ValueKind != JsonValueKind.String) throw new InvalidDataException("Invalid Claude field.");
        var text = value.GetString()!;
        if (text.Length is 0 || text.Length > limit || text.Any(char.IsControl)) throw new InvalidDataException("Invalid Claude field.");
        return text;
    }
}
