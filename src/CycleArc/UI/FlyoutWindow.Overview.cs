using System.Windows.Automation;
using System.Windows.Controls;
using CycleArc.Codex;

namespace CycleArc.UI;

/// <summary>The popup's default view: the ring's caption, every other limit in brief, and the links below.</summary>
public partial class FlyoutWindow
{
    private FlyoutLimitRow[]? _limitRows;
    private bool _detailsExpanded;

    private void BindOverview(CodexQuotaSnapshot snapshot, CodexQuotaWindow? ringWindow, CodexQuotaSnapshot detailSnapshot, DateTimeOffset now)
    {
        var caption = FlyoutLimitPresentation.Ring(snapshot, ringWindow, now);
        RingPeriodText.Text = caption.Period;
        RingResetText.Text = caption.ResetText;
        RingCountdownText.Text = caption.CountdownText ?? "";
        RingResetText.Visibility = caption.ResetText.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        RingCountdownText.Visibility = RingCountdownText.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        RingResetText.ToolTip = RingCountdownText.ToolTip = caption.ResetTooltip;

        var checkedAt = CodexDeadlineFormatting.Elapsed(snapshot.LastSuccessfulRefresh, now);
        CheckedText.Text = checkedAt ?? "";
        CheckedText.Visibility = checkedAt is null ? Visibility.Collapsed : Visibility.Visible;
        CheckedText.ToolTip = snapshot.LastSuccessfulRefresh is { } at
            ? UiText.LastChecked + " " + DisplayFormatting.FormatStamp(at) : null;

        var rows = FlyoutLimitPresentation.Others(detailSnapshot, ringWindow, now).ToArray();
        if (_limitRows is not null && rows.AsSpan().SequenceEqual(_limitRows)) return;
        _limitRows = rows;
        LimitRows.Items.Clear();
        foreach (var row in rows) LimitRows.Items.Add(LimitRow(row));
        LimitRows.Visibility = rows.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static Border LimitRow(FlyoutLimitRow row)
    {
        var grid = new Grid();
        foreach (var width in new[] { new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto })
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        names.Children.Add(Caption(row.Label, 13, "TextBrush"));
        if (row.Note is not null) names.Children.Add(Caption(row.Note, 11, "MutedBrush"));
        grid.Children.Add(names);
        var reset = Caption(row.ResetText, 12, "MutedBrush");
        reset.Margin = new Thickness(12, 0, 0, 0);
        reset.VerticalAlignment = VerticalAlignment.Center;
        reset.TextWrapping = TextWrapping.NoWrap;
        Grid.SetColumn(reset, 1);
        grid.Children.Add(reset);
        var value = Caption(row.RemainingText, 14, row.IsExhausted ? "DangerBrush" : "TextBrush");
        value.FontWeight = FontWeights.SemiBold;
        value.TextWrapping = TextWrapping.NoWrap;
        value.TextAlignment = TextAlignment.Right;
        value.MinWidth = 52;
        value.Margin = new Thickness(12, 0, 0, 0);
        value.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(value, 2);
        grid.Children.Add(value);

        // Unknown usage and amount-only allowances get no invented bar.
        if (row.RemainingPercent is { } left)
        {
            var bar = new Grid { Height = 4, Margin = new Thickness(0, 7, 0, 0), Tag = "LimitBar" };
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(left, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100 - left, GridUnitType.Star) });
            var track = new Border { CornerRadius = new CornerRadius(2) };
            track.SetResourceReference(Border.BackgroundProperty, "LineBrush");
            Grid.SetColumnSpan(track, 2);
            var fill = new Border { CornerRadius = new CornerRadius(2), Tag = "LimitBarFill" };
            fill.SetResourceReference(Border.BackgroundProperty, row.BarBrushKey);
            bar.Children.Add(track);
            bar.Children.Add(fill);
            Grid.SetRow(bar, 1);
            Grid.SetColumnSpan(bar, 3);
            grid.Children.Add(bar);
        }

        var border = new Border
        {
            Child = grid, Padding = new Thickness(0, 11, 0, 12), BorderThickness = new Thickness(0, 1, 0, 0),
            Background = System.Windows.Media.Brushes.Transparent, ToolTip = row.ResetTooltip
        };
        border.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
        AutomationProperties.SetName(border, string.Join(" · ", new[] { row.Label, row.Note,
            row.RemainingPercent is null ? row.RemainingText : UiText.WidgetLeft(row.RemainingText), row.ResetText }.Where(text => !string.IsNullOrEmpty(text))));
        return border;
    }

    private static TextBlock Caption(string text, double size, string brush)
    {
        var block = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap };
        block.SetResourceReference(TextBlock.ForegroundProperty, brush);
        return block;
    }

    /// <summary>Used percentages, exact reset times and the check time, folded away by default.</summary>
    internal void ShowDetails(bool expanded)
    {
        _detailsExpanded = expanded;
        DetailsPanel.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        ApplyLink(DetailsLink, UiText.T("Details", "세부 정보"), expanded);
    }

    private void OnDetailsLinkClick(object sender, RoutedEventArgs e) => ShowDetails(!_detailsExpanded);

    private void OnHistoryLinkClick(object sender, RoutedEventArgs e)
    {
        if (_historyPanel is not null) _historyPanel.IsExpanded = !_historyPanel.IsExpanded;
    }

    private void ApplyHistoryLink()
    {
        var expanded = _historyPanel?.IsExpanded == true;
        HistoryHost.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        ApplyLink(HistoryLink, UiText.T("Trends", "추이"), expanded);
    }

    /// <summary>A link that opens a section: muted while closed, plain text color while open.</summary>
    private static void ApplyLink(System.Windows.Controls.Button link, string text, bool expanded)
    {
        link.Content = text;
        link.SetResourceReference(ForegroundProperty, expanded ? "TextBrush" : "MutedBrush");
        AutomationProperties.SetName(link, text + " · " + (expanded ? UiText.T("Collapse", "접기") : UiText.T("Expand", "펼치기")));
    }

    private void OnPeriodMenuClick(object sender, RoutedEventArgs e)
    {
        PeriodPopup.IsOpen = true;
        // The press that closes the menu must not open it again.
        PeriodMenuButton.IsHitTestVisible = false;
        (UsagePeriod switch
        {
            UsagePeriodPreference.FiveHour => FiveHourPeriodButton,
            UsagePeriodPreference.Weekly => WeeklyPeriodButton,
            _ => AutoPeriodButton
        }).Focus();
    }

    private void OnPeriodPopupClosed(object? sender, EventArgs e) => PeriodMenuButton.IsHitTestVisible = true;

    private void OnPeriodChoiceClick(object sender, RoutedEventArgs e) => PeriodPopup.IsOpen = false;
}
