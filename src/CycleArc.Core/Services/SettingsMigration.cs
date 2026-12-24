namespace CycleArc.Services;

public static class SettingsMigration
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static AppSettings FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return AppSettings.CreateDefaults();
        }

        JsonObject? node;
        try
        {
            node = JsonNode.Parse(json) as JsonObject;
        }
        catch
        {
            return AppSettings.CreateDefaults();
        }

        var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? AppSettings.CreateDefaults();
        var hasTransport = HasProperty(node, "authTransport", "AuthTransport");
        if (!hasTransport)
        {
            settings.AuthTransport = AuthTransportKind.WebView2;
        }

        if (string.IsNullOrWhiteSpace(settings.ChromeExtensionId) && !string.IsNullOrWhiteSpace(settings.CompanionExtensionId))
        {
            settings.ChromeExtensionId = settings.CompanionExtensionId;
        }

        // Up to version 2 the usage number was the default and was written out on every save, so
        // it cannot be told from a choice. It moves once to what is left, which every other
        // surface shows; a usage number chosen from version 3 on stays.
        var storedVersion = HasProperty(node, "version", "Version") ? settings.Version : 0;
        if (storedVersion < 3 && settings.TrayIconStyle == TrayIconStyle.RemainingNumber)
            settings.TrayIconStyle = TrayIconStyle.LeftNumber;

        settings.Version = AppSettings.CurrentVersion;
        // Each window's own value, normalised separately: one must never overwrite the other.
        settings.FlyoutZoomPercent = Codex.FlyoutZoom.Normalize(settings.FlyoutZoomPercent);
        settings.WidgetZoomPercent = Codex.FlyoutZoom.Normalize(settings.WidgetZoomPercent);
        settings.UsageCardExpandedAccounts = (settings.UsageCardExpandedAccounts ?? [])
            .Where(pair => pair.Value && (pair.Key == Codex.CodexAccountStore.LegacyProfileId
                || Guid.TryParseExact(pair.Key, "N", out _)))
            .ToDictionary(pair => pair.Key, pair => true, StringComparer.Ordinal);
        var widgetAnchors = new Codex.WindowEdgeAnchors(settings.WidgetHorizontalAnchor, settings.WidgetVerticalAnchor).Normalize();
        var flyoutAnchors = new Codex.WindowEdgeAnchors(settings.FlyoutHorizontalAnchor, settings.FlyoutVerticalAnchor).Normalize();
        settings.WidgetHorizontalAnchor = widgetAnchors.Horizontal;
        settings.WidgetVerticalAnchor = widgetAnchors.Vertical;
        settings.FlyoutHorizontalAnchor = flyoutAnchors.Horizontal;
        settings.FlyoutVerticalAnchor = flyoutAnchors.Vertical;
        if (!settings.SnapWindowsToScreenEdges) settings.ClearWindowEdgeAnchors();
        return settings;
    }

    private static bool HasProperty(JsonObject? node, params string[] names) =>
        node is not null && names.Any(name => node.ContainsKey(name));
}
