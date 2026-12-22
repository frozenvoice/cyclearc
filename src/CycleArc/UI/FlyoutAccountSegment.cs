using System.Windows.Automation;
using System.Windows.Controls;
using CycleArc.Codex;
using Button = System.Windows.Controls.Button;
using ToolTip = System.Windows.Controls.ToolTip;

namespace CycleArc.UI;

/// <summary>
/// One account in the popup's switcher: the mini widget's ring, the name and what is left.
/// Everything else the account reports is in the card shown on hover.
/// </summary>
internal static class FlyoutAccountSegment
{
    private static readonly DependencyProperty RenderedProperty =
        DependencyProperty.RegisterAttached("Rendered", typeof(object), typeof(FlyoutAccountSegment));

    private sealed record View(WidgetMiniModel Mark, string Value, AccountSummary.RowView Card)
    {
        // The mark's own limit list is a new array each time; the card already carries every limit.
        public bool Equals(View? other) => other is not null && Value == other.Value && Card == other.Card
            && Mark with { Limits = [] } == other.Mark with { Limits = [] };
        public override int GetHashCode() => Card.GetHashCode();
    }

    public static Button Create(CodexAccountView account, bool selected, UsagePeriodPreference preference, Action select)
    {
        var button = new Button { Style = (Style)Application.Current.FindResource("SwitcherButton"), Tag = account.Profile.Id };
        Update(button, account, selected, preference);
        button.Click += (_, _) => select();
        return button;
    }

    /// <summary>Returns false, keeping every element, when the segment would look exactly the same.</summary>
    public static bool Update(Button button, CodexAccountView account, bool selected, UsagePeriodPreference preference)
    {
        var mark = WidgetMiniModel.From(WidgetAccountModel.From(account, selected, preference));
        var value = mark.IsAvailable ? mark.RemainingText
            : account.Snapshot.Status == CodexQuotaStatus.SignedOut && !account.IsSigningIn ? UiText.T("Sign in", "로그인") : "?";
        var view = new View(mark, value, AccountSummary.Describe(account, selected));
        if (Equals(button.GetValue(RenderedProperty), view)) return false;
        Render(button, view);
        button.SetValue(RenderedProperty, view);
        return true;
    }

    private static void Render(Button button, View view)
    {
        var selected = view.Card.Selected;
        if (selected)
        {
            button.SetResourceReference(System.Windows.Controls.Control.BackgroundProperty, "SwitcherSelectedBrush");
            button.SetResourceReference(System.Windows.Controls.Control.BorderBrushProperty, "LineBrush");
        }
        else
        {
            button.ClearValue(System.Windows.Controls.Control.BackgroundProperty);
            button.ClearValue(System.Windows.Controls.Control.BorderBrushProperty);
        }

        var content = new Grid();
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        // The mark reserves the mini widget's hit area; here that space belongs to the name.
        var mark = new WidgetMiniMark { Open = 1, Margin = new Thickness(-3, 0, 0, 0) };
        mark.SetGround(selected ? "SwitcherSelectedBrush" : "SwitcherBrush", "SwitcherTrackBrush");
        mark.Bind(view.Mark);
        var name = Text(view.Card.DisplayName, "TextBrush", selected);
        name.Margin = new Thickness(1, 0, 0, 0);
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        Grid.SetColumn(name, 1);
        var value = Text(view.Value, view.Mark.IsWarning ? "StaleBrush" : view.Mark.IsExhausted ? "DangerBrush"
            : view.Mark.IsAvailable ? "TextBrush" : "MutedBrush", bold: true);
        value.Margin = new Thickness(5, 0, 0, 0);
        Grid.SetColumn(value, 2);
        content.Children.Add(mark);
        content.Children.Add(name);
        content.Children.Add(value);
        button.Content = content;

        var card = AccountSummary.Content(view.Card);
        card.Width = 280;
        Grid.SetIsSharedSizeScope(card, true);
        // The card already says some of the tooltip's lines; only the rest is added below it.
        var said = Texts(card).ToHashSet(StringComparer.Ordinal);
        var identity = Text(string.Join(Environment.NewLine, view.Card.Tooltip.Split('\n').Select(line => line.TrimEnd('\r'))
            .Where(line => !said.Contains(line))), "MutedBrush", bold: false);
        identity.FontSize = 11;
        identity.TextWrapping = TextWrapping.Wrap;
        identity.Margin = new Thickness(0, 8, 0, 0);
        card.Children.Add(identity);
        // A refresh while the card is open replaces its content instead of closing it.
        if (button.ToolTip is ToolTip tip) tip.Content = card;
        else button.ToolTip = new ToolTip { Content = card };
        AutomationProperties.SetName(button, view.Card.AutomationName);
    }

    private static IEnumerable<string> Texts(DependencyObject root)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            if (child is TextBlock text) yield return text.Text;
            foreach (var nested in Texts(child)) yield return nested;
        }
    }

    private static TextBlock Text(string text, string brush, bool bold)
    {
        var block = new TextBlock
        {
            Text = text, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal
        };
        block.SetResourceReference(TextBlock.ForegroundProperty, brush);
        return block;
    }
}
