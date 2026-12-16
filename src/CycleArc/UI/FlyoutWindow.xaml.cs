using System.Runtime.InteropServices;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Reflection;
using System.Windows.Threading;
using CycleArc.Codex;
using CycleArc.Providers.Usage;
using CycleArc.Providers.Claude;
using CycleArc.Providers.Cursor;

namespace CycleArc.UI;

public partial class FlyoutWindow : Window
{
    public event Action? SyncRequested;
    public event Action? AccountsRequested;
    public event Action<string>? AccountSelected;
    public event Action<UsagePeriodPreference>? UsagePeriodChanged;
    public UsagePeriodPreference UsagePeriod { get; private set; } = UsagePeriodPreference.Auto;
    public string? SelectedProfileId { get; private set; }
    public Func<string, Task<CreditRedemptionOutcome>>? RedeemCredit { get; set; }
    public Func<string, string, Task<CreditRedemptionOutcome>>? RedeemAccountCredit { get; set; }
    private bool _redeemingCredit;
    private CodexQuotaSnapshot? _creditSnapshot;
    private CursorActivityView? _cursorActivity;
    // Injectable only for offline UI tests. Production always asks the user.
    internal Func<string, bool>? ConfirmCreditForTest { get; set; }
    internal Action<string>? OpenExternalForTest { get; set; }
    public event Action? SettingsRequested;
    public event Action<bool>? PinChanged;
    public event Action<double, double>? PositionChanged;
    public event Action<int>? ZoomChanged;
    public int ZoomPercent { get; private set; } = FlyoutZoom.DefaultPercent;
    public bool Pinned { get; private set; }
    private readonly RefreshIndicatorController _refreshIndicator = new();
    private AnimationClock? _spinnerClock;
    private bool _refreshActive;
    private WidgetStatusSeverity _headerStatusSeverity = WidgetStatusSeverity.Pending;
    private string _headerStatusText = "";
    private string _headerStatusDetail = "";
    private string _refreshProgressText = "";
    private System.Windows.Controls.ToolTip? _headerStatusTip;
    private System.Windows.Controls.ToolTip? _refreshTip;
    private bool _bindingUsagePeriod;
    private bool _bindingAccountSelector;
    private AccountChoice[] _accountChoices = [];
    private readonly DisplayedAccountIdentities _displayedIdentities = new();
    // Each row stays with its account: created when the account appears, rewritten only when
    // its displayed output changes, moved when the order changes and dropped when it leaves.
    private readonly Dictionary<string, System.Windows.Controls.Button> _accountRows = new(StringComparer.Ordinal);
    private bool _resetCreditsCompact;
    private sealed record AccountChoice(string Id, string AccountName, string ProviderName)
    {
        public string DisplayName { get; } = AccountName + " · " + ProviderName;
    }
    // Folded by default: the summary line names the count and the nearest expiry.
    private bool _creditsExpanded;
    private System.Windows.Controls.ToolTip? _creditHelpTip;
    private WindowEdgeAnchors _edgeAnchors;
    private bool _snapWindowsToScreenEdges = true;
    private bool _dragActive;
    private bool _dragMoved;
    private double _dragStartLeft;
    private double _dragStartTop;
    private bool _positionInitialized;
    private bool _applyingPosition;
    private (int X, int Y)? _savedPixels;
    private bool _pixelRestorePending;
    private bool _relayoutAfterDrag;
    private bool _sizeRelayoutQueued;
    private bool _sizeRelayouting;
    private bool _suppressSizeRelayout;
    private (int Percent, bool Notify)? _deferredZoom;
    private (double Left, double Top, WindowEdgeAnchors Anchors)? _lastPersistedPosition;

    public WindowEdgeAnchors EdgeAnchors => _edgeAnchors;

    public (int X, int Y)? PixelPosition
    {
        get
        {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            return hwnd != IntPtr.Zero && GetWindowRect(hwnd, out var rect)
                ? (rect.Left, rect.Top)
                : null;
        }
    }

    public FlyoutWindow()
    {
        InitializeComponent();
        LiveRegion.Mark(StatusIndicator);
        ApplyLocalizedTexts();
        SourceInitialized += (_, _) => FitContentToWorkArea();
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(RefreshWorkArea);
        LocationChanged += (_, _) => TrackNativeDragMovement();
        SizeChanged += (_, _) => QueueSizeRelayout();
        ToolTipService.SetIsEnabled(CreditHelpButton, false);
        IsVisibleChanged += (_, _) =>
        {
            ApplyRefreshVisuals();
            if (!IsVisible)
            {
                if (_creditHelpTip is not null) _creditHelpTip.IsOpen = false;
                if (_headerStatusTip is not null) _headerStatusTip.IsOpen = false;
                if (_refreshTip is not null) _refreshTip.IsOpen = false;
                AccountSelector.IsDropDownOpen = false;
            }
        };
        Activated += (_, _) => ApplyRefreshVisuals();
        ContentRendered += (_, _) => ApplyRefreshVisuals();
        Closed += (_, _) =>
        {
            _refreshActive = false;
            ApplyRefreshVisuals();
        };
    }


    public void Bind(CodexQuotaSnapshot snapshot, bool refreshing = false, UsagePeriodPreference preference = UsagePeriodPreference.Auto)
    {
        _cursorActivity = null;
        BindSnapshot(snapshot, refreshing, preference);
    }

    private void BindSnapshot(CodexQuotaSnapshot snapshot, bool refreshing, UsagePeriodPreference preference)
    {
        // Keep action/status metadata while defending every selected-detail projection,
        // including legacy reset credits, against accidentally retained account values.
        if (UsageCreditPresentation.Hidden(snapshot)) snapshot = snapshot with
        {
            Windows = [], UsageCredits = null, ExtraUsage = null,
            ResetCreditsAvailable = null, ResetCreditExpirations = null, RedeemableCredits = []
        };
        SelectedAccountHeader.Visibility = SelectedProviderBadge.Visibility = CodexCard.Visibility = Visibility.Visible;
        _creditSnapshot = snapshot;
        UsagePeriod = preference;
        _refreshActive = refreshing;
        SelectedProviderBadge.Provider = snapshot.Provider;
        ResetCreditsCard.Visibility = snapshot.Provider is UsageProviderId.Codex or UsageProviderId.Claude ? Visibility.Visible : Visibility.Collapsed;
        ApplyLocalizedTexts();
        var status = WidgetStatusPresentation.From(snapshot, DateTimeOffset.Now);
        var fresh = HasCurrentHeaderUsage(snapshot);
        _headerStatusSeverity = status.IsWarning ? WidgetStatusSeverity.Warning
            : fresh ? WidgetStatusSeverity.Normal : WidgetStatusSeverity.Pending;
        _headerStatusText = fresh && snapshot.Provider == UsageProviderId.Codex
            ? UiText.T("Up to date", "정상 작동 중")
            : status.IsWarning && snapshot.Status == CodexQuotaStatus.Refreshing ? status.Summary
            : snapshot.Status == CodexQuotaStatus.Available && !fresh && snapshot.Provider != UsageProviderId.Claude
                ? UiText.T("Unknown", "미확인") : CycleArcPresentation.StatusLabel(snapshot);
        _headerStatusDetail = status.DetailText;
        BindCodex(snapshot);
        BindCreditCard(snapshot);
        BindUsageCard(snapshot);
        SetRefreshPresentation(new FlyoutRefreshPresentation(!refreshing, refreshing,
            refreshing ? UiText.CodexRefreshing : ""));
    }

    public void BindAccounts(IReadOnlyList<CodexAccountView> accounts, string selectedId, bool refreshing, UsagePeriodPreference preference = UsagePeriodPreference.Auto)
    {
        var overview = UsageAccountOverview.Create(accounts, selectedId, preference);
        accounts = overview.Accounts;
        selectedId = overview.SelectedId;
        SelectedProfileId = selectedId.Length == 0 ? null : selectedId;
        var selected = overview.Selected;
        _cursorActivity = selected?.CursorActivity;
        BindSnapshot(selected?.Snapshot ?? CodexQuotaSnapshot.Empty(CodexQuotaStatus.SignedOut), refreshing, overview.Preference);
        BindHistoryAccount(selected);
        _displayedIdentities.Record(accounts);
        AccountSection.Visibility = Visibility.Visible;
        // With no account yet, the one useful action says what it does.
        ManageAccountsButton.Content = accounts.Count == 0 ? UiText.T("Add an account", "계정 추가") : UiText.T("Manage accounts", "계정 관리");
        ManageAccountsButton.Style = (Style)FindResource(accounts.Count == 0 ? "PrimaryButton" : "CreditUseButton");
        AccountsHeading.Text = UiText.T($"Accounts · {accounts.Count}", $"계정 · {accounts.Count}");
        BindAccountRows(accounts.Count > 1 ? accounts : [], selectedId);
        var recommendation = AccountRecommendation.For(overview);
        _recommendedProfileId = recommendation?.Account.Profile.Id;
        RecommendationButton.Content = recommendation?.Text ?? "";
        RecommendationButton.ToolTip = recommendation is null ? null
            : UiText.T("Show this account in the popup, tray and widget. Other services are not compared.",
                "이 계정을 팝업·트레이·위젯에 표시합니다. 다른 서비스와는 비교하지 않습니다.");
        RecommendationButton.Visibility = recommendation is null ? Visibility.Collapsed : Visibility.Visible;
        AccountSelectionHint.Text = accounts.Count > 1
            ? UiText.T("Select an account for details, tray and widget.", "계정을 선택하면 상세 카드·트레이·위젯에 표시됩니다.")
            : UiText.T("Add a Codex, Claude or Cursor account to see its limits here. Windows may keep the CycleArc icon under Show hidden icons (^) in the taskbar; drag it onto the taskbar to keep it in view.",
                "Codex·Claude·Cursor 계정을 추가하면 한도가 여기에 표시됩니다. Windows가 CycleArc 아이콘을 작업 표시줄의 숨겨진 아이콘 표시(^) 안에 둘 수 있습니다. 아이콘을 작업 표시줄로 끌어 놓으면 항상 보입니다.");
        AccountSelectionHint.Visibility = accounts.Count == 1 ? Visibility.Collapsed : Visibility.Visible;
        SelectedAccountText.Text = selected?.DisplayName ?? UiText.T("Add your first account", "첫 계정을 추가하세요");
        SelectedAvatarHost.Content = selected is null ? null : AccountSummary.AvatarFor(selected, 30, SelectedAvatarHost.Content);
        SelectedAccountText.Visibility = Visibility.Visible;
        SelectedAccountText.ToolTip = selected?.Email ?? selected?.DisplayName;
        BindAccountChoices(accounts, selectedId);
        AccountSelector.Visibility = accounts.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        SelectedAccountText.Visibility = accounts.Count > 1 ? Visibility.Collapsed : Visibility.Visible;
        var selectionHelp = UiText.T("Select the account shown in CycleArc details, tray and widget.",
            "CycleArc 상세·트레이·위젯에 표시할 계정을 선택합니다.");
        AccountSelector.ToolTip = selectionHelp;
        System.Windows.Automation.AutomationProperties.SetName(AccountSelector,
            UiText.T("Display account", "표시 계정"));
        System.Windows.Automation.AutomationProperties.SetHelpText(AccountSelector, selectionHelp);
        var statuses = accounts.Select(a => WidgetStatusPresentation.From(a.Snapshot, DateTimeOffset.Now, a.IsSigningIn)).ToArray();
        var failed = statuses.Count(status => status.IsWarning);
        var waiting = accounts.Count(a => a.IsAwaitingUsage);
        // Only a Claude statusLine or Desktop history sample is "received"; a live server check
        // is as current as a Codex or Cursor check.
        var received = accounts.Any(a => a.Profile.Provider == UsageProviderId.Claude
            && !WidgetAccountModel.HasHealthyServerSample(a.Snapshot));
        var fresh = accounts.Count > 0 && accounts.All(a => !a.IsSigningIn
            && HasCurrentHeaderUsage(a.Snapshot));
        _headerStatusSeverity = failed > 0 ? WidgetStatusSeverity.Warning
            : fresh ? WidgetStatusSeverity.Normal : WidgetStatusSeverity.Pending;
        if (accounts.Count > 1)
            _headerStatusText = failed > 0 ? UiText.T($"{failed} need attention", $"{failed}개 확인 필요")
                : waiting > 0 ? UiText.T($"{waiting} awaiting usage", $"{waiting}개 수신 대기")
                : received ? UiText.T("Received", "수신값 포함")
                : fresh ? UiText.T("All updated", "전체 최신") : UiText.T("Unknown", "미확인");
        else if (accounts.Count == 1 && accounts[0].IsSigningIn)
            _headerStatusText = statuses[0].Summary;
        _headerStatusDetail = string.Join(Environment.NewLine, statuses.Select(status => status.DetailText).Distinct());
        if (selected is null)
        {
            SelectedAccountHeader.Visibility = SelectedProviderBadge.Visibility = CodexCard.Visibility = ResetCreditsCard.Visibility = UsageCreditsCard.Visibility = Visibility.Collapsed;
            _headerStatusText = UiText.T("No usage yet", "사용량 대기");
        }
        ApplyHeaderStatus();
    }

    private void BindAccountRows(IReadOnlyList<CodexAccountView> accounts, string selectedId)
    {
        foreach (var id in _accountRows.Keys.ToArray())
        {
            if (accounts.Any(account => account.Profile.Id == id)) continue;
            AccountOverview.Items.Remove(_accountRows[id]);
            _accountRows.Remove(id);
        }
        for (var index = 0; index < accounts.Count; index++)
        {
            var account = accounts[index];
            var id = account.Profile.Id;
            if (_accountRows.TryGetValue(id, out var row))
                AccountSummary.Update(row, account, id == selectedId, compactNotice: true);
            else
                _accountRows[id] = row = AccountSummary.Create(account, id == selectedId,
                    () => { if (!_redeemingCredit) AccountSelected?.Invoke(id); }, compactNotice: true);
            if (index < AccountOverview.Items.Count && ReferenceEquals(AccountOverview.Items[index], row)) continue;
            if (AccountOverview.Items.IndexOf(row) >= 0) AccountOverview.Items.Remove(row);
            AccountOverview.Items.Insert(index, row);
        }
    }

    /// <summary>
    /// True when this window still displays an account that was removed, signed in as another
    /// email or became identity-protected since its last bind, even while it is hidden.
    /// </summary>
    public bool RetainsWithdrawnAccount(IReadOnlyList<CodexAccountView> accounts) =>
        _displayedIdentities.Withdrawn(accounts);

    private void OnAccountsClick(object sender, RoutedEventArgs e) => AccountsRequested?.Invoke();

    private string? _recommendedProfileId;

    private void OnRecommendationClick(object sender, RoutedEventArgs e)
    {
        if (_recommendedProfileId is { } id && !_redeemingCredit) AccountSelected?.Invoke(id);
    }

    private void BindAccountChoices(IReadOnlyList<CodexAccountView> accounts, string selectedId)
    {
        var changed = _accountChoices.Length != accounts.Count || AccountSelector.ItemsSource is null;
        for (var index = 0; !changed && index < accounts.Count; index++)
        {
            var account = accounts[index];
            var choice = _accountChoices[index];
            changed = choice.Id != account.Profile.Id || choice.AccountName != account.DisplayName
                || choice.ProviderName != account.Profile.Provider.Name();
        }
        _bindingAccountSelector = true;
        try
        {
            // Quota and refresh changes do not change the options. Reusing their source
            // avoids replacing the ComboBox's items and selection on every quota event.
            if (changed)
            {
                _accountChoices = new AccountChoice[accounts.Count];
                for (var index = 0; index < accounts.Count; index++)
                {
                    var account = accounts[index];
                    _accountChoices[index] = new(account.Profile.Id, account.DisplayName, account.Profile.Provider.Name());
                }
                AccountSelector.ItemsSource = _accountChoices;
            }
            if (!Equals(AccountSelector.SelectedValue, selectedId)) AccountSelector.SelectedValue = selectedId;
        }
        finally { _bindingAccountSelector = false; }
    }

    private void OnAccountSelectorChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_bindingAccountSelector || AccountSelector.SelectedItem is not AccountChoice choice
            || choice.Id == SelectedProfileId) return;
        if (_redeemingCredit)
        {
            _bindingAccountSelector = true;
            try { AccountSelector.SelectedValue = SelectedProfileId; }
            finally { _bindingAccountSelector = false; }
            return;
        }
        AccountSelected?.Invoke(choice.Id);
    }
    private void OnClaudeUsagePage(object sender, RoutedEventArgs e) => ClaudeUsagePage.Open(this, OpenExternalForTest);

    public void SetRefreshPresentation(FlyoutRefreshPresentation presentation)
    {
        RefreshAllButton.IsEnabled = presentation.Enabled;
        RefreshAllIcon.Stroke = presentation.Active
            ? (Brush)FindResource("AccentBrush")
            : (Brush)FindResource("TextBrush");
        _refreshProgressText = presentation.ProgressText;
        SetRefreshing(presentation.Active);
    }

    public RefreshIndicatorController RefreshIndicator => _refreshIndicator;

    private void SetRefreshing(bool refreshing)
    {
        _refreshActive = refreshing;
        ApplyRefreshVisuals();
    }

    private void ApplyRefreshVisuals()
    {
        ApplyHeaderStatus();
        var state = FlyoutRefreshVisualState.Create(_refreshActive, IsVisible);
        RefreshAllIcon.Visibility = state.IdleIconVisible ? Visibility.Visible : Visibility.Collapsed;
        RefreshSpinner.Visibility = state.SpinnerVisible ? Visibility.Visible : Visibility.Collapsed;
        if (state.RunAnimation)
        {
            if (_refreshIndicator.Apply(true) == RefreshIndicatorTransition.Started)
            {
                StartRefreshAnimations();
            }
        }
        else if (_refreshIndicator.Reset() == RefreshIndicatorTransition.Stopped)
        {
            StopRefreshAnimations();
        }
    }

    private void ApplyHeaderStatus()
    {
        // The status slot never changes width. Only the refresh button owns a spinner;
        // a known warning remains visible while a new check is in flight.
        var warning = _headerStatusSeverity == WidgetStatusSeverity.Warning;
        StatusDot.Visibility = !_refreshActive && _headerStatusSeverity == WidgetStatusSeverity.Normal
            ? Visibility.Visible : Visibility.Collapsed;
        StatusWarningIcon.Visibility = warning ? Visibility.Visible : Visibility.Collapsed;
        StatusPendingIcon.Visibility = !warning && StatusDot.Visibility != Visibility.Visible
            ? Visibility.Visible : Visibility.Collapsed;
        var progress = string.IsNullOrWhiteSpace(_refreshProgressText) ? UiText.RefreshAllProgress : _refreshProgressText;
        var name = !_refreshActive ? _headerStatusText
            : warning ? progress + " · " + _headerStatusText : progress;
        var previous = _refreshActive ? UiText.T("Previous status: ", "이전 상태: ") + _headerStatusText : _headerStatusText;
        var help = string.Join(Environment.NewLine, new[] { _refreshActive ? progress : null, previous, _headerStatusDetail }
            .Where(line => !string.IsNullOrWhiteSpace(line)).Distinct());
        _headerStatusTip ??= MakeTooltip(help);
        _headerStatusTip.Content = help;
        StatusIndicator.ToolTip = _headerStatusTip;
        var announced = System.Windows.Automation.AutomationProperties.GetName(StatusIndicator);
        System.Windows.Automation.AutomationProperties.SetName(StatusIndicator, name);
        LiveRegion.Announce(StatusIndicator, announced);
        System.Windows.Automation.AutomationProperties.SetHelpText(StatusIndicator, help);
        var refreshHelp = _refreshActive ? progress : UiText.RefreshAll;
        _refreshTip ??= MakeTooltip(refreshHelp);
        _refreshTip.Content = refreshHelp;
        RefreshAllButton.ToolTip = _refreshTip;
        System.Windows.Automation.AutomationProperties.SetHelpText(RefreshAllButton, refreshHelp);
    }

    private static bool HasCurrentHeaderUsage(CodexQuotaSnapshot snapshot) => snapshot.HasUsablePercentages
        && (WidgetAccountModel.HasHealthyServerSample(snapshot)
            // The optional Grok request cannot invalidate a successful Cursor monthly check.
            // Match the existing global StatusLabel contract; its warning stays in the detail.
            || snapshot.Provider == UsageProviderId.Cursor && snapshot.Status == CodexQuotaStatus.Available
                && snapshot.LastSuccessfulRefresh is not null && snapshot.TechnicalDetail == "cursor-sand-unavailable"
                && !WidgetStatusPresentation.HidesQuota(snapshot));

    private void StartRefreshAnimations()
    {
        var spinner = LiveSpinnerRotate();
        var spin = new DoubleAnimation
        {
            From = 0,
            To = 360,
            Duration = TimeSpan.FromSeconds(RefreshIndicatorController.DurationSeconds),
            RepeatBehavior = RepeatBehavior.Forever
        };
        StopClock(ref _spinnerClock);
        _spinnerClock = spin.CreateClock();
        spinner.ApplyAnimationClock(RotateTransform.AngleProperty, _spinnerClock, HandoffBehavior.SnapshotAndReplace);
    }

    private void StopRefreshAnimations()
    {
        var spinner = LiveSpinnerRotate();
        StopClock(ref _spinnerClock);
        spinner.ApplyAnimationClock(RotateTransform.AngleProperty, null);
        spinner.Angle = 0;
    }

    // Detaching a repeating clock from its property alone leaves it ticking every frame until
    // a garbage collection; stopping and removing it ends that work as soon as motion ends.
    internal static void StopClock(ref AnimationClock? clock)
    {
        if (clock?.Controller is { } controller)
        {
            controller.Stop();
            controller.Remove();
        }
        clock = null;
    }

    private RotateTransform LiveSpinnerRotate()
    {
        if (RefreshSpinner.RenderTransform is RotateTransform current && !current.IsFrozen)
        {
            return current;
        }

        var live = RefreshSpinnerRotate.IsFrozen
            ? (RotateTransform)RefreshSpinnerRotate.Clone()
            : RefreshSpinnerRotate;
        RefreshSpinner.RenderTransform = live;
        RefreshSpinner.RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);
        return live;
    }

    public void ApplyLocalizedTexts()
    {
        Title = UiText.ProductName;
        VersionText.Text = UiText.VersionPrefix + AppVersionDisplay.Short(Assembly.GetExecutingAssembly());
        ResetCreditsTitle.Text = UiText.ResetCredits;
        ApplyCreditExpansion();
        var helpText = UiText.T("Reset credits can renew your Codex usage limits. Select Use reset beside a credit to redeem it after confirmation.", "리셋권으로 Codex 사용 한도를 갱신할 수 있습니다. 리셋권 옆의 리셋권 사용을 누르고 확인하면 해당 리셋권을 사용합니다.");
        _creditHelpTip ??= MakeTooltip(helpText);
        _creditHelpTip.Content = helpText;
        CreditHelpButton.ToolTip = _creditHelpTip;
        System.Windows.Automation.AutomationProperties.SetName(CreditHelpButton, UiText.T("Reset credit count and help", "리셋권 보유 수와 안내"));
        SettingsButton.ToolTip = UiText.Settings;
        System.Windows.Automation.AutomationProperties.SetName(SettingsButton, UiText.Settings);
        RefreshAllButton.ToolTip = UiText.RefreshAll;
        System.Windows.Automation.AutomationProperties.SetName(RefreshAllButton, UiText.RefreshAll);
        ApplyPinGlyph();
        CloseButton.ToolTip = UiText.Close;
        System.Windows.Automation.AutomationProperties.SetName(CloseButton, UiText.Close);
        System.Windows.Automation.AutomationProperties.SetHelpText(CloseButton,
            UiText.T("Hide the detail popup. CycleArc keeps running.", "상세 팝업을 숨깁니다. CycleArc는 계속 실행됩니다."));
        UpdateZoomPresentation();
    }
}
