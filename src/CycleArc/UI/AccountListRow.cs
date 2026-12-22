using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using CycleArc.Codex;
using CycleArc.Providers.Usage;
using Button = System.Windows.Controls.Button;

namespace CycleArc.UI;

/// <summary>
/// One account in the account window: the shared ring, the name and one line of what is left.
/// Clicking it selects the account; editing is in the part the window unfolds below it.
/// </summary>
internal static class AccountListRow
{
    // The output each row was last rendered from. An unchanged output keeps the existing
    // elements, so a rebind does not rebuild or re-lay out the row.
    private static readonly DependencyProperty RenderedProperty =
        DependencyProperty.RegisterAttached("Rendered", typeof(object), typeof(AccountListRow));

    private sealed record View(WidgetMiniModel Mark, AccountSummary.RowView Card, bool Displayable)
    {
        // The mark's own limit list is a new array each time; the card already carries every limit.
        public bool Equals(View? other) => other is not null && Displayable == other.Displayable && Card == other.Card
            && Mark with { Limits = [] } == other.Mark with { Limits = [] };
        public override int GetHashCode() => Card.GetHashCode();
    }

    public static Button Create(CodexAccountView account, bool selected, Action select)
    {
        var button = new Button { Style = (Style)Application.Current.FindResource("AccountListButton"), Tag = account.Profile.Id };
        ToolTipService.SetShowOnDisabled(button, true);
        Update(button, account, selected);
        button.Click += (_, _) => select();
        return button;
    }

    /// <summary>Returns false, keeping every element, when the row would look exactly the same.</summary>
    public static bool Update(Button button, CodexAccountView account, bool selected)
    {
        var view = new View(WidgetMiniModel.From(WidgetAccountModel.From(account, selected)),
            AccountSummary.Describe(account, selected), UsageAccountOverview.CanDisplay(account));
        if (Equals(button.GetValue(RenderedProperty), view)) return false;
        button.Content = Content(view);
        button.ToolTip = view.Displayable ? view.Card.Tooltip
            : UiText.T("Connect this profile to show it in the main view.", "이 프로필을 연결하면 메인 화면에 표시됩니다.");
        AutomationProperties.SetName(button, view.Card.AutomationName);
        button.SetValue(RenderedProperty, view);
        return true;
    }

    private static Grid Content(View view)
    {
        var card = view.Card;
        var content = new Grid();
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var mark = new WidgetMiniMark(30) { Open = 1, VerticalAlignment = VerticalAlignment.Center };
        mark.SetGround("BgBrush", "SwitcherTrackBrush");
        mark.Bind(view.Mark);
        content.Children.Add(mark);

        var lines = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(lines, 1);
        content.Children.Add(lines);

        var heading = new DockPanel();
        var status = Text(card.Status, 12, card.Stale ? "StaleBrush" : "MutedBrush");
        status.Margin = new Thickness(12, 0, 0, 0);
        status.Visibility = card.ShowStatus ? Visibility.Visible : Visibility.Collapsed;
        DockPanel.SetDock(status, Dock.Right);
        heading.Children.Add(status);
        var identity = new Grid { HorizontalAlignment = HorizontalAlignment.Left };
        identity.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        identity.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var name = Text(card.DisplayName, 13, "TextBrush");
        name.FontWeight = FontWeights.SemiBold;
        identity.Children.Add(name);
        var provider = new UsageProviderBadge { Provider = card.Provider, Quiet = true, Margin = new Thickness(8, 0, 0, 0) };
        Grid.SetColumn(provider, 1);
        identity.Children.Add(provider);
        heading.Children.Add(identity);
        lines.Children.Add(heading);

        lines.Children.Add(card.Quotas is { } quotas ? Quotas(quotas) : Line(card.Notice ?? "", "MutedBrush"));
        if (card.Receipt is not null)
        {
            var receipt = Line(card.Receipt, "MutedBrush");
            receipt.ToolTip = card.ReceiptTooltip;
            lines.Children.Add(receipt);
        }
        if (card.Updated is not null) lines.Children.Add(Line(card.Updated, card.Stale ? "StaleBrush" : "MutedBrush"));
        if (card.Duplicate)
            lines.Children.Add(Line(UiText.T("Same reported login email as another profile", "다른 프로필과 같은 로그인 이메일로 조회됨"), "MutedBrush"));
        return content;
    }

    // Every limit the provider reported is named; a long list wraps between limits.
    private static TextBlock Quotas(AccountSummary.QuotaRowViews quotas)
    {
        var line = Line("", "MutedBrush");
        line.Tag = "AccountQuotaLine";
        for (var index = 0; index < quotas.Items.Length; index++)
        {
            var quota = quotas.Items[index];
            if (index > 0) line.Inlines.Add(new Run(", "));
            // No-break spaces and hyphens keep a limit's name and value on one line.
            line.Inlines.Add(new Run(NoBreak(quota.Label) + "\u00a0"));
            var value = new Run(NoBreak(quota.Remainder));
            value.SetResourceReference(TextElement.ForegroundProperty, "TextBrush");
            line.Inlines.Add(value);
        }
        return line;
    }

    private static string NoBreak(string text) => text.Replace(' ', '\u00a0').Replace('-', '\u2011');

    private static TextBlock Line(string text, string brush)
    {
        var line = Text(text, 12, brush);
        line.TextTrimming = TextTrimming.None;
        line.TextWrapping = TextWrapping.Wrap;
        line.Margin = new Thickness(0, 2, 0, 0);
        return line;
    }

    private static TextBlock Text(string text, double size, string brush)
    {
        var block = new TextBlock { Text = text, FontSize = size, TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center };
        block.SetResourceReference(TextBlock.ForegroundProperty, brush);
        return block;
    }
}
