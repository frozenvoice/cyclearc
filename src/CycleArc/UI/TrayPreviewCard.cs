using System.Windows.Controls;
using CycleArc.Codex;
using CycleArc.Models;
using CycleArc.Providers.Claude;
using CycleArc.Providers.Cursor;
using CycleArc.Providers.Usage;

namespace CycleArc.UI;

/// <summary>
/// What the tray icon stands for: the selected account with every limit, what the icon itself shows,
/// and the ring and remainder of each other account.
/// </summary>
internal static class TrayPreviewCard
{
    private const int MaximumOthers = 8;

    public static StackPanel Create(UsageAccountOverview overview, TrayIconStyle style)
    {
        if (overview.Selected is not { } selected)
        {
            var empty = new StackPanel { Width = 260 };
            empty.Children.Add(Text(UiText.ProductName, 12.5, "TextBrush", bold: true));
            empty.Children.Add(Note(UiText.T("No usage yet. Connect an account in Manage accounts.", "사용량 대기 중 · 계정 관리에서 연결 상태를 확인하세요.")));
            return empty;
        }

        var now = DateTimeOffset.Now;
        var snapshot = selected.Snapshot;
        var view = AccountSummary.Describe(selected, selected: true);
        if (view.Quotas is null && string.IsNullOrEmpty(view.Notice))
            view = view with { Notice = UiText.T("Usage is not known yet.", "사용량을 아직 확인하지 못했습니다.") };
        // The receipt line below always has the full time and source.
        var card = AccountSummary.Content(view with { Receipt = null }, Mark(new WidgetMiniMark(26), WidgetMiniModel.From(WidgetAccountModel.From(selected, true, overview.Preference))));
        card.Width = 280;
        Grid.SetIsSharedSizeScope(card, true);

        var ring = CodexRingPresentation.From(snapshot, overview.Preference, overview.RepresentativeWindow(now));
        var notes = new List<string>();
        // The bars show what is left; the icon counts what is used unless it is set to what is left.
        if (ring.IsAvailable && style != TrayIconStyle.LeftNumber)
        {
            var used = string.Join(' ', ring.CenterSubLabel.Split('\n', StringSplitOptions.TrimEntries)) + " " + ring.CenterValueText;
            notes.Add(UiText.T("Icon: ", "아이콘: ") + used);
        }
        if (CodexIdentityPresentation.NeedsReconnection(snapshot))
            notes.Add(CodexIdentityPresentation.Explanation(snapshot));
        else if (snapshot.Provider == UsageProviderId.Claude && !ClaudeUsagePresentation.IsUnconnected(selected))
        {
            notes.Add(ClaudeUsagePresentation.LastReceivedText(snapshot) + " · " + ClaudeUsagePresentation.SourceShortText(snapshot));
            notes.Add(UiText.T("Web·Desktop·Code shared quota", "Web·Desktop·Code 공유 한도"));
        }
        else if (CursorUsagePresentation.IsCursor(snapshot) && view.Updated is null)
            notes.Add(CursorUsagePresentation.UpdatedText(snapshot));
        for (var index = 0; index < notes.Count; index++) card.Children.Add(Note(notes[index], index == 0 ? 9 : 2));

        var others = overview.Accounts.Where(account => account.Profile.Id != selected.Profile.Id).ToArray();
        if (others.Length == 0) return card;
        var line = new Border { Height = 1, Margin = new Thickness(0, 10, 0, 5) };
        line.SetResourceReference(Border.BackgroundProperty, "LineBrush");
        card.Children.Add(line);
        foreach (var account in others.Take(MaximumOthers)) card.Children.Add(Other(account, overview.Preference));
        if (others.Length > MaximumOthers)
            card.Children.Add(Note(UiText.T($"{others.Length - MaximumOthers} more", $"{others.Length - MaximumOthers}개 더 있음"), 3));
        return card;
    }

    private static DockPanel Other(CodexAccountView account, UsagePeriodPreference preference)
    {
        var row = new DockPanel { Tag = "TrayPreviewAccount" };
        var model = WidgetMiniModel.From(WidgetAccountModel.From(account, false, preference));
        var mark = Mark(new WidgetMiniMark(), model);
        // The mark's own cell is wider than its ring; line the ring up with the large one's centre.
        mark.Margin = new Thickness(1, 0, 0, 0);
        DockPanel.SetDock(mark, Dock.Left);
        row.Children.Add(mark);
        // The popup's precision, as in the rows above.
        var remaining = CodexRingPresentation.For(account, preference, DateTimeOffset.Now).RemainingValueText;
        var value = Text(model.IsAvailable ? UiText.WidgetLeft(remaining) : "?", 12,
            model.IsWarning ? "StaleBrush" : model.IsExhausted ? "DangerBrush" : model.IsAvailable ? "TextBrush" : "MutedBrush", bold: true);
        value.Margin = new Thickness(10, 0, 0, 0);
        DockPanel.SetDock(value, Dock.Right);
        row.Children.Add(value);
        var name = Text(account.DisplayName, 12, "TextBrush", bold: false);
        name.Margin = new Thickness(8, 0, 0, 0);
        row.Children.Add(name);
        return row;
    }

    private static WidgetMiniMark Mark(WidgetMiniMark mark, WidgetMiniModel model)
    {
        mark.Open = 1;
        mark.SetGround("CardBrush", "SwitcherTrackBrush");
        mark.Bind(model);
        return mark;
    }

    private static TextBlock Note(string text, double top = 4)
    {
        var note = Text(text, 11, "MutedBrush", bold: false);
        note.TextTrimming = TextTrimming.None;
        note.TextWrapping = TextWrapping.Wrap;
        note.Margin = new Thickness(0, top, 0, 0);
        return note;
    }

    private static TextBlock Text(string text, double size, string brush, bool bold)
    {
        var block = new TextBlock { Text = text, FontSize = size, TextTrimming = TextTrimming.CharacterEllipsis,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center };
        block.SetResourceReference(TextBlock.ForegroundProperty, brush);
        return block;
    }
}
