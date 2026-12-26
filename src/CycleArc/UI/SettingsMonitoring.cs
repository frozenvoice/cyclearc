using System.Globalization;
using System.Windows.Automation;
using System.Windows.Controls;
using CycleArc.Monitoring;
using Panel = System.Windows.Controls.Panel;
using CheckBox = System.Windows.Controls.CheckBox;
using TextBox = System.Windows.Controls.TextBox;

namespace CycleArc.UI;

public partial class SettingsWindow
{
    private CheckBox _widgetMoney = null!, _widgetResets = null!, _codexBalance = null!,
        _claudeSpend = null!, _cursorSpend = null!, _codexExpiry = null!, _claudeExpiry = null!;
    private Expander _financialGroup = null!;
    private AlertInput _balanceThreshold = null!, _claudeThreshold = null!, _cursorThreshold = null!, _expiryDays = null!;
    private AlertInput[] _alertInputs = [];
    private FinancialAlertOptions EditedFinancialOptions => new()
    {
        CodexLowBalanceEnabled = _codexBalance.IsChecked == true,
        CodexLowBalanceThreshold = _balanceThreshold.Value!.Value,
        ClaudeSpendEnabled = _claudeSpend.IsChecked == true,
        ClaudeSpendThresholdPercent = _claudeThreshold.Value!.Value,
        CursorSpendEnabled = _cursorSpend.IsChecked == true,
        CursorSpendThresholdPercent = _cursorThreshold.Value!.Value,
        CodexResetExpiryEnabled = _codexExpiry.IsChecked == true,
        ClaudeResetExpiryEnabled = _claudeExpiry.IsChecked == true,
        ResetExpiryLeadDays = (int)_expiryDays.Value!.Value
    };

    private bool MonitoringSettingsChanged => _widgetMoney is not null &&
        (_alertInputs.Any(input => input.Value is null)
        || (_widgetMoney.IsChecked == true) != _settings.WidgetFinancialSummaryEnabled
        || (_widgetResets.IsChecked == true) != _settings.WidgetResetSummaryEnabled
        || EditedFinancialOptions != (_settings.FinancialAlerts ?? new()));

    private void InitializeMonitoringSettings(AppSettings settings)
    {
        var options = settings.FinancialAlerts ?? new();
        var widget = new StackPanel();
        _widgetMoney = Toggle(widget, UiText.T("Credit / spending summary", "크레딧·지출 요약"), settings.WidgetFinancialSummaryEnabled);
        _widgetResets = Toggle(widget, UiText.T("Reset credit count", "리셋권 개수"), settings.WidgetResetSummaryEnabled);
        WidgetMonitoringSettingsHost.Children.Add(widget);
        var content = new StackPanel { Margin = new Thickness(16, 0, 0, 12) };
        _codexBalance = Toggle(content, UiText.T("Codex: low credit balance", "Codex: 크레딧 잔액 부족"), options.CodexLowBalanceEnabled);
        _balanceThreshold = Numeric(content, "BalanceThreshold", UiText.T("Alert at or below (credits)", "이하일 때 알림 (크레딧)"),
            options.CodexLowBalanceThreshold, 0, 1_000_000_000);
        _claudeSpend = Toggle(content, UiText.T("Claude: monthly spending cap", "Claude: 월 지출 상한"), options.ClaudeSpendEnabled);
        _claudeThreshold = Numeric(content, "ClaudeThreshold", UiText.T("Monthly cap used (%)", "월 상한 사용 (%)"),
            options.ClaudeSpendThresholdPercent, 1, 100, percent: true);
        _cursorSpend = Toggle(content, UiText.T("Cursor: on-demand cap", "Cursor: 온디맨드 상한"), options.CursorSpendEnabled);
        _cursorThreshold = Numeric(content, "CursorThreshold", UiText.T("On-demand cap used (%)", "온디맨드 상한 사용 (%)"),
            options.CursorSpendThresholdPercent, 1, 100, percent: true);
        _codexExpiry = Toggle(content, UiText.T("Codex: reset expiry", "Codex: 리셋권 만료"), options.CodexResetExpiryEnabled);
        _claudeExpiry = Toggle(content, UiText.T("Claude: reset expiry", "Claude: 리셋권 만료"), options.ClaudeResetExpiryEnabled);
        _expiryDays = Numeric(content, "ExpiryDays", UiText.T("Days before expiry", "만료 전 알림 (일)"),
            options.ResetExpiryLeadDays, 1, 30, whole: true);
        _alertInputs = [_balanceThreshold, _claudeThreshold, _cursorThreshold, _expiryDays];
        var hint = new TextBlock { Text = UiText.T("These alerts work independently of usage alerts. Spending alerts fire at the threshold and again at the cap, using verified amounts only.",
            "사용량 알림과 별개로 동작합니다. 지출은 확인된 금액이 설정한 기준에 이르면 한 번, 상한에 도달하면 다시 알립니다."),
            TextWrapping = TextWrapping.Wrap, FontSize = 11, Margin = new Thickness(0, 8, 0, 0) };
        hint.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        content.Children.Add(hint);
        _financialGroup = new Expander { Content = content, Style = (Style)FindResource("QuietExpander") };
        _financialGroup.SetResourceReference(ForegroundProperty, "TextBrush");
        FinancialSettingsHost.Children.Add(_financialGroup);
        foreach (var toggle in new[] { _codexBalance, _claudeSpend, _cursorSpend, _codexExpiry, _claudeExpiry })
        {
            toggle.Checked += UpdateFinancialHeader;
            toggle.Unchecked += UpdateFinancialHeader;
        }
        UpdateFinancialHeader();
    }

    private void UpdateFinancialHeader(object? sender = null, RoutedEventArgs? args = null)
    {
        var count = new[] { _codexBalance, _claudeSpend, _cursorSpend, _codexExpiry, _claudeExpiry }
            .Count(toggle => toggle.IsChecked == true);
        var status = count == 0 ? UiText.T("Off", "꺼짐") : UiText.T($"{count} on", $"{count}개 켜짐");
        _financialGroup.Header = UiText.T("Credit, spending & expiry alerts", "크레딧·지출·만료 알림") + "  ·  " + status;
    }

    private CheckBox Toggle(Panel host, string label, bool value)
    {
        var box = new CheckBox { IsChecked = value, Style = (Style)FindResource("SettingsSwitch") };
        box.Checked += (_, _) => UpdateApplyState(); box.Unchecked += (_, _) => UpdateApplyState();
        AddRow(host, label, box); return box;
    }

    // A number belongs to the switch above it, so it has no hairline of its own.
    private sealed class AlertInput(TextBox box, FrameworkElement row)
    {
        public TextBox Box { get; } = box;
        public FrameworkElement Row { get; } = row;
        public decimal? Value { get; set; }
    }

    private AlertInput Numeric(Panel host, string name, string label, decimal value, int min, int max,
        bool percent = false, bool whole = false)
    {
        var box = new TextBox { Text = value.ToString(CultureInfo.CurrentCulture), Width = 112, MinHeight = 32,
            Padding = new Thickness(8, 5, 8, 5), VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Right };
        RegisterName(name, box);
        AutomationProperties.SetAutomationId(box, name);
        var row = new StackPanel();
        host.Children.Add(row);
        var text = AddRow(row, label, box, hairline: false);
        text.FontSize = 12; text.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        var input = new AlertInput(box, row);
        var problem = new TextBlock { Style = (Style)FindResource("SettingsHint"), Margin = new Thickness(0, 0, 0, 8),
            Visibility = Visibility.Collapsed };
        problem.SetResourceReference(TextBlock.ForegroundProperty, "DangerBrush");
        row.Children.Add(problem);
        LiveRegion.Mark(problem);
        var error = whole
            ? UiText.T($"Enter a whole number from {min} to {max}.", $"{min}~{max} 사이의 정수를 입력하세요.")
            : UiText.T($"Enter a number from {min} to {max}.", $"{min}~{max} 사이의 숫자를 입력하세요.");
        void Validate()
        {
            var raw = box.Text.Trim();
            if (percent && raw.EndsWith('%')) raw = raw[..^1].TrimEnd();
            // Never accept thousands separators: a mistyped decimal must not change the threshold tenfold.
            var style = whole ? NumberStyles.None : NumberStyles.AllowDecimalPoint;
            var valid = (decimal.TryParse(raw, style, CultureInfo.CurrentCulture, out var number)
                || decimal.TryParse(raw, style, CultureInfo.InvariantCulture, out number)) && number >= min && number <= max;
            input.Value = valid ? number : null;
            var previous = AutomationProperties.GetName(problem);
            problem.Text = valid ? "" : error;
            problem.Visibility = valid ? Visibility.Collapsed : Visibility.Visible;
            if (valid) box.ClearValue(BorderBrushProperty);
            else box.SetResourceReference(BorderBrushProperty, "DangerBrush");
            AutomationProperties.SetHelpText(box, problem.Text);
            AutomationProperties.SetName(problem, problem.Text);
            if (!valid) LiveRegion.Announce(problem, previous);
        }
        Validate();
        box.TextChanged += (_, _) => { Validate(); UpdateApplyState(); };
        return input;
    }

    // The code-built counterpart of the XAML rows.
    private TextBlock AddRow(Panel host, string label, FrameworkElement control, bool hairline = true)
    {
        SetName(control, label);
        var text = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 20, 0) };
        var content = new DockPanel();
        DockPanel.SetDock(control, Dock.Right);
        content.Children.Add(control); content.Children.Add(text);
        var row = new Border { Style = (Style)FindResource("SettingsRow"), Child = content };
        if (!hairline) { row.BorderThickness = new Thickness(0); row.MinHeight = 0; row.Padding = new Thickness(0, 0, 0, 10); }
        host.Children.Add(row);
        return text;
    }

    private bool ValidateMonitoringInputs()
    {
        if (_alertInputs.FirstOrDefault(input => input.Value is null) is { } invalid)
        {
            AlertsTab.IsSelected = true;
            _financialGroup.IsExpanded = true;
            UpdateLayout();
            invalid.Box.Focus();
            invalid.Box.SelectAll();
            // Scrolling to the box alone can leave the reason below the viewport.
            invalid.Row.BringIntoView();
            return false;
        }
        foreach (var input in _alertInputs)
            input.Box.Text = input.Value!.Value.ToString(CultureInfo.CurrentCulture);
        return true;
    }

    private void CommitMonitoringSettings()
    {
        _settings.WidgetFinancialSummaryEnabled = _widgetMoney.IsChecked == true;
        _settings.WidgetResetSummaryEnabled = _widgetResets.IsChecked == true;
        _settings.FinancialAlerts = EditedFinancialOptions;
    }
}
