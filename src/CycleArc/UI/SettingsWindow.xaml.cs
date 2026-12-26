using System.IO;
using System.Reflection;
using CycleArc.Codex;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace CycleArc.UI;

public partial class SettingsWindow : Window
{
    private readonly AppSettings _settings;
    public event Action<AppSettings>? Saved;
    /// The slider position while dragging, and the applied value again when the window closes
    /// without applying it. Only the widget ground is previewed; nothing is saved.
    public event Action<double>? WidgetOpacityPreviewed;
    public event Action? OpenLogsRequested;
    public event Action? AccountsRequested;
    public bool ResetWidgetPositionOnSave { get; private set; }
    private bool _ready;
    private bool _discardConfirmed;
    // Offline UI tests answer the close prompt; production always asks the person.
    internal Func<SettingsCloseChoice>? ConfirmCloseForTest { get; set; }
    internal static Func<SettingsCloseChoice>? DefaultCloseChoiceForTest { get; set; }

    public SettingsWindow(AppSettings settings)
    {
        InitializeComponent();
        _settings = settings;
        Title = UiText.ProductName + " · " + UiText.Settings;
        WindowHeading.Text = UiText.Settings;
        var buildVersion = AppVersionDisplay.Full(typeof(SettingsWindow).Assembly);
        VersionText.Text = "v" + AppVersionDisplay.Short(typeof(SettingsWindow).Assembly);
        VersionText.ToolTip = buildVersion;
        AutomationProperties.SetName(VersionText, UiText.T("Current version", "현재 실행 버전") + " " + buildVersion);
        GeneralTab.Header = UiText.T("General", "일반");
        WidgetTab.Header = UiText.T("Widget", "위젯");
        AlertsTab.Header = UiText.T("Alerts", "알림");
        ConnectionTab.Header = UiText.T("Connection", "연결");
        ThemeLabel.Text = UiText.T("Theme", "테마");
        ThemeBox.ItemsSource = new[] { UiText.T("System", "시스템"), UiText.T("Light", "밝게"), UiText.T("Dark", "어둡게") };
        ThemeBox.SelectedIndex = (int)settings.Theme;
        LanguageLabel.Text = UiText.T("Language", "언어");
        LanguageBox.ItemsSource = new[] { "한국어", "English" };
        LanguageBox.SelectedIndex = settings.UiLanguage == UiLanguage.Korean ? 0 : 1;
        UsageBasisLabel.Text = UiText.T("Show usage as", "표시 기준");
        UsageBasisHint.Text = UiText.T("Every number, ring, bar and alert follows this.",
            "모든 화면의 숫자·링·막대와 알림에 함께 적용합니다.");
        UsageBasisBox.ItemsSource = new[] { UiText.T("What is left (default)", "남은 양 (기본값)"), UiText.T("What is used", "사용한 양") };
        UsageBasisBox.SelectedIndex = (int)settings.UsageDisplayBasis;
        SetName(UsageBasisBox, UsageBasisLabel.Text);
        IconLabel.Text = UiText.T("Tray icon", "트레이 아이콘");
        IconBox.ItemsSource = new[] { UiText.T("Number", "숫자"), UiText.T("Ring", "링") };
        IconBox.SelectedIndex = settings.TrayIconStyle == TrayIconStyle.ProgressRing ? 1 : 0;
        TrayDetails.Header = UiText.T("Display period & tray guide", "표시 기간·트레이 안내");
        StartupLabel.Text = UiText.StartWithWindows;
        StartupBox.IsChecked = settings.StartWithWindows;
        StartupBox.IsEnabled = !InstalledApp.IsPortable;
        if (InstalledApp.IsPortable) StartupBox.ToolTip = UiText.T(
            "Configure Windows startup from the installed app. Its saved preference is kept.",
            "Windows 자동 시작은 설치형 앱에서 설정하세요. 기존 설정은 유지됩니다.");
        EdgeSnapLabel.Text = UiText.T("Snap windows to screen edges", "화면 가장자리에 자동 정렬");
        EdgeSnapBox.IsChecked = settings.SnapWindowsToScreenEdges;
        HotkeyLabel.Text = UiText.T($"Open the popup with {GlobalHotkey.DisplayText}", $"{GlobalHotkey.DisplayText}로 팝업 열기");
        HotkeyHint.Text = UiText.T("Works from any app. Press it again to hide the popup.", "어느 앱에서든 동작합니다. 다시 누르면 팝업을 숨깁니다.");
        HotkeyBox.IsChecked = settings.GlobalHotkeyEnabled;
        SetName(HotkeyBox, HotkeyLabel.Text);
        UsageAlertsLabel.Text = UiText.T("Usage alerts", "사용량 알림");
        UsageAlertsBox.IsChecked = settings.UsageAlertsEnabled;
        UsageAlertsHint.Text = UiText.T("Once near the limit and once when it runs out, per account and period.",
            "계정과 기간별로 한도 임박과 소진을 한 번씩 알립니다.");
        UsageAlertThresholdLabel.Text = UiText.T("Near-limit alert at", "한도 임박 알림 기준");
        ShowAlertThresholds(UsageAlertOptions.NearLimitChoices.ToList().IndexOf(settings.UsageAlertNearLimitPercent));
        // The same thresholds, worded in the basis chosen above before it is even applied.
        UsageBasisBox.SelectionChanged += (_, _) => ShowAlertThresholds(UsageAlertThresholdBox.SelectedIndex);
        UsageAlertRestoredLabel.Text = UiText.T("Available again", "다시 사용 가능");
        UsageAlertRestoredHint.Text = UiText.T("After a limit runs out, notify when it resets and has room again.",
            "소진된 한도가 리셋되어 다시 쓸 수 있을 때 알립니다.");
        UsageAlertRestoredBox.IsChecked = settings.UsageAlertRestoredEnabled;
        UsageAlertPaceLabel.Text = UiText.T("Likely to run out before reset", "리셋 전 소진 예상");
        UsageAlertPaceHint.Text = UiText.T("Once per period based on your current pace in Codex or Claude.",
            "Codex와 Claude에서 현재 속도로 리셋 전에 소진될 때 한 번 알립니다.");
        UsageAlertPaceBox.IsChecked = settings.UsageAlertPaceEnabled;
        SetName(UsageAlertPaceBox, UsageAlertPaceLabel.Text);
        SetName(UsageAlertThresholdBox, UsageAlertThresholdLabel.Text);
        SetName(UsageAlertRestoredBox, UsageAlertRestoredLabel.Text);
        CursorActivityLabel.Text = UiText.T("Show the model of the last Cursor request on this PC", "이 PC의 최근 Cursor 요청 모델 표시");
        CursorActivityHint.Text = UiText.T(
            "Adds or removes only CycleArc’s entries in hooks.json. Stores the model, reasoning setting, account hash and time. Never stores prompts, code or tool output. Quota checks stay on schedule.",
            "hooks.json에서 CycleArc 항목만 추가하거나 제거합니다. 모델·추론 설정·계정 해시·수신 시각만 저장합니다. 대화·코드·도구 출력은 저장하지 않으며 잔여량 확인 주기는 그대로입니다.");
        CursorActivityBox.IsChecked = settings.CursorActivityEnabled;
        EdgeSnapBox.ToolTip = UiText.T("Applies to the widget and detail popup. Hold Shift when releasing a drag to skip snapping.",
            "위젯과 상세 팝업에 적용합니다. Shift를 누른 채 드래그를 끝내면 이번 정렬을 생략합니다.");
        EdgeSnapHint.Text = UiText.T("Widget and detail popup. Hold Shift to skip a snap.", "위젯과 상세 팝업에 적용합니다. Shift를 누르고 놓으면 생략합니다.");
        TrayHint.Text = UiText.T(
            "The tray counts the same way as the popup and widget, as large digits without the % sign: 33 means 33% left, or 33% used if you show what is used. The background is transparent and text follows your Windows taskbar theme. The ring adds the same value as an arc. Unknown usage shows ?. Check the tooltip or detail card for status.",
            "트레이는 팝업·위젯과 같은 기준의 값을 % 기호 없이 큰 숫자로 표시합니다. 33은 33% 남음이며, 표시 기준이 사용한 양이면 33% 사용입니다. 배경은 투명하고 글자색은 Windows 작업표시줄 테마에 맞춰 바뀝니다. 링은 같은 값을 원호로도 표시합니다. 알 수 없는 값은 ?로 표시합니다. 상태는 툴팁이나 상세 카드에서 확인하세요.");
        TrayHint.Text += Environment.NewLine + Environment.NewLine + UiText.T(
            "Choose Auto, 5 hours or Weekly in the detail popup. Auto prefers a known 5-hour limit, then weekly. If the requested period is unavailable, the popup identifies the period shown instead. The same preference applies to detail, tray and widget. Selecting an account changes only the account displayed in CycleArc.",
            "상세 팝업에서 자동·5시간·주간을 선택하세요. 자동은 확인된 5시간 한도를 우선하고 다음으로 주간을 표시합니다. 선택한 기간이 미제공이면 대신 표시하는 기간을 팝업에서 안내합니다. 상세·트레이·위젯에 같은 기준이 적용됩니다. 계정 선택은 CycleArc에 표시할 계정만 변경합니다.");
        ResetWidgetLabel.Text = UiText.T("Widget position", "위젯 위치");
        ResetWidgetPositionButton.Content = UiText.T("Reset", "초기화");
        SetName(ResetWidgetPositionButton, UiText.T("Reset widget position", "위젯 위치 초기화"));
        ResetWidgetPositionButton.ToolTip = UiText.T("Move the widget to the primary screen when you apply or save.", "적용하거나 저장하면 위젯을 기본 화면으로 이동합니다.");
        WidgetHint.Text = UiText.T("Keep a small usage display on your desktop. Drag it to move.", "작은 사용률 표시를 바탕화면에 둡니다. 드래그해서 위치를 옮길 수 있습니다.");
        WidgetLabel.Text = UiText.T("Show widget", "위젯 표시");
        ResetWidgetHint.Text = UiText.T("Bring it back to the primary display on apply or save.", "적용하거나 저장하면 기본 화면으로 위치를 되돌립니다.");
        WidgetBox.IsChecked = settings.FloatingWidgetEnabled;
        WidgetOpacityLabel.Text = UiText.T("Opacity", "불투명도");
        WidgetOpacityBox.Value = settings.WidgetOpacity;
        UpdateOpacityText();
        WidgetTopLabel.Text = UiText.T("Always on top", "항상 위에 표시");
        WidgetTopBox.IsChecked = settings.WidgetAlwaysOnTop;
        WidgetClickThroughLabel.Text = UiText.T("Click through", "클릭 통과");
        WidgetClickThroughBox.IsChecked = settings.WidgetClickThrough;
        WidgetClickThroughBox.ToolTip = UiText.T("Mouse clicks pass to the window behind the widget.", "마우스 클릭이 위젯 뒤의 창에 전달됩니다.");
        WidgetClickThroughHint.Text = (string)WidgetClickThroughBox.ToolTip;
        WidgetMiniLabel.Text = UiText.T("Mini widget", "미니 위젯");
        WidgetMiniHint.Text = UiText.T("One slim pill: numbers for the selected account, a small ring for each of the others.",
            "선택한 계정은 숫자로, 나머지 계정은 작은 링으로 보여 주는 얇은 위젯입니다.");
        WidgetMiniBox.IsChecked = settings.WidgetMini;
        SetName(WidgetMiniBox, WidgetMiniLabel.Text);
        WidgetCompactLabel.Text = UiText.T("Compact accounts", "간단히 표시");
        WidgetCompactHint.Text = UiText.T("Show each account's name and ring only. Period details stay in the popup.",
            "계정별 이름과 링만 표시합니다. 기간별 세부 정보는 팝업에서 확인하세요.");
        WidgetCompactBox.IsChecked = settings.WidgetCompact;
        SetName(WidgetCompactBox, WidgetCompactLabel.Text);
        InitializeMonitoringSettings(settings);
        AccountsLabel.Text = UiText.T("Accounts", "계정");
        AccountSummary.Text = UiText.T("Connect, rename and reorder accounts.", "계정을 연결하고 별명과 표시 순서를 정하세요.");
        ConnectionHelp.Header = UiText.T("Connection guide", "계정 연결 안내");
        CodexHint.Text = UiText.T("CycleArc uses the Codex CLI installed on this PC for sign-in and quota checks. Codex CLI must be installed separately.",
            "CycleArc는 이 PC에 설치된 Codex CLI로 로그인과 사용량 조회를 진행합니다. Codex CLI는 별도로 설치되어 있어야 합니다.");
        ConnectionSteps.Text = UiText.T("Open Manage accounts → Add an account. Sign in to Codex or find a local login. For Claude, sign in to the same account in Claude Desktop. Cursor uses the account signed in on this PC.\n\nSelect an account to show it in CycleArc. Open … to reconnect it, rename it or move it.",
            "계정 관리 → 계정 추가를 여세요. Codex는 새로 로그인하거나 이 PC의 로그인을 찾을 수 있습니다. Claude는 Claude Desktop에도 같은 계정으로 로그인하세요. Cursor는 이 PC에 로그인한 계정을 사용합니다.\n\n계정을 선택하면 CycleArc에 표시됩니다. … 버튼에서 다시 연결하거나 별명과 순서를 바꿀 수 있습니다.");
        ManageAccountsButton.Content = UiText.T("Manage accounts", "계정 관리");
        CodexExeLabel.Text = UiText.CodexExecutable;
        CodexExeBox.Text = settings.CodexExePath ?? "";
        BrowseCodexButton.Content = UiText.T("Browse…", "찾아보기…");
        BrowseCodexButton.ToolTip = UiText.T("Choose codex.exe or codex.cmd", "codex.exe 또는 codex.cmd 선택");
        SetName(BrowseCodexButton, (string)BrowseCodexButton.ToolTip);
        CodexExeBox.TextChanged += (_, _) => UpdateCodexPathProblem();
        UpdateCodexPathProblem();
        AutoDetectHint.Text = UiText.T("Detect automatically", "자동으로 찾기");
        CodexPathHint.Text = UiText.T("Leave blank to detect automatically, or enter the full path to codex.exe or codex.cmd. Apply changes before opening Manage accounts.",
            "비워 두면 자동으로 찾습니다. 직접 지정하려면 codex.exe 또는 codex.cmd의 전체 경로를 입력하고 적용한 뒤 계정 관리를 여세요.");
        RefreshScheduleTitle.Text = UiText.T("Automatic refresh", "자동 확인");
        RefreshIntervalBox.ItemsSource = AppSettings.CodexRefreshIntervals.Select(minutes =>
            minutes == 5 ? UiText.T("5 minutes (default)", "5분 (기본값)") :
            minutes == 1 ? UiText.T("1 minute", "1분") : UiText.T($"{minutes} minutes", $"{minutes}분")).ToArray();
        RefreshIntervalBox.SelectedIndex = AppSettings.CodexRefreshIntervals.ToList().IndexOf(settings.CodexRefreshIntervalMinutes);
        SetName(RefreshIntervalBox, RefreshScheduleTitle.Text);
        RefreshScheduleHint.Text = UiText.T("Pauses while Windows is locked. No Claude Code model requests.",
            "Windows 잠금 중에는 쉽니다. Claude Code 모델 요청은 쓰지 않습니다.");
        LogsButton.Content = UiText.T("Open logs", "로그 열기");
        SaveButton.Content = new System.Windows.Controls.TextBlock
        {
            Text = UiText.Save, Foreground = (Brush)FindResource("OnAccentBrush")
        };
        CancelButton.Content = UiText.T("Cancel", "취소");
        ApplyButton.Content = UiText.T("Apply", "적용");
        ApplyButton.ToolTip = UiText.T("Apply the changes and keep this window open.", "변경 사항을 적용하고 이 창을 열어 둡니다.");
        CloseSettingsButton.ToolTip = UiText.Close;
        SetName(CloseSettingsButton, UiText.Close);
        SetName(ThemeBox, ThemeLabel.Text); SetName(LanguageBox, LanguageLabel.Text);
        SetName(IconBox, IconLabel.Text); SetName(StartupBox, StartupLabel.Text);
        SetName(EdgeSnapBox, EdgeSnapLabel.Text);
        SetName(UsageAlertsBox, UsageAlertsLabel.Text);
        SetName(CursorActivityBox, CursorActivityLabel.Text);
        SetName(WidgetBox, WidgetLabel.Text); SetName(WidgetTopBox, WidgetTopLabel.Text);
        SetName(WidgetClickThroughBox, WidgetClickThroughLabel.Text);
        SetName(WidgetOpacityBox, WidgetOpacityLabel.Text); SetName(CodexExeBox, CodexExeLabel.Text);
        SourceInitialized += (_, _) => FitWorkArea();
        // Any edit re-evaluates Apply, so it is enabled exactly while something differs.
        RoutedEventHandler changed = (_, _) => UpdateApplyState();
        AddHandler(ToggleButton.CheckedEvent, changed);
        AddHandler(ToggleButton.UncheckedEvent, changed);
        AddHandler(Selector.SelectionChangedEvent, new System.Windows.Controls.SelectionChangedEventHandler((_, _) => UpdateApplyState()));
        AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent, new System.Windows.Controls.TextChangedEventHandler((_, _) => UpdateApplyState()));
        AddHandler(RangeBase.ValueChangedEvent, new RoutedPropertyChangedEventHandler<double>((_, _) => UpdateApplyState()));
        // Closing without applying takes the widget back to the opacity it actually has.
        Closing += OnClosing;
        Closed += (_, _) => WidgetOpacityPreviewed?.Invoke(_settings.WidgetOpacity);
        _outside = OutsideOptions();
        _ready = true;
        UpdateApplyState();
    }

    // Explorer's "Copy as path" adds quotes; the saved path never keeps them.
    private string? EditedCodexExePath => CodexExeBox.Text.Trim().Trim('"').Trim() is { Length: > 0 } path ? path : null;
    private int EditedRefreshInterval => AppSettings.CodexRefreshIntervals[
        Math.Clamp(RefreshIntervalBox.SelectedIndex, 0, AppSettings.CodexRefreshIntervals.Count - 1)];
    private AppTheme EditedTheme => (AppTheme)Math.Clamp(ThemeBox.SelectedIndex, 0, 2);
    private UiLanguage EditedLanguage => LanguageBox.SelectedIndex == 0 ? UiLanguage.Korean : UiLanguage.English;
    private TrayIconStyle EditedTrayIconStyle => IconBox.SelectedIndex == 1 ? TrayIconStyle.ProgressRing : TrayIconStyle.Number;
    private UsageDisplayBasis EditedUsageBasis => UsageBasisBox.SelectedIndex == 1 ? UsageDisplayBasis.Used : UsageDisplayBasis.Left;
    private int EditedAlertThreshold => UsageAlertOptions.NearLimitChoices[
        Math.Clamp(UsageAlertThresholdBox.SelectedIndex, 0, UsageAlertOptions.NearLimitChoices.Count - 1)];

    internal bool HasPendingChanges =>
        ResetWidgetPositionOnSave
        || MonitoringSettingsChanged
        || EditedCodexExePath != _settings.CodexExePath
        || EditedRefreshInterval != _settings.CodexRefreshIntervalMinutes
        || EditedTheme != _settings.Theme
        || EditedLanguage != _settings.UiLanguage
        || EditedTrayIconStyle != _settings.TrayIconStyle
        || EditedUsageBasis != _settings.UsageDisplayBasis
        || (StartupBox.IsChecked == true) != _settings.StartWithWindows
        || (WidgetBox.IsChecked == true) != _settings.FloatingWidgetEnabled
        // The slider cannot go below the applied floor, so an older lower value is not an edit.
        || Math.Abs(WidgetOpacityBox.Value - Math.Clamp(_settings.WidgetOpacity, WidgetOpacityBox.Minimum, 1)) > 0.001
        || (WidgetTopBox.IsChecked == true) != _settings.WidgetAlwaysOnTop
        || (WidgetClickThroughBox.IsChecked == true) != _settings.WidgetClickThrough
        || (WidgetMiniBox.IsChecked == true) != _settings.WidgetMini
        || (WidgetCompactBox.IsChecked == true) != _settings.WidgetCompact
        || (EdgeSnapBox.IsChecked == true) != _settings.SnapWindowsToScreenEdges
        || (HotkeyBox.IsChecked == true) != _settings.GlobalHotkeyEnabled
        || (UsageAlertsBox.IsChecked == true) != _settings.UsageAlertsEnabled
        || EditedAlertThreshold != _settings.UsageAlertNearLimitPercent
        || (UsageAlertRestoredBox.IsChecked == true) != _settings.UsageAlertRestoredEnabled
        || (UsageAlertPaceBox.IsChecked == true) != _settings.UsageAlertPaceEnabled
        || (CursorActivityBox.IsChecked == true) != _settings.CursorActivityEnabled;

    private void ShowAlertThresholds(int selected)
    {
        UsageAlertThresholdBox.ItemsSource = UsageAlertOptions.NearLimitChoices.Select(used =>
        {
            var text = EditedUsageBasis == UsageDisplayBasis.Used
                ? UiText.T($"{used}% used", $"{used}% 사용") : UiText.T($"{100 - used}% left", $"{100 - used}% 남음");
            return used == (int)UsageRingBands.NearLimitPercent ? text + UiText.T(" (default)", " (기본값)") : text;
        }).ToArray();
        UsageAlertThresholdBox.SelectedIndex = selected;
    }

    private void UpdateApplyState()
    {
        if (_ready) ApplyButton.IsEnabled = HasPendingChanges;
    }

    internal void SyncCursorActivity(bool enabled)
    {
        CursorActivityBox.IsChecked = enabled;
        UpdateApplyState();
    }

    // The options the widget and the tray menu can also change while this window is open.
    private (bool Widget, bool Mini, bool Top, bool ClickThrough, bool Startup) _outside;
    private (bool, bool, bool, bool, bool) OutsideOptions() => (_settings.FloatingWidgetEnabled, _settings.WidgetMini,
        _settings.WidgetAlwaysOnTop, _settings.WidgetClickThrough, _settings.StartWithWindows);

    /// <summary>
    /// Shows an option that was just changed on the widget or in the tray menu, so saving here does
    /// not take it back. Edits to every other option stay as they are.
    /// </summary>
    internal void SyncOutsideChanges()
    {
        var shown = _outside;
        _outside = OutsideOptions();
        if (_outside.Widget != shown.Widget) WidgetBox.IsChecked = _outside.Widget;
        if (_outside.Mini != shown.Mini) WidgetMiniBox.IsChecked = _outside.Mini;
        if (_outside.Top != shown.Top) WidgetTopBox.IsChecked = _outside.Top;
        if (_outside.ClickThrough != shown.ClickThrough) WidgetClickThroughBox.IsChecked = _outside.ClickThrough;
        if (_outside.Startup != shown.Startup) StartupBox.IsChecked = _outside.Startup;
        UpdateApplyState();
    }

    private static void SetName(DependencyObject control, string text) => AutomationProperties.SetName(control, text);

    private void FitWorkArea()
    {
        var work = DesktopWorkAreas.ForPlacement(this);
        MaxWidth = Math.Max(320, work.Width - 24);
        MinWidth = Math.Min(MinWidth, MaxWidth);
        Width = Math.Min(Width, MaxWidth);
        MaxHeight = Math.Max(320, work.Height - 24);
        MinHeight = Math.Min(MinHeight, MaxHeight);
        Height = Math.Min(Height, MaxHeight);
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (!TryCommit()) return;
        _discardConfirmed = true;
        Close();
    }

    // Apply runs the same save path as Save and keeps the window open, so the widget, tray and
    // popup can be checked before closing. Cancel afterwards keeps what was applied.
    private void OnApply(object sender, RoutedEventArgs e)
    {
        if (!TryCommit()) return;
        ResetWidgetPositionOnSave = false;
        ResetWidgetLabel.Text = UiText.T("Widget position", "위젯 위치");
        ResetWidgetPositionButton.Content = UiText.T("Reset", "초기화");
        SetName(ResetWidgetPositionButton, UiText.T("Reset widget position", "위젯 위치 초기화"));
        UpdateApplyState();
    }

    internal bool RefreshIntervalChanged { get; private set; }
    internal bool CodexPathChanged { get; private set; }

    private bool TryCommit()
    {
        // Validate the whole edit before touching the shared live settings object.
        if (!ValidateMonitoringInputs()) return false;
        RefreshIntervalChanged = EditedRefreshInterval != _settings.CodexRefreshIntervalMinutes;
        CodexPathChanged = !string.Equals(EditedCodexExePath, _settings.CodexExePath, StringComparison.OrdinalIgnoreCase);
        _settings.CodexExePath = EditedCodexExePath;
        _settings.CodexRefreshIntervalMinutes = EditedRefreshInterval;
        _settings.Theme = EditedTheme;
        _settings.UiLanguage = EditedLanguage;
        _settings.TrayIconStyle = EditedTrayIconStyle;
        _settings.UsageDisplayBasis = EditedUsageBasis;
        if (!InstalledApp.IsPortable) _settings.StartWithWindows = StartupBox.IsChecked == true;
        _settings.TaskbarStatusEnabled = false;
        _settings.FloatingWidgetEnabled = WidgetBox.IsChecked == true;
        _settings.WidgetOpacity = WidgetOpacityBox.Value;
        _settings.WidgetAlwaysOnTop = WidgetTopBox.IsChecked == true;
        _settings.WidgetClickThrough = WidgetClickThroughBox.IsChecked == true;
        _settings.WidgetMini = WidgetMiniBox.IsChecked == true;
        _settings.WidgetCompact = WidgetCompactBox.IsChecked == true;
        _settings.SnapWindowsToScreenEdges = EdgeSnapBox.IsChecked == true;
        _settings.GlobalHotkeyEnabled = HotkeyBox.IsChecked == true;
        _settings.UsageAlertsEnabled = UsageAlertsBox.IsChecked == true;
        _settings.UsageAlertNearLimitPercent = EditedAlertThreshold;
        _settings.UsageAlertRestoredEnabled = UsageAlertRestoredBox.IsChecked == true;
        _settings.UsageAlertPaceEnabled = UsageAlertPaceBox.IsChecked == true;
        _settings.CursorActivityEnabled = CursorActivityBox.IsChecked == true;
        CommitMonitoringSettings();
        if (!_settings.SnapWindowsToScreenEdges) _settings.ClearWindowEdgeAnchors();
        _outside = OutsideOptions();
        Saved?.Invoke(_settings);
        return true;
    }

    private void OnOpacityChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        UpdateOpacityText();
        if (_ready) WidgetOpacityPreviewed?.Invoke(WidgetOpacityBox.Value);
    }
    private void UpdateOpacityText()
    {
        if (WidgetOpacityValue is not null && WidgetOpacityBox is not null)
            WidgetOpacityValue.Text = $"{Math.Round(WidgetOpacityBox.Value * 100)}%";
    }
    // Cancel is the explicit way to discard; the title close button, Esc and Alt+F4 ask first.
    private void OnCancel(object sender, RoutedEventArgs e)
    {
        _discardConfirmed = true;
        Close();
    }
    private void OnCloseRequested(object sender, RoutedEventArgs e) => Close();

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        // A window nobody can see, or one closing with the app, has no one to ask.
        if (_discardConfirmed || !IsVisible || !HasPendingChanges
            || Dispatcher.HasShutdownStarted || (System.Windows.Application.Current as App)?.IsExiting == true) return;
        var choice = (ConfirmCloseForTest ?? DefaultCloseChoiceForTest)?.Invoke() ?? AskToSaveChanges();
        if (choice == SettingsCloseChoice.Save) { e.Cancel = !TryCommit(); return; }
        if (choice == SettingsCloseChoice.Discard) { _discardConfirmed = true; return; }
        e.Cancel = true;
    }

    private SettingsCloseChoice AskToSaveChanges() => System.Windows.MessageBox.Show(this,
            UiText.T("Save your changes before closing settings?", "설정을 닫기 전에 변경 사항을 저장할까요?"),
            Title, MessageBoxButton.YesNoCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) switch
        {
            MessageBoxResult.Yes => SettingsCloseChoice.Save,
            MessageBoxResult.No => SettingsCloseChoice.Discard,
            _ => SettingsCloseChoice.Stay
        };
    private void OnResetWidgetPosition(object sender, RoutedEventArgs e)
    {
        ResetWidgetPositionOnSave = true;
        ResetWidgetPositionButton.Content = UiText.T("Position will reset on apply or save", "적용·저장 시 위치가 초기화됩니다");
        UpdateApplyState();
    }
    private void OnPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { e.Handled = true; Close(); }
    }
    private void UpdateCodexPathProblem()
    {
        var problem = CodexExecutableLocator.ConfiguredPathProblem(CodexExeBox.Text, File.Exists);
        CodexPathProblem.Text = problem ?? "";
        CodexPathProblem.Visibility = problem is null ? Visibility.Collapsed : Visibility.Visible;
        AutomationProperties.SetHelpText(CodexExeBox, problem ?? "");
    }

    private void OnBrowseCodex(object sender, RoutedEventArgs e)
    {
        var current = EditedCodexExePath;
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = (string)BrowseCodexButton.ToolTip,
            Filter = "Codex (codex.exe, codex.cmd, codex.bat)|codex.exe;codex.cmd;codex.bat|"
                + UiText.T("Programs", "프로그램") + " (*.exe, *.cmd, *.bat)|*.exe;*.cmd;*.bat",
            CheckFileExists = true,
            CheckPathExists = true,
            Multiselect = false
        };
        try
        {
            if (current is not null && Path.GetDirectoryName(current) is { Length: > 0 } folder && Directory.Exists(folder))
                dialog.InitialDirectory = folder;
        }
        catch (ArgumentException) { }
        if (dialog.ShowDialog(this) == true) CodexExeBox.Text = dialog.FileName;
    }

    private void OnOpenLogs(object sender, RoutedEventArgs e) => OpenLogsRequested?.Invoke();
    internal void ShowHotkeySetting()
    {
        GeneralTab.IsSelected = true;
        UpdateLayout();
        HotkeyBox.BringIntoView();
        HotkeyBox.Focus();
    }

    private void OnAccounts(object sender, RoutedEventArgs e) => AccountsRequested?.Invoke();
}

public enum SettingsCloseChoice
{
    Save,
    Discard,
    Stay
}
