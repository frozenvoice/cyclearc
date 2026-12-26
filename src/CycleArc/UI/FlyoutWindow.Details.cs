using System.Runtime.InteropServices;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using CycleArc.Codex;
using CycleArc.Providers.Usage;
using CycleArc.Providers.Claude;
using CycleArc.Providers.Cursor;

namespace CycleArc.UI;

public partial class FlyoutWindow
{
    private const double CodexRingDiameter = 148;
    private const double CodexRingStrokeThickness = 11;
    private const double CodexRingRadius = (CodexRingDiameter - CodexRingStrokeThickness) / 2;
    private const double CodexRingCenter = CodexRingDiameter / 2;

    private void BindCodex(CodexQuotaSnapshot snapshot)
    {
        var stale = ClaudeUsagePresentation.IsStale(snapshot)
            || CursorUsagePresentation.IsStale(snapshot);
        ClaudeUsageHeader.Visibility = ClaudeUsagePageButton.Visibility = snapshot.Provider == UsageProviderId.Claude
            ? Visibility.Visible : Visibility.Collapsed;
        ClaudeUsageTitle.Text = ClaudeUsagePresentation.Title;
        ClaudeUsageScope.Text = ClaudeUsagePresentation.SharedScope;
        System.Windows.Automation.AutomationProperties.SetName(ClaudeUsageHeader,
            ClaudeUsagePresentation.Title + " · " + ClaudeUsagePresentation.SharedScope);
        ClaudeUsagePageButton.Content = UiText.T("Usage page", "사용량 페이지");
        System.Windows.Automation.AutomationProperties.SetName(ClaudeUsagePageButton, ClaudeUsagePresentation.UsagePageLabel);
        ClaudeUsagePageButton.ToolTip = MakeTooltip(ClaudeUsagePresentation.UsagePageHint);
        var healthy = WidgetAccountModel.HasHealthyServerSample(snapshot);
        var limited = healthy && snapshot.OrdinaryUsageBlocked;
        CodexStatusText.Text = limited
            ? UiText.T("Ordinary usage limited. Each period shows its reported balance.",
                "일반 사용 제한 · 각 기간의 잔량은 그대로 표시합니다.")
            : snapshot.Status == CodexQuotaStatus.Refreshing ? "" : CodexDisplayFormatting.StatusText(snapshot);
        CodexStatusText.SetResourceReference(TextBlock.ForegroundProperty, stale || limited ? "StaleBrush" : "MutedBrush");
        CodexStatusText.FontWeight = stale || limited ? FontWeights.SemiBold : FontWeights.Normal;
        CodexStatusText.FontSize = stale || limited ? 12 : 11;
        // A healthy server check needs no sentence: its time is in the "Last checked" row and
        // the sentence stays in the scope tooltip. Received samples, stale data and failures
        // keep their notice, using the same rule as the widget status row.
        CodexStatusText.Visibility = string.IsNullOrWhiteSpace(CodexStatusText.Text) || healthy && !limited
            ? Visibility.Collapsed
            : Visibility.Visible;
        ClaudeUsageScope.ToolTip = healthy && !string.IsNullOrWhiteSpace(CodexStatusText.Text)
            ? MakeTooltip(CodexStatusText.Text) : null;
        var cursor = CursorUsagePresentation.IsCursor(snapshot.Provider);
        // The ring's limit leads the detail rows; other limits and the check time follow.
        var detailSnapshot = cursor ? snapshot with
        {
            Windows = snapshot.Windows.Where(window => window.LimitId != "cursor-on-demand").ToArray()
        } : snapshot;
        // The widget and tray apply the same rule, so all three name the same representative limit.
        var now = DateTimeOffset.Now;
        var cursorLink = cursor ? CursorRingPolicy.Resolve(snapshot, _cursorActivity, now) : CursorRingLink.None;
        var ringWindow = CodexRingPresentation.FromDetail(snapshot, UsagePeriod, cursorLink.Window).Window;
        var (primary, secondary, primaryStart) = CodexDisplayFormatting.DetailSections(detailSnapshot, ringWindow);
        // The recent request sits after the check time: it is a local receipt, not quota freshness.
        if (cursor && CursorActivityPresentation.Row(_cursorActivity, cursorLink, ringWindow?.LimitId, now) is { } recent)
            secondary = [.. secondary, recent];
        // Rows draw with the brushes and style resolved when they were made, so a theme change
        // (new brush instances) rebuilds them just like changed text does.
        var view = new DetailRowsView(primary.ToArray(), secondary.ToArray(), primaryStart, cursor,
            [FindResource("MutedBrush"), FindResource("TextBrush"), FindResource("DangerBrush"),
                FindResource("LineBrush"), FindResource("FlyoutValueText")]);
        if (!view.Equals(_detailRowsView))
        {
            CodexRows.Items.Clear();
            CodexSecondaryRows.Items.Clear();
            var beside = primary.Select(item => AddDetailRow(CodexRows, item, stacked: cursor)).ToArray();
            var below = secondary.Select(item => AddDetailRow(CodexSecondaryRows, item, stacked: false)).ToArray();
            DetailRows = below.Take(primaryStart).Concat(beside).Concat(below.Skip(primaryStart)).ToArray();
            _detailRowsView = view;
        }
        CodexRowsEmptyText.Text = UiText.T("No usage values yet", "아직 사용량 값이 없습니다");
        CodexRowsEmptyText.Visibility = primary.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        CodexSecondaryRowsHost.Visibility = secondary.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        BindOverview(snapshot, ringWindow, detailSnapshot, now);
        ApplyCodexRing(snapshot, cursorLink.Window);
        ApplyPace(UsagePacePresentation.From(snapshot, ringWindow, now));
    }

    // The ring's even-pace mark and the sentence beside it share one projection, so neither
    // shows for a sample whose rate cannot be trusted.
    private void ApplyPace(UsagePace? pace)
    {
        Pace = pace;
        var tick = pace is null ? null : RingGeometry.ComputeTick(UsageDisplay.Fill(pace.EvenRemainingPercent),
            CodexRingCenter, CodexRingCenter, CodexRingRadius - 7, CodexRingRadius + 7);
        CodexRingPaceTick.Visibility = tick is null ? Visibility.Collapsed : Visibility.Visible;
        if (tick is { } line)
        {
            CodexRingPaceTick.X1 = line.Inner.X;
            CodexRingPaceTick.Y1 = line.Inner.Y;
            CodexRingPaceTick.X2 = line.Outer.X;
            CodexRingPaceTick.Y2 = line.Outer.Y;
        }
        // The ring button's tooltip and help name the mark, so it is explained even without a sentence.
        System.Windows.Automation.AutomationProperties.SetHelpText(CyclePeriodButton, pace?.MarkerText ?? "");
        if (pace is not null && CyclePeriodButton.ToolTip is string switchText)
            CyclePeriodButton.ToolTip = switchText + Environment.NewLine + pace.MarkerText;
        PaceGapText.Text = pace?.BeforeResetText ?? "";
        PaceGapText.Visibility = pace?.BeforeResetText is null ? Visibility.Collapsed : Visibility.Visible;
        if (pace is null)
        {
            PaceNotice.Visibility = Visibility.Collapsed;
            PaceText.Text = "";
            PaceNotice.ToolTip = null;
            return;
        }
        // Words need more contrast than the ring's arc, so these are the text colors of the same bands.
        PaceText.SetResourceReference(TextBlock.ForegroundProperty, pace.Tone switch
        {
            UsagePaceTone.RunsOut => "NearLimitTextBrush",
            UsagePaceTone.Tight => "StaleBrush",
            _ => "OkBrush"
        });
        PaceText.Text = pace.RunsOutText ?? pace.Text;
        PaceNotice.ToolTip = MakeTooltip(pace.MarkerText);
        System.Windows.Automation.AutomationProperties.SetName(PaceNotice, pace.Text);
        System.Windows.Automation.AutomationProperties.SetHelpText(PaceNotice, pace.MarkerText);
        PaceNotice.Visibility = Visibility.Visible;
    }

    // The pace currently shown under the ring, or null when it is hidden.
    internal UsagePace? Pace { get; private set; }

    // One detail row: label and value, with the value's detail (reset countdown, time) below it.
    // Stacked puts the label above the value, for long Cursor names in the narrow ring-side column.
    private Border AddDetailRow(ItemsControl target, CodexDisplayRow item, bool stacked)
    {
        var row = new Grid { Margin = new Thickness(0, 7, 0, 7), MinHeight = 18 };
        if (item.Tooltip is not null)
        {
            row.ToolTip = item.Tooltip;
        }
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        if (stacked)
        {
            row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }
        var label = new TextBlock
        {
            Text = item.Label,
            Margin = new Thickness(0, 0, 12, 0), FontSize = 12, VerticalAlignment = VerticalAlignment.Center,
            Foreground = (Brush)FindResource("MutedBrush")
        };
        if (stacked)
        {
            label.TextWrapping = TextWrapping.Wrap;
            label.TextTrimming = TextTrimming.None;
            label.Margin = new Thickness(0, 0, 0, 3);
            Grid.SetColumnSpan(label, 2);
        }
        row.Children.Add(label);
        var values = new StackPanel { HorizontalAlignment = System.Windows.HorizontalAlignment.Right };
        Grid.SetColumn(values, 1);
        if (stacked)
        {
            Grid.SetColumn(values, 0);
            Grid.SetColumnSpan(values, 2);
            Grid.SetRow(values, 1);
        }
        values.Children.Add(new TextBlock
        {
            Text = item.Value, FontSize = 14,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
            Style = (Style)FindResource("FlyoutValueText"),
            Foreground = item.EmphasizeDanger ? (Brush)FindResource("DangerBrush") : (Brush)FindResource("TextBrush")
        });
        if (!string.IsNullOrWhiteSpace(item.Detail))
        {
            values.Children.Add(new TextBlock
            {
                Text = item.Detail, FontSize = 11, Margin = new Thickness(0, 2, 0, 2),
                TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Right,
                Foreground = (Brush)FindResource("MutedBrush")
            });
        }
        row.Children.Add(values);
        var border = new Border
        {
            Child = row, BorderBrush = (Brush)FindResource("LineBrush"),
            BorderThickness = target.Items.Count == 0 ? new Thickness(0) : new Thickness(0, 1, 0, 0)
        };
        target.Items.Add(border);
        return border;
    }

    // Every detail row in CodexDisplayFormatting.Rows order, whichever list shows it.
    internal IReadOnlyList<Border> DetailRows { get; private set; } = [];

    // What the current detail and reset-credit rows were built from. An equal output keeps
    // the existing elements instead of clearing and recreating them on every bind.
    private DetailRowsView? _detailRowsView;
    private CreditRowsView? _creditRowsView;

    private sealed record DetailRowsView(CodexDisplayRow[] Primary, CodexDisplayRow[] Secondary, int PrimaryStart,
        bool Stacked, object[] Resources)
    {
        public bool Equals(DetailRowsView? other) => other is not null && PrimaryStart == other.PrimaryStart
            && Stacked == other.Stacked && Primary.AsSpan().SequenceEqual(other.Primary)
            && Secondary.AsSpan().SequenceEqual(other.Secondary) && SameReferences(Resources, other.Resources);
        public override int GetHashCode() => HashCode.Combine(Primary.Length, Secondary.Length, PrimaryStart);
    }

    private sealed record CreditRowsView(CodexCreditExpiryRow[] Rows, string UseText, string UnavailableText,
        bool CanUse, object[] Resources)
    {
        public bool Equals(CreditRowsView? other) => other is not null && UseText == other.UseText
            && UnavailableText == other.UnavailableText && CanUse == other.CanUse
            && Rows.AsSpan().SequenceEqual(other.Rows) && SameReferences(Resources, other.Resources);
        public override int GetHashCode() => HashCode.Combine(Rows.Length, UseText, CanUse);
    }

    private static bool SameReferences(object[] left, object[] right) =>
        left.Length == right.Length && left.Zip(right).All(pair => ReferenceEquals(pair.First, pair.Second));

    private void BindCreditCard(CodexQuotaSnapshot snapshot)
    {
        CreditHelpButton.Visibility = Visibility.Visible;
        if (snapshot.Provider == UsageProviderId.Claude)
        {
            BindClaudeResetCard(snapshot);
            return;
        }
        if (snapshot.Provider != UsageProviderId.Codex)
        {
            CreditExpiryRows.Items.Clear();
            _creditRowsView = null;
            if (_creditHelpTip is not null) _creditHelpTip.IsOpen = false;
            return;
        }
        var credits = CodexCreditCard.From(snapshot, DateTimeOffset.Now);
        _resetCreditsCompact = snapshot.Status == CodexQuotaStatus.Available && snapshot.ResetCreditsAvailable is null
            && !UsageCreditPresentation.Hidden(snapshot)
            && !WidgetStatusPresentation.From(snapshot, snapshot.LastAttemptedRefresh ?? DateTimeOffset.UtcNow).IsWarning;
        ResetCreditsCount.Text = credits.CountText;
        var canUse = !_redeemingCredit && !_refreshActive && snapshot.Status == CodexQuotaStatus.Available
            && (RedeemCredit is not null || RedeemAccountCredit is not null);
        var useText = _redeemingCredit ? UiText.T("Processing…", "처리 중…") : UiText.T("Use reset", "리셋권 사용");
        var unavailableText = UiText.T("Refresh to enable use.", "새로고침 후 사용할 수 있습니다.");
        var creditView = new CreditRowsView(credits.Rows.ToArray(), useText, unavailableText, canUse,
            [FindResource("MutedBrush"), FindResource("LineBrush"), FindResource("CreditUseButton")]);
        if (!creditView.Equals(_creditRowsView))
        {
            BindCreditRows(credits, useText, unavailableText, canUse);
            _creditRowsView = creditView;
        }
        CreditListBorder.Visibility = credits.Rows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        CreditExpiryNotice.Text = credits.Notice;
        CreditExpiryNotice.Visibility = credits.Notice is null ? Visibility.Collapsed : Visibility.Visible;
        // The first row is the nearest expiry; without rows the notice explains why.
        CreditSummaryText.Text = credits.Rows.Count > 0 ? credits.Rows[0].Text : credits.Notice ?? "";
        CreditSummaryText.ToolTip = string.IsNullOrEmpty(CreditSummaryText.Text) ? null : CreditSummaryText.Text;
        System.Windows.Automation.AutomationProperties.SetName(ResetCreditsCard,
            ResetCreditsTitle.Text + ": " + credits.CountText + " · " + CreditSummaryText.Text);
        ApplyCreditExpansion();
    }

    private void BindCreditRows(CodexCreditCard credits, string useText, string unavailableText, bool canUse)
    {
        CreditExpiryRows.Items.Clear();
        for (var index = 0; index < credits.Rows.Count; index++)
        {
            var item = credits.Rows[index];
            var row = new Grid { MinHeight = 34 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M3,5 L19,5 L19,20 L3,20 Z M3,9 L19,9 M7,2 L7,6 M15,2 L15,6"),
                Width = 19, Height = 20, Stretch = Stretch.Uniform,
                Stroke = (Brush)FindResource("MutedBrush"), StrokeThickness = 1.5,
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left
            });
            var text = new TextBlock
            {
                Text = item.Text, FontSize = 12, Margin = new Thickness(6, 6, 4, 6),
                TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center,
                Foreground = (Brush)FindResource("MutedBrush")
            };
            Grid.SetColumn(text, 1); row.Children.Add(text);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var use = new System.Windows.Controls.Button
            {
                Content = useText,
                Style = (Style)FindResource("CreditUseButton"), FontSize = 12,
                Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(6, 2, 0, 2),
                IsEnabled = canUse && item.CreditId is not null,
                ToolTip = item.CreditId is null ? unavailableText : item.Text
            };
            use.Click += async (_, _) => await UseCreditAsync(item);
            Grid.SetColumn(use, 2); row.Children.Add(use);
            row.ToolTip = MakeTooltip(item.Tooltip);
            CreditExpiryRows.Items.Add(new Border
            {
                Child = row, BorderBrush = (Brush)FindResource("LineBrush"),
                BorderThickness = index + 1 < credits.Rows.Count ? new Thickness(0, 0, 0, 1) : new Thickness(0)
            });
        }
    }

    private async Task UseCreditAsync(CodexCreditExpiryRow item)
    {
        if (_redeemingCredit || _refreshActive || item.CreditId is null || (RedeemCredit is null && RedeemAccountCredit is null)
            || _creditSnapshot?.Status != CodexQuotaStatus.Available) return;
        var profileId = SelectedProfileId;
        var accountName = SelectedAccountText.Text;
        var confirmed = false;
        string? resultNotice = null;
        _redeemingCredit = true; // Own the guard before opening a modal nested dispatcher.
        try
        {
            BindCreditCard(_creditSnapshot);
            var prompt = UiText.T($@"Use this reset credit?
{item.Text}
One credit will be consumed.",
                $@"이 리셋권으로 사용 한도를 초기화할까요?
{item.Text}
리셋권 1개가 소모됩니다.");
            if (profileId is not null) prompt = accountName + Environment.NewLine + prompt;
            confirmed = ConfirmCreditForTest?.Invoke(prompt)
                ?? (System.Windows.MessageBox.Show(this, prompt, UiText.T("Use reset", "리셋권 사용"),
                    MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes);
            if (!confirmed) return;
            var outcome = profileId is not null && RedeemAccountCredit is not null
                ? await RedeemAccountCredit(profileId, item.CreditId)
                : RedeemCredit is not null ? await RedeemCredit(item.CreditId) : CreditRedemptionOutcome.Unavailable;
            resultNotice = outcome switch
            {
                CreditRedemptionOutcome.Reset or CreditRedemptionOutcome.AlreadyRedeemed =>
                    UiText.T("Reset applied. Check the current limit status above.", "초기화가 적용되었습니다. 갱신된 상태를 위에서 확인하세요."),
                CreditRedemptionOutcome.NothingToReset => UiText.T("No eligible usage limit to reset.", "초기화할 수 있는 사용 한도가 없습니다."),
                CreditRedemptionOutcome.NoCredit => UiText.T("This reset credit is no longer available.", "이 리셋권은 더 이상 사용할 수 없습니다."),
                CreditRedemptionOutcome.Unknown => UiText.T("Result unconfirmed. Refresh before retrying this credit.", "처리 결과를 확인하지 못했습니다. 새로고침 후 같은 리셋권을 재확인하세요."),
                _ => UiText.T("Could not use the reset. Refresh and try again.", "초기화를 실행하지 못했습니다. 새로고침 후 다시 시도하세요.")
            };
        }
        catch
        {
            if (confirmed)
                resultNotice = UiText.T("Result unconfirmed. Refresh before retrying.", "처리 결과를 확인하지 못했습니다. 새로고침 후 재확인하세요.");
        }
        finally
        {
            _redeemingCredit = false;
            if (_creditSnapshot is not null) BindCreditCard(_creditSnapshot);
            if (confirmed && resultNotice is not null && string.Equals(SelectedProfileId, profileId, StringComparison.Ordinal))
            {
                CreditExpiryNotice.Text = resultNotice;
                CreditExpiryNotice.Visibility = Visibility.Visible;
            }
        }
    }
    private System.Windows.Controls.ToolTip MakeTooltip(string text) => new()
    {
        Content = text
    };

    private void OnCreditHelpClick(object sender, RoutedEventArgs e)
    {
        if (CreditHelpButton.ToolTip is System.Windows.Controls.ToolTip tip)
        {
            tip.PlacementTarget = CreditHelpButton;
            tip.IsOpen = !tip.IsOpen;
        }
    }

    private void OnCreditExpandClick(object sender, RoutedEventArgs e)
    {
        _creditsExpanded = !_creditsExpanded;
        ApplyCreditExpansion();
    }

    private void ApplyCreditExpansion()
    {
        ApplyAuxiliaryCardAppearance(ResetCreditsCard, ResetCreditsTitle, _resetCreditsCompact && !_creditsExpanded);
        ResetCreditsCard.Visibility = _hasResetCredits && _creditsExpanded ? Visibility.Visible : Visibility.Collapsed;
        ResetCreditsLink.Visibility = _hasResetCredits ? Visibility.Visible : Visibility.Collapsed;
        ApplyLink(ResetCreditsLink, UiText.ResetCredits + " " + ResetCreditsCount.Text, _creditsExpanded);
        ResetCreditsLink.ToolTip = CreditSummaryText.Text.Length > 0 ? CreditSummaryText.Text
            : CreditExpiryNotice.Text.Length > 0 ? CreditExpiryNotice.Text : null;
        CreditDetails.Visibility = _creditsExpanded ? Visibility.Visible : Visibility.Collapsed;
        CreditExpandChevron.Data = Geometry.Parse(_creditsExpanded ? "M1,7 L7,1 L13,7" : "M1,1 L7,7 L13,1");
        var label = _creditsExpanded ? UiText.T("Collapse reset credits", "리셋권 접기") : UiText.T("Expand reset credits", "리셋권 펼치기");
        CreditExpandButton.ToolTip = label;
        System.Windows.Automation.AutomationProperties.SetName(CreditExpandButton, label);
        if (!_creditsExpanded && _creditHelpTip is not null) _creditHelpTip.IsOpen = false;
    }

    private void ApplyCodexRing(CodexQuotaSnapshot snapshot, CodexQuotaWindow? representative)
    {
        var ring = CodexRingPresentation.FromDetail(snapshot, UsagePeriod, representative);
        UpdatePeriodControls(snapshot, ring);
        // The ring, its number and its caption share one basis (UsageDisplay). Its color is still the
        // usage band of the unrounded value, and an exhausted limit names itself in either basis.
        CodexRingValueText.Text = ring.ShownValueText;
        CodexRingSubLabel.Text = ring.IsExhausted ? UsageRingBands.Label(UsageRingBand.Exhausted)
            : ring.IsAvailable ? UsageDisplay.Caption : UiText.T("Unknown", "알 수 없음");
        CodexRingSubLabel.SetResourceReference(TextBlock.ForegroundProperty,
            ring.IsExhausted ? "RingExhaustedBrush" : "MutedBrush");
        CodexRingSubLabel.FontWeight = ring.IsExhausted ? FontWeights.SemiBold : FontWeights.Normal;

        CodexRingValueText.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        var arcColor = (Brush)FindResource(UsageRingBands.ArcBrushKey(ring.ShownBand));
        CodexRingArcPath.Stroke = arcColor;
        CodexRingFullCircle.Stroke = arcColor;
        CodexRingTrack.Stroke = (Brush)FindResource(ring.IsAvailable ? "LineBrush" : "DisabledBrush");

        var arc = RingGeometry.ComputeFillArc(ring.FillPercent, CodexRingCenter, CodexRingCenter, CodexRingRadius);
        CodexRingArcPath.Visibility = arc.Visible ? Visibility.Visible : Visibility.Collapsed;
        CodexRingFullCircle.Visibility = arc.IsFullCircle ? Visibility.Visible : Visibility.Collapsed;
        if (arc.Visible)
        {
            CodexRingFigure.StartPoint = new System.Windows.Point(arc.Start.X, arc.Start.Y);
            CodexRingArcSegment.Point = new System.Windows.Point(arc.End.X, arc.End.Y);
            CodexRingArcSegment.Size = new System.Windows.Size(CodexRingRadius, CodexRingRadius);
            CodexRingArcSegment.IsLargeArc = arc.IsLargeArc;
        }

    }

    private void UpdatePeriodControls(CodexQuotaSnapshot snapshot, CodexRingPresentation ring)
    {
        var cursor = CursorUsagePresentation.IsCursor(snapshot);
        // Cursor's limit follows its own rule, so there is no period to choose.
        var chooses = !cursor && ring.Window is not null;
        PeriodMenuButton.IsEnabled = chooses;
        PeriodChevron.Visibility = chooses ? Visibility.Visible : Visibility.Collapsed;
        System.Windows.Automation.AutomationProperties.SetName(PeriodMenuButton, chooses
            ? UiText.T("Display period", "표시 기간") + ": " + RingPeriodText.Text : RingPeriodText.Text);
        AutoPeriodButton.Content = UiText.T("Auto", "자동");
        FiveHourPeriodButton.Content = UiText.T("5 hours", "5시간");
        WeeklyPeriodButton.Content = UiText.T("Weekly", "주간");
        _bindingUsagePeriod = true;
        try
        {
            AutoPeriodButton.IsChecked = UsagePeriod == UsagePeriodPreference.Auto;
            FiveHourPeriodButton.IsChecked = UsagePeriod == UsagePeriodPreference.FiveHour;
            WeeklyPeriodButton.IsChecked = UsagePeriod == UsagePeriodPreference.Weekly;
        }
        finally { _bindingUsagePeriod = false; }
        var shownPeriod = ring.Window?.Kind switch
        {
            CodexWindowKind.FiveHour => UiText.T("5-hour", "5시간"),
            CodexWindowKind.Weekly => UiText.T("Weekly", "주간"),
            _ => ring.Window is null ? UiText.T("Unavailable", "미제공") : ring.ShownSubLabel
        };
        UsagePeriodHint.Text = UiText.T($"Showing {shownPeriod}", $"{shownPeriod} 표시")
            + (ring.Window is not null && !ring.IsAvailable ? UiText.T(" · Unknown", " · 알 수 없음") : "")
            + (UsagePeriod == UsagePeriodPreference.Auto ? UiText.T(" · Auto", " · 자동") : "");
        var requested = UsagePeriod == UsagePeriodPreference.FiveHour ? CodexWindowKind.FiveHour
            : UsagePeriod == UsagePeriodPreference.Weekly ? CodexWindowKind.Weekly : (CodexWindowKind?)null;
        UsagePeriodFallback.Text = requested is not null && ring.IsAvailable && ring.Window?.Kind != requested
            ? UiText.T(
                $"{(requested == CodexWindowKind.FiveHour ? "5-hour" : "Weekly")} value unavailable. Showing {ring.ShownSubLabel.ToLowerInvariant()}.",
                $"{(requested == CodexWindowKind.FiveHour ? "5시간" : "주간")} 값이 없어 {ring.ShownSubLabel}을 표시합니다.")
            : "";
        UsagePeriodFallback.Visibility = UsagePeriodFallback.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        AutoPeriodButton.Visibility = cursor ? Visibility.Collapsed : Visibility.Visible;
        FiveHourPeriodButton.Visibility = cursor ? Visibility.Collapsed : Visibility.Visible;
        WeeklyPeriodButton.Visibility = cursor ? Visibility.Collapsed : Visibility.Visible;
        UsagePeriodHint.Visibility = cursor ? Visibility.Collapsed : Visibility.Visible;
        UsagePeriodFallback.Visibility = cursor ? Visibility.Collapsed : UsagePeriodFallback.Visibility;
        CyclePeriodButton.IsEnabled = ring.IsAvailable
            && !cursor && HasKnownWindow(snapshot, CodexWindowKind.FiveHour) && HasKnownWindow(snapshot, CodexWindowKind.Weekly);
        var switchText = ring.Window?.Kind == CodexWindowKind.FiveHour
            ? UiText.T("Show weekly usage", "주간 사용량 표시") : UiText.T("Show 5-hour usage", "5시간 사용량 표시");
        CyclePeriodButton.ToolTip = switchText;
        System.Windows.Automation.AutomationProperties.SetName(CyclePeriodButton,
            UsageRingBands.WithLabel($"{ring.ShownValueText} {ring.ShownSubLabel.Replace(Environment.NewLine, " ")}", ring)
                + $". {switchText}");
    }

    private static bool HasKnownWindow(CodexQuotaSnapshot snapshot, CodexWindowKind kind) =>
        snapshot.Windows.Any(window => window.Kind == kind && window.UsedPercent is { } used && double.IsFinite(used));

    private void OnUsagePeriodChecked(object sender, RoutedEventArgs e)
    {
        if (_bindingUsagePeriod) return;
        var preference = ReferenceEquals(sender, FiveHourPeriodButton) ? UsagePeriodPreference.FiveHour
            : ReferenceEquals(sender, WeeklyPeriodButton) ? UsagePeriodPreference.Weekly : UsagePeriodPreference.Auto;
        SelectUsagePeriod(preference);
    }

    private void OnCyclePeriodClick(object sender, RoutedEventArgs e)
    {
        if (!CyclePeriodButton.IsEnabled || _creditSnapshot is null) return;
        SelectUsagePeriod(_creditSnapshot.DisplayWindow(UsagePeriod)?.Kind == CodexWindowKind.FiveHour
            ? UsagePeriodPreference.Weekly : UsagePeriodPreference.FiveHour);
    }

    private void SelectUsagePeriod(UsagePeriodPreference preference)
    {
        if (UsagePeriod == preference || _creditSnapshot is null) return;
        ApplyUsagePeriod(preference);
        UsagePeriodChanged?.Invoke(preference);
    }

    public void ApplyUsagePeriod(UsagePeriodPreference preference)
    {
        UsagePeriod = preference;
        // The ring's limit decides which rows sit beside it, so rebuild the rows with the ring.
        if (_creditSnapshot is not null) BindCodex(_creditSnapshot);
    }
}
