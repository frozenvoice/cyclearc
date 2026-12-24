using System.Windows.Controls;
using CycleArc.Codex;
using CycleArc.Providers.Claude;
using CycleArc.Providers.Cursor;
using CycleArc.Providers.Usage;

namespace CycleArc.UI;

internal static class AccountSummary
{
    internal sealed record QuotaRowView(string Label, string Value, bool Cursor, double? Fill, string FillBrush, string Tooltip)
    {
        /// The remainder alone, where the ring beside it already says it is what is left.
        public required string Number { get; init; }
    }

    internal sealed record QuotaRowViews(QuotaRowView[] Items)
    {
        public bool Equals(QuotaRowViews? other) => other is not null && Items.AsSpan().SequenceEqual(other.Items);
        public override int GetHashCode() => Items.Length;
    }

    internal sealed record RowView(bool Selected, AvatarView Avatar, string DisplayName, UsageProviderId Provider,
        string Status, bool Stale, bool ShowStatus, QuotaRowViews? Quotas, string? Notice,
        string? Receipt, string? ReceiptTooltip, string? Updated, bool Duplicate, string Tooltip, string AutomationName);

    internal static RowView Describe(CodexAccountView account, bool selected)
    {
        var stale = ClaudeUsagePresentation.IsStale(account.Snapshot)
            || CursorUsagePresentation.IsStale(account.Snapshot);
        var unconnected = ClaudeUsagePresentation.IsUnconnected(account);
        var status = account.IsSigningIn ? UiText.T("Signing in…", "로그인 중…")
            : unconnected ? ClaudeUsagePresentation.NotConnectedLabel
            : CycleArcPresentation.StatusLabel(account.Snapshot);
        // Same rule as the widget status row: a healthy server sample needs no repeated
        // "Updated" text, while received samples, stale values and failures stay named.
        var needsStatus = account.IsSigningIn || WidgetAccountModel.From(account, selected).ShowStatusRow;
        var usable = CursorUsagePresentation.IsCursor(account.Snapshot)
            ? CodexDisplayFormatting.ShowsQuotaWindows(account.Snapshot) && account.Snapshot.Windows.Count > 0
            : CodexRingPresentation.From(account.Snapshot).IsAvailable;
        var provider = account.Profile.Provider;
        // Every limit the provider reported keeps its own row; none is folded away.
        var quotas = usable ? new QuotaRowViews(account.Snapshot.Windows.Select(window => QuotaRowFor(window, account.Snapshot)).ToArray()) : null;
        var notice = usable ? null
            : account.IsSigningIn ? UiText.T("Complete sign-in in your browser.", "브라우저에서 로그인을 완료하세요.")
            : unconnected ? ClaudeUsagePresentation.NotConnectedText
            : CodexDisplayFormatting.StatusText(account.Snapshot);
        string? receipt = null, receiptTooltip = null;
        if (needsStatus && provider == UsageProviderId.Claude && account.Snapshot.LastSuccessfulRefresh is not null)
        {
            // The card uses the popup's short stamp; its tooltip keeps the full receipt date.
            receipt = ClaudeUsagePresentation.ReceiptLabel(account.Snapshot) + " "
                + CodexDisplayFormatting.ResetStamp(account.Snapshot.LastSuccessfulRefresh);
            receiptTooltip = ClaudeUsagePresentation.LastReceivedText(account.Snapshot);
        }
        var updated = needsStatus && CursorUsagePresentation.IsCursor(provider)
            ? CursorUsagePresentation.UpdatedText(account.Snapshot) : null;
        var tooltip = (account.Email ?? account.DisplayName + " · " + account.ProviderName)
            + (provider == UsageProviderId.Claude
                ? Environment.NewLine + CycleArcPresentation.Tooltip(account.Snapshot) : "");
        var quotaNames = usable
            ? account.Snapshot.Windows.Select(window => QuotaLabel(window, provider) + " "
                + CodexDisplayFormatting.QuotaSummaryText(window, account.Snapshot))
            : [];
        var automationName = string.Join(" · ", new[] { account.DisplayName, account.ProviderName, status }.Concat(quotaNames))
            + (selected ? UiText.T(" · Selected", " · 선택됨") : "");
        return new(selected, AvatarViewFor(account, 24), account.DisplayName, provider, status, stale, needsStatus,
            quotas, notice, receipt, receiptTooltip, updated,
            account.HasMatchingIdentity && !CodexIdentityPresentation.NeedsReconnection(account.Snapshot),
            tooltip, automationName);
    }

    /// <summary>
    /// Everything one account reports. The popup's switcher and the tray icon show the same card on
    /// hover; the tray's has the account's ring in place of its initials.
    /// </summary>
    internal static StackPanel Content(RowView view, FrameworkElement? mark = null)
    {
        var content = new StackPanel();
        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var identity = new DockPanel();
        var avatar = mark ?? CreateAvatar(view.Avatar);
        DockPanel.SetDock(avatar, Dock.Left);
        identity.Children.Add(avatar);
        var name = Text(view.DisplayName, 12, "TextBrush", bold: true);
        name.Margin = new Thickness(8, 0, 0, 0);
        var nameAndProvider = new Grid { HorizontalAlignment = HorizontalAlignment.Left };
        nameAndProvider.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        nameAndProvider.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        nameAndProvider.Children.Add(name);
        var provider = new UsageProviderBadge { Provider = view.Provider, Margin = new Thickness(8, 0, 0, 0) };
        Grid.SetColumn(provider, 1);
        nameAndProvider.Children.Add(provider);
        identity.Children.Add(nameAndProvider);
        header.Children.Add(identity);
        var status = Text(view.Status, 11, view.Stale ? "StaleBrush" : "MutedBrush", bold: view.Stale);
        status.Margin = new Thickness(12, 0, 0, 0);
        status.Visibility = view.ShowStatus ? Visibility.Visible : Visibility.Collapsed;
        Grid.SetColumn(status, 1);
        header.Children.Add(status);
        content.Children.Add(header);
        if (view.Quotas is { } quotas)
        {
            foreach (var quota in quotas.Items)
                content.Children.Add(QuotaRow(quota));
        }
        else
        {
            var notice = Text(view.Notice ?? "", 11, "MutedBrush");
            notice.TextWrapping = TextWrapping.Wrap;
            notice.Margin = new Thickness(0, 5, 0, 0);
            content.Children.Add(notice);
        }
        if (view.Receipt is not null)
        {
            var receipt = Text(view.Receipt, 11, "MutedBrush");
            receipt.ToolTip = view.ReceiptTooltip;
            receipt.Margin = new Thickness(0, 5, 0, 0);
            content.Children.Add(receipt);
        }
        if (view.Updated is not null)
        {
            var updated = Text(view.Updated, 11, view.Stale ? "StaleBrush" : "MutedBrush", bold: view.Stale);
            updated.Margin = new Thickness(0, 5, 0, 0);
            content.Children.Add(updated);
        }
        if (view.Duplicate)
        {
            var duplicate = Text(UiText.T("Same reported login email as another profile", "다른 프로필과 같은 로그인 이메일로 조회됨"), 11, "MutedBrush");
            duplicate.TextWrapping = TextWrapping.Wrap;
            duplicate.Margin = new Thickness(0, 5, 0, 0);
            content.Children.Add(duplicate);
        }
        return content;
    }

    private static QuotaRowView QuotaRowFor(CodexQuotaWindow window, CodexQuotaSnapshot snapshot)
    {
        var provider = snapshot.Provider;
        var remaining = IsValidPercent(window.UsedPercent) ? window.RemainingPercent : null;
        return new(QuotaLabel(window, provider), QuotaValue(window, snapshot), CursorUsagePresentation.IsCursor(provider),
            UsageDisplay.Fill(remaining), UsageRingBands.ArcBrushKey(UsagePercentFormatting.IsApproximateZero(window, snapshot)
                ? UsageRingBand.NearLimit : UsageRingBands.From(window.UsedPercent)),
            QuotaLabel(window, provider) + " · " + CodexDisplayFormatting.QuotaSummaryText(window, snapshot))
        {
            Number = CursorUsagePresentation.IsCursor(provider) ? CursorUsagePresentation.ShownDetailText(window)
                : UsageDisplay.Detail(window, snapshot)
        };
    }

    // One limit: name, its value at popup precision, and a bar filled with that same share.
    // The bar color is the limit's usage band from the unrounded value, as on the rings.
    private static Grid QuotaRow(QuotaRowView view)
    {
        var row = new Grid { Tag = "AccountQuotaRow", Margin = new Thickness(0, 6, 0, 0) };
        // Shared across the card, so every bar starts and ends at the same x and equal
        // values draw equal lengths.
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MinWidth = 64, SharedSizeGroup = "AccountQuotaLabel" });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 40 });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, SharedSizeGroup = "AccountQuotaValue" });
        var label = Text(view.Label, 11, "MutedBrush");
        label.Margin = new Thickness(0, 0, 10, 0);
        if (view.Cursor)
        {
            label.TextTrimming = TextTrimming.None;
            label.TextWrapping = TextWrapping.Wrap;
            label.MaxWidth = 150;
        }
        row.Children.Add(label);
        var value = Text(view.Value, 12, "TextBrush", bold: true);
        value.Margin = new Thickness(10, 0, 0, 0);
        value.TextTrimming = TextTrimming.None;
        value.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(value, 2);
        row.Children.Add(value);
        var bar = new Grid { Height = 5, VerticalAlignment = VerticalAlignment.Center, Tag = "AccountQuotaBar" };
        var track = new Border { CornerRadius = new CornerRadius(2.5) };
        track.SetResourceReference(Border.BackgroundProperty, "LineBrush");
        bar.Children.Add(track);
        if (view.Fill is { } filled)
        {
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(filled, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100 - filled, GridUnitType.Star) });
            Grid.SetColumnSpan(track, 2);
            var fill = new Border { CornerRadius = new CornerRadius(2.5), Tag = "AccountQuotaBarFill" };
            fill.SetResourceReference(Border.BackgroundProperty, view.FillBrush);
            bar.Children.Add(fill);
        }
        else
        {
            // Unknown usage and amount-only allowances get no invented fill.
            bar.Visibility = Visibility.Hidden;
        }
        Grid.SetColumn(bar, 1);
        row.Children.Add(bar);
        row.ToolTip = view.Tooltip;
        return row;
    }

    internal static string QuotaLabel(CodexQuotaWindow window, UsageProviderId provider) =>
        CursorUsagePresentation.IsCursor(provider)
            ? CursorUsagePresentation.QuotaDisplayLabel(window.LimitId)
            : CodexDisplayFormatting.DurationLabel(window.WindowDurationMinutes);

    // Popup precision (up to two decimals). Off, unlimited and money keep their own words.
    internal static string QuotaValue(CodexQuotaWindow window, CodexQuotaSnapshot snapshot)
    {
        if (!CursorUsagePresentation.IsCursor(snapshot.Provider))
            return UsageDisplay.Labeled(UsageDisplay.Detail(window, snapshot));
        if (window.IsEnabled == false || window.IsUnlimited) return CursorUsagePresentation.ShownDetailText(window);
        return CursorUsagePresentation.ShownDetailSummary(window);
    }

    private static bool IsValidPercent(double? value) => value is >= 0 and <= 100 && double.IsFinite(value.Value);

    private static readonly string[] AvatarColors = ["#167048", "#956000", "#3864B5", "#7952A5", "#A84268", "#227575"];

    internal sealed record AvatarView(string Initials, string Color, double Size, string Tooltip);

    private static AvatarView AvatarViewFor(CodexAccountView account, double size)
    {
        // Local presentation only: the official account protocol provides no web profile image.
        var source = account.DisplayName.Split('@', 2)[0].Trim();
        var elements = StringInfo.GetTextElementEnumerator(source);
        var initials = "";
        for (var i = 0; i < 2 && elements.MoveNext(); i++) initials += elements.GetTextElement();
        if (initials.Length == 0) initials = "C";
        uint hash = 2166136261;
        foreach (var character in account.Profile.Id) hash = unchecked((hash ^ character) * 16777619);
        return new(initials.ToUpperInvariant(), AvatarColors[hash % AvatarColors.Length], size,
            UiText.T($"Icon made from the name in {UiText.ProductName}", $"{UiText.ProductName}에서 이름으로 만든 아이콘"));
    }

    private static Border CreateAvatar(AvatarView view)
    {
        var avatar = new Border
        {
            Tag = "AccountAvatar", Width = view.Size, Height = view.Size, CornerRadius = new CornerRadius(view.Size / 2),
            Background = new SolidColorBrush((Color)System.Windows.Media.ColorConverter.ConvertFromString(view.Color)),
            ToolTip = view.Tooltip,
            Child = new TextBlock { Text = view.Initials, FontSize = Math.Max(9, view.Size * 0.37), FontWeight = FontWeights.SemiBold,
                Foreground = System.Windows.Media.Brushes.White, HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center }
        };
        return avatar;
    }

    private static TextBlock Text(string text, double size, string brush, bool bold = false)
    {
        var block = new TextBlock { Text = text, FontSize = size, TextTrimming = TextTrimming.CharacterEllipsis,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center };
        block.SetResourceReference(TextBlock.ForegroundProperty, brush);
        return block;
    }
}
