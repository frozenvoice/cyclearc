using System.ComponentModel;
using System.Windows.Controls;
using System.Windows.Input;
using CycleArc.Codex;
using CycleArc.Providers.Claude;
using CycleArc.Providers.Cursor;
using CycleArc.Providers.Usage;
using CancellationToken = System.Threading.CancellationToken;
using CancellationTokenSource = System.Threading.CancellationTokenSource;
using Button = System.Windows.Controls.Button;
using TextBox = System.Windows.Controls.TextBox;
using ToggleButton = System.Windows.Controls.Primitives.ToggleButton;

namespace CycleArc.UI;

public partial class AccountsWindow : Window
{
    public Func<string?, string, CancellationToken, Task<CodexLoginResult>>? SignIn { get; set; }
    public Func<string?, CancellationToken, Task<CodexDiscoveryResult>>? Discover { get; set; }
    public Action<string>? SelectAccount { get; set; }
    public Action<string, string>? RenameAccount { get; set; }
    public Func<string, int, bool>? MoveAccount { get; set; }
    public Func<string, bool>? RemoveAccount { get; set; }
    public Action<string>? AddClaudeAccount { get; set; }
    public Action<string>? ConfigureClaude { get; set; }
    public Func<string?, string, CancellationToken, Task<CursorConnectionResult>>? ConnectCursor { get; set; }
    internal Func<bool> OpenCursorDesktop { get; init; } = CursorDesktopLauncher.TryOpen;
    internal TimeSpan CursorReconnectRetryDelay { get; init; } = TimeSpan.FromSeconds(4);
    public Func<string, CancellationToken, Task>? DisconnectCursor { get; set; }
    public Action<string>? LogFailure { get; set; }
    // Offline UI tests answer the removal confirmation; production always asks the person.
    internal Func<string, bool>? ConfirmRemoveForTest { get; set; }
    private CancellationTokenSource? _operation;
    private Task _active = Task.CompletedTask;
    private bool _closing;
    private bool _closed;
    private IReadOnlyList<CodexAccountView> _accounts = [];
    private string _selected = "";
    private bool _bound;
    private bool _rowsBusy;
    private UsageDisplayBasis _rowsBasis;
    private bool _addingClaude;
    private readonly Dictionary<string, string> _labels = new(StringComparer.Ordinal);
    public Task ActiveOperation => _active;

    public AccountsWindow()
    {
        InitializeComponent();
        var stopAnnouncing = LiveRegion.Follow(OperationStatus);
        Closed += (_, _) => stopAnnouncing();
        Title = UiText.ProductName + " · " + UiText.T("Accounts", "계정");
        Heading.Text = UiText.T("Accounts", "계정");
        AddToggleButton.Content = UiText.T("Add an account", "계정 추가");
        var nickname = UiText.T("Nickname (optional)", "별명 (선택 사항)");
        NewLabelExample.Text = ClaudeLabelExample.Text = CursorLabelExample.Text = nickname;
        NewLoginHeading.Text = "Codex";
        NewLoginHint.Text = UiText.T("Sign in with the intended ChatGPT account in your browser. The Codex login already on this PC stays as it is.",
            "브라우저에서 사용할 ChatGPT 계정으로 로그인합니다. 이 PC의 기존 Codex 로그인은 그대로 유지됩니다.");
        AddAccountButton.Content = UiText.T("New account sign-in", "새 계정 로그인");
        ExistingHint.Text = UiText.T("Already signed in with the Codex CLI on this PC? Connect that login. ChatGPT website logins cannot be found.",
            "이 PC의 Codex CLI에 이미 로그인했다면 그 계정을 연결하세요. ChatGPT 웹에만 로그인한 계정은 찾을 수 없습니다.");
        DiscoverButton.Content = UiText.T("Find accounts on this PC", "이 PC의 계정 찾기");
        AdvancedConnection.Header = UiText.T("Connect a specific Codex folder (advanced)", "Codex 폴더 직접 연결 (고급)");
        ChooseHomeHint.Text = UiText.T("Use this only if you already keep a Codex login in a custom CODEX_HOME. Choose that home folder, not codex.exe or a project folder. Usually one of the two options above is enough.",
            "CODEX_HOME을 따로 지정해 사용하던 경우에만 필요합니다. 로그인 정보가 있는 Codex 홈 폴더를 고르세요. codex.exe나 작업 프로젝트 폴더가 아닙니다. 보통은 위의 두 방법으로 연결하면 됩니다.");
        ChooseHomeButton.Content = UiText.T("Choose Codex home folder…", "Codex 홈 폴더 선택…");
        ChooseHomeButton.ToolTip = ChooseHomeHint.Text;
        ClaudeHeading.Text = "Claude";
        ClaudeHint.Text = UiText.T("Checks the quota Web, Desktop and Code share, using the account signed in to Claude Desktop. If a check fails, the previous value stays; sign in to the intended Desktop account and retry.",
            "Claude Desktop에 로그인한 계정으로 Web·Desktop·Code가 공유하는 한도를 확인합니다. 조회에 실패하면 이전 값이 남으니, Desktop에서 사용할 계정으로 로그인한 뒤 다시 시도하세요.");
        AddClaudeButton.Content = UiText.T("Connect Claude", "Claude 연결");
        System.Windows.Automation.AutomationProperties.SetName(ClaudeAccountLabel, nickname + " · Claude");
        CursorHeading.Text = "Cursor";
        CursorHint.Text = CursorUsagePresentation.ConnectionHint;
        AddCursorButton.Content = UiText.T("Connect Cursor", "Cursor 연결");
        AddCursorButton.ToolTip = CursorHint.Text;
        System.Windows.Automation.AutomationProperties.SetName(CursorAccountLabel, nickname + " · Cursor");
        AccountHelp.Header = UiText.T("Nicknames and account actions", "별명과 버튼 사용 안내");
        ProfileHelp.Text = UiText.T("Set a nickname for CycleArc; leaving it empty shows the reported email or a provider/profile label. Claude account identity is checked against the connected Desktop login. It does not change your provider profile.",
            "별명을 저장하면 CycleArc에서 그 이름을 표시합니다. 비워 두면 제공된 이메일이나 provider·프로필 이름을 표시합니다. Claude 계정은 연결된 Desktop 로그인과 대조해 확인합니다. 별명은 서비스의 프로필을 변경하지 않습니다.");
        ActionsHelp.Text = UiText.T("Select an account: use this account for the detail card, tray and widget. Codex and Claude accounts continue to refresh on schedule.\n↑ / ↓: move the account in this list and the usage popup. The order is saved immediately; the selected account stays the same.\nSign in again: renew or change the login in a profile added here. For Claude, sign in to the intended Desktop account, then retry the CycleArc refresh. Reconnect: give a linked Codex profile its own login while keeping its nickname and position. Select the intended account in the browser.\nRemove from list: stop showing and checking this profile. Its Codex login and saved data are kept; it is not automatically added back.",
            "계정 선택: 상세 카드·트레이·위젯에 표시할 계정을 정합니다. Codex와 Claude 계정은 일정에 따라 계속 새로고침합니다.\n↑ / ↓: 이 목록과 사용량 팝업의 계정 순서를 바꿉니다. 즉시 저장되며 선택한 계정은 유지됩니다.\n다시 로그인: 여기서 추가한 계정의 로그인을 갱신하거나 변경합니다. Claude는 Desktop에서 사용할 계정으로 로그인한 뒤 CycleArc 새로고침을 다시 시도하세요. 다시 연결: 기존 Codex에서 연결한 프로필에 독립된 로그인을 연결합니다. 별명과 순서는 유지되며 브라우저에서 사용할 계정을 선택하세요.\n목록에서 제거: 이 프로필의 표시와 조회를 중단합니다. Codex 로그인과 저장된 데이터는 남으며, 자동으로 다시 추가되지 않습니다.");
        SelectionHint.Text = UiText.T("Select an account to show it in the tray and widget. Open … to rename, reorder, reconnect or remove it.",
            "계정을 누르면 트레이와 위젯에 표시됩니다. 별명·순서·연결·제거는 … 버튼으로 엽니다.");
        EmptyAccountsHint.Text = UiText.T("No accounts are connected yet. Connect the service you use above.",
            "아직 연결된 계정이 없습니다. 위에서 사용하는 서비스를 연결하세요.");
        CancelOperationButton.Content = UiText.T("Cancel", "취소");
        CloseWindowButton.ToolTip = UiText.Close;
        System.Windows.Automation.AutomationProperties.SetName(CloseWindowButton, UiText.Close);
        OperationStatus.Text = "";
        PrivacyHint.Text = UiText.T("Each provider manages authentication. Removing a profile only removes it from this list. Claude refresh reads quota for the connected Desktop account and Cursor refresh reads the existing Windows Cursor login without exposing credentials.",
            "인증은 각 서비스가 관리합니다. 프로필 제거는 목록에서만 제거합니다. Claude 새로고침은 연결된 Desktop 계정의 한도만 읽으며 Cursor 새로고침은 Windows의 기존 Cursor 로그인만 읽고 인증정보를 노출하지 않습니다.");
        System.Windows.Automation.AutomationProperties.SetName(NewAccountLabel, nickname + " · Codex");
        SourceInitialized += (_, _) =>
        {
            var work = DesktopWorkAreas.ForPlacement(this);
            MaxHeight = Math.Max(MinHeight, work.Height - 24);
            MaxWidth = Math.Max(MinWidth, work.Width - 24);
            Width = Math.Min(Width, MaxWidth);
            // The window is as tall as its content, so unfolding a part may push its end off screen.
            SizeChanged += (_, _) => KeepOnScreen();
        };
        Closing += OnClosing;
        Closed += (_, _) => _closed = true;
    }

    private void KeepOnScreen()
    {
        var work = DesktopWorkAreas.ForPlacement(this);
        if (Top + ActualHeight > work.Bottom) Top = Math.Max(work.Top, work.Bottom - ActualHeight);
    }

    private void OnAddOpened(object sender, RoutedEventArgs e) => AccountsScroll?.ScrollToTop();

    public void Bind(IReadOnlyList<CodexAccountView> accounts, string selected)
    {
        if (_closed) return;
        var busy = _operation is not null;
        // Countdown/age ticks must not replace an editor and discard its focus or selection.
        if (_bound && _rowsBusy == busy && _rowsBasis == UsageDisplay.Basis && _selected == selected && _accounts.SequenceEqual(accounts)) return;
        if (!_bound) ConnectionOptions.IsExpanded = accounts.Count == 0
            || accounts.All(account => account.Snapshot.LastSuccessfulRefresh is null && account.Snapshot.Status != CodexQuotaStatus.Available
                && !CodexIdentityPresentation.NeedsReconnection(account.Snapshot));
        _bound = true;
        _rowsBusy = busy;
        _rowsBasis = UsageDisplay.Basis;
        _accounts = accounts;
        _selected = selected;
        EmptyAccountsHint.Visibility = accounts.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        var present = accounts.Select(account => account.Profile.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var (id, row) in _rows.Where(pair => !present.Contains(pair.Key)).ToArray())
        {
            AccountRows.Items.Remove(row.Content);
            _rows.Remove(id);
            _labels.Remove(id);
            if (_open == id) _open = null;
        }
        for (var index = 0; index < accounts.Count; index++)
        {
            var account = accounts[index];
            var id = account.Profile.Id;
            if (_rows.TryGetValue(id, out var row) && !row.Matches(account.Profile))
            {
                AccountRows.Items.Remove(row.Content);
                _rows.Remove(id);
                row = null;
            }
            if (row is null)
            {
                row = CreateRow(account, selected);
                _rows.Add(id, row);
                // Someone whose next step is connecting should not have to look for it.
                if (_open is null && NeedsConnection(account)) _open = id;
            }
            UpdateRow(row, account, selected, index, accounts.Count, busy);
            // Only a changed order moves a row; any other update keeps the nickname editor's
            // text, focus, caret and IME composition in place.
            if (index >= AccountRows.Items.Count || !ReferenceEquals(AccountRows.Items[index], row.Content))
            {
                if (AccountRows.Items.Contains(row.Content)) AccountRows.Items.Remove(row.Content);
                AccountRows.Items.Insert(index, row.Content);
            }
        }
    }

    // The one account whose editing part is unfolded. Kept apart from the selection, so a
    // profile that cannot be shown yet can still be connected or removed.
    private string? _open;

    private void Open(string? id)
    {
        _open = id;
        foreach (var (key, row) in _rows) ShowEditor(row, key == id);
    }

    private static void ShowEditor(AccountRow row, bool open)
    {
        row.Editor.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        row.More.IsChecked = open;
    }

    internal static bool NeedsConnection(CodexAccountView account) => !UsageAccountOverview.CanDisplay(account)
        || WidgetStatusPresentation.HidesQuota(account.Snapshot)
        || account.Snapshot.TechnicalDetail is "claude-auth-required" or "claude-live-auth-required"
            or "cursor-auth-required" or "cursor-signed-out" or "cursor-live-auth-required";

    // Reveal the requested profile without selecting it, signing in or discarding a nickname edit.
    internal void ShowConnectionOptions(string id)
    {
        if (_closed || !_rows.TryGetValue(id, out var row)) return;
        ConnectionOptions.IsExpanded = false;
        Open(id);
        UpdateLayout();
        var action = row.ClaudeConnection ?? row.CursorReconnect ?? row.CodexLogin!;
        action.BringIntoView();
        if (action.IsEnabled) action.Focus();
    }

    private readonly Dictionary<string, AccountRow> _rows = new(StringComparer.Ordinal);

    private sealed class AccountRow(CodexAccountProfile profile, CodexAccountView account)
    {
        public CodexAccountView Account { get; set; } = account;
        public StackPanel Content { get; } = new();
        public Button Summary { get; set; } = null!;
        public Border Head { get; set; } = null!;
        public ToggleButton More { get; set; } = null!;
        /// Everything the More button unfolds.
        public StackPanel Editor { get; set; } = null!;
        public TextBlock Identity { get; set; } = null!;
        public Button Up { get; set; } = null!;
        public Button Down { get; set; } = null!;
        public Button Remove { get; set; } = null!;
        public Button? ClaudeConnection { get; set; }
        public Button? CursorReconnect { get; set; }
        public Button? CursorDisconnect { get; set; }
        public Button? CodexLogin { get; set; }
        public Button Rename { get; set; } = null!;
        public TextBox Label { get; set; } = null!;
        public bool SyncingLabel { get; set; }

        public bool Matches(CodexAccountProfile current) =>
            current.Provider == profile.Provider && current.IsManaged == profile.IsManaged;
    }

    private AccountRow CreateRow(CodexAccountView account, string selected)
    {
        var id = account.Profile.Id;
        var row = new AccountRow(account.Profile, account);
        row.Summary = AccountListRow.Create(account, selected == id, () => SelectAccount?.Invoke(id));
        row.More = new ToggleButton { Style = (Style)FindResource("AccountMoreButton"), Tag = "AccountMore" };
        row.More.Click += (_, _) => Open(row.More.IsChecked == true ? id : null);
        var head = new DockPanel();
        DockPanel.SetDock(row.More, Dock.Right);
        head.Children.Add(row.More);
        head.Children.Add(row.Summary);
        row.Head = new Border { CornerRadius = new CornerRadius(12), Child = head, Margin = new Thickness(0, 0, 0, 2) };
        row.Content.Children.Add(row.Head);

        // Indented to the name, past the ring.
        row.Editor = new StackPanel { Margin = new Thickness(58, 6, 12, 16) };
        row.Identity = new TextBlock { FontSize = 12, Margin = new Thickness(0, 0, 0, 8), TextTrimming = TextTrimming.CharacterEllipsis };
        row.Identity.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        row.Editor.Children.Add(row.Identity);
        var name = new DockPanel();
        row.Editor.Children.Add(name);
        var actions = new DockPanel { Margin = new Thickness(0, 8, 0, 0), LastChildFill = false };
        row.Editor.Children.Add(actions);
        row.Content.Children.Add(row.Editor);
        row.Up = MoveButton(id, -1);
        row.Down = MoveButton(id, 1);
        row.Up.Margin = new Thickness(0);
        actions.Children.Add(row.Up);
        actions.Children.Add(row.Down);
        row.Remove = ActionButton("", () =>
        {
            // Removal drops the nickname and position and the profile is not added back by
            // itself, so it is confirmed first.
            var name = _accounts.FirstOrDefault(account => account.Profile.Id == id)?.DisplayName ?? "";
            if (!(ConfirmRemoveForTest?.Invoke(id) ?? ConfirmRemove(name))) return;
            if (RemoveAccount?.Invoke(id) == false)
                OperationStatus.Text = UiText.T("Wait for this account's operation to finish.", "이 계정의 작업이 끝난 뒤 다시 시도하세요.");
        });
        row.Remove.Tag = "RemoveAccount";
        row.Remove.SetResourceReference(ForegroundProperty, "DangerBrush");
        DockPanel.SetDock(row.Remove, Dock.Right); actions.Children.Add(row.Remove);
        // Actions read the row's current account when clicked, never the account it was built from.
        if (account.Profile.Provider == UsageProviderId.Claude)
        {
            row.ClaudeConnection = ActionButton("", () => ConfigureClaude?.Invoke(id));
            row.ClaudeConnection.Tag = "ConfigureClaude";
            actions.Children.Add(row.ClaudeConnection);
        }
        else if (CursorUsagePresentation.IsCursor(account.Profile.Provider))
        {
            row.CursorReconnect = ActionButton("", () => StartCursorConnection(id, row.Account.Profile.Label));
            row.CursorReconnect.Tag = "ReconnectCursor";
            actions.Children.Add(row.CursorReconnect);
            row.CursorDisconnect = ActionButton("", () => StartCursorDisconnect(id));
            row.CursorDisconnect.Tag = "DisconnectCursor";
            actions.Children.Add(row.CursorDisconnect);
        }
        else
        {
            row.CodexLogin = ActionButton("", () => StartLogin(id, row.Account.Profile.Label));
            row.CodexLogin.Tag = "ReconnectCodex";
            actions.Children.Add(row.CodexLogin);
        }
        row.Rename = ActionButton("", () =>
        {
            RenameAccount?.Invoke(id, _labels.GetValueOrDefault(id, row.Account.Profile.Label));
            OperationStatus.Text = UiText.T("Nickname saved in CycleArc.", "CycleArc 별명을 저장했습니다.");
        });
        row.Rename.Tag = "SaveNickname";
        DockPanel.SetDock(row.Rename, Dock.Right); name.Children.Add(row.Rename);
        row.Label = new TextBox { Text = _labels.GetValueOrDefault(id, account.Profile.Label), MaxLength = 80,
            Tag = "AccountNickname",
            MinWidth = 60, MinHeight = 32, Padding = new Thickness(10, 5, 10, 5), VerticalContentAlignment = VerticalAlignment.Center };
        row.Label.TextChanged += (_, _) =>
        {
            if (!row.SyncingLabel) _labels[id] = row.Label.Text;
        };
        name.Children.Add(row.Label);
        return row;
    }

    private void UpdateRow(AccountRow row, CodexAccountView account, string selected, int index, int count, bool busy)
    {
        var id = account.Profile.Id;
        row.Account = account;
        AccountListRow.Update(row.Summary, account, selected == id);
        row.Summary.IsEnabled = !busy && UsageAccountOverview.CanDisplay(account);
        row.Head.SetResourceReference(Border.BackgroundProperty, selected == id ? "WidgetModuleSelectedBrush" : "BgBrush");
        row.More.ToolTip = UiText.T($"Manage {account.DisplayName}", $"{account.DisplayName} 관리");
        System.Windows.Automation.AutomationProperties.SetName(row.More, (string)row.More.ToolTip);
        ShowEditor(row, _open == id);

        var source = account.Profile.Provider == UsageProviderId.Claude ? ClaudeSource(account)
            : CursorUsagePresentation.IsCursor(account.Profile.Provider) ? CursorUsagePresentation.Title
            : account.Profile.IsManaged ? UiText.T("Signed in through CycleArc", "CycleArc에서 로그인")
            : UiText.T("Linked from Codex on this PC", "이 PC의 기존 Codex에서 연결");
        row.Identity.Text = (account.Email is not null && account.Email != account.DisplayName ? account.Email + " · " : "") + source;
        row.Identity.ToolTip = account.Profile.Provider == UsageProviderId.Claude ? ClaudeHint.Text
            : CursorUsagePresentation.IsCursor(account.Profile.Provider) ? CursorHint.Text : account.Profile.HomePath;
        UpdateMoveButton(row.Up, account.DisplayName, -1, index > 0);
        UpdateMoveButton(row.Down, account.DisplayName, 1, index < count - 1);
        row.Editor.IsEnabled = !busy;
        row.Remove.Content = UiText.T("Remove", "제거");
        row.Remove.ToolTip = UiText.T("Remove from this list. The provider login and saved data are kept.", "목록에서 제거합니다. 서비스 로그인과 저장된 데이터는 유지합니다.");
        if (row.ClaudeConnection is { } connection)
            connection.Content = account.IsConnected ? UiText.T("Connection", "연결 관리") : UiText.T("Connect", "연결");
        if (row.CursorReconnect is { } reconnect)
        {
            reconnect.Content = UiText.T("Reconnect", "다시 연결");
            reconnect.ToolTip = UiText.T("Check this account again. If its login is unavailable, open Cursor to restore it.",
                "이 계정의 로그인을 다시 확인합니다. 인증이 필요하면 Cursor를 열어 다시 연결합니다.");
        }
        if (row.CursorDisconnect is { } disconnect)
        {
            disconnect.Content = UiText.T("Disconnect", "연결 해제");
            disconnect.ToolTip = UiText.T("Forget this Cursor connection. Cursor keeps its own sign-in.", "이 Cursor 연결을 CycleArc에서 해제합니다. Cursor 로그인은 그대로 유지됩니다.");
        }
        if (row.CodexLogin is { } login)
        {
            login.Content = account.Profile.IsManaged ? UiText.T("Sign in again", "다시 로그인") : UiText.T("Reconnect", "다시 연결");
            login.ToolTip = account.Profile.IsManaged
                ? UiText.T("Renew or change this profile's login in your browser.", "브라우저에서 이 프로필의 로그인을 갱신하거나 변경합니다.")
                : UiText.T("Sign in to the intended account. After verification, this profile uses its own login and keeps its nickname and position.",
                    "사용할 계정으로 로그인하세요. 확인 후 별명과 순서를 유지하며 이 프로필에 독립된 로그인을 연결합니다.");
        }
        row.Rename.Content = UiText.T("Save name", "별명 저장");
        row.Rename.ToolTip = UiText.T("Use this nickname in CycleArc. Leave it empty to show the reported email or provider/profile label.",
            "이 앱에서 사용할 별명입니다. 비워서 저장하면 제공된 이메일이나 provider·프로필 이름을 표시합니다.");
        // An untouched editor follows the saved nickname; one the person edited keeps their text.
        if (!_labels.ContainsKey(id) && row.Label.Text != account.Profile.Label)
        {
            row.SyncingLabel = true;
            try { row.Label.Text = account.Profile.Label; }
            finally { row.SyncingLabel = false; }
        }
        System.Windows.Automation.AutomationProperties.SetName(row.Label, UiText.T("Nickname in CycleArc", "CycleArc에서 쓸 별명") + " · " + account.DisplayName);
        row.Label.ToolTip = row.Rename.ToolTip;
    }

    private static string ClaudeSource(CodexAccountView account)
    {
        var snapshot = account.Snapshot;
        if (ClaudeUsagePresentation.IsUnconnected(account))
            return UiText.T("No Claude login linked yet", "Claude 로그인 연결 전");
        if (ClaudeUsagePresentation.IsLive(snapshot))
            return UiText.T("Via Claude server refresh", "Claude 서버 새로고침");
        if (ClaudeUsagePresentation.IsLiveFailure(snapshot.TechnicalDetail))
            return UiText.T("Claude server check failed · previous value shown", "Claude 서버 조회 실패 · 이전 값 표시");
        if (snapshot.TechnicalDetail == "claude-desktop-history")
            return UiText.T("Via Claude Desktop history", "Claude Desktop 기록");
        return UiText.T("Via Claude Code statusLine", "Claude Code statusLine 수신");
    }

    private Button MoveButton(string id, int direction)
    {
        var button = ActionButton(direction < 0 ? "↑" : "↓", () =>
        {
            if (MoveAccount?.Invoke(id, direction) == true)
                OperationStatus.Text = UiText.T("Account order saved. The usage popup follows the same order.", "계정 순서를 저장했습니다. 사용량 팝업에도 같은 순서로 표시됩니다.");
        });
        button.Tag = direction < 0 ? "MoveAccountUp" : "MoveAccountDown";
        button.MinWidth = 32;
        return button;
    }

    private static void UpdateMoveButton(Button button, string name, int direction, bool enabled)
    {
        button.IsEnabled = enabled;
        button.ToolTip = direction < 0 ? UiText.T($"Move {name} up", $"{name} 위로 이동") : UiText.T($"Move {name} down", $"{name} 아래로 이동");
        System.Windows.Automation.AutomationProperties.SetName(button, (string)button.ToolTip);
    }

    public void BrowserOpened()
    {
        if (!_closed) OperationStatus.Text = UiText.T("Complete sign-in in the browser. Choose a different account there when adding another account.",
            "브라우저에서 로그인을 완료하세요. 다른 계정을 추가하려면 브라우저에서 해당 계정을 선택하세요.");
    }

    private Button ActionButton(string label, Action action)
    {
        var button = new Button { Content = label, Style = (Style)FindResource("CreditUseButton"),
            Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(6, 0, 0, 0), MinHeight = 32, FontSize = 12 };
        button.Click += (_, _) =>
        {
            try { action(); }
            catch { LogFailure?.Invoke("account-list-save-failed"); OperationStatus.Text = UiText.T("Could not save the account list.", "계정 목록을 저장하지 못했습니다."); }
        };
        return button;
    }

    private void OnAdd(object sender, RoutedEventArgs e) => StartLogin(null, NewAccountLabel.Text);
    private void OnAddClaude(object sender, RoutedEventArgs e)
    {
        if (_operation is not null || _addingClaude || AddClaudeAccount is null) return;
        _addingClaude = true;
        AddClaudeButton.IsEnabled = false;
        try
        {
            AddClaudeAccount(ClaudeAccountLabel.Text);
            ClaudeAccountLabel.Clear();
            OperationStatus.Text = "";
        }
        catch
        {
            LogFailure?.Invoke("claude-profile-add-failed");
            OperationStatus.Text = UiText.T("Could not add the Claude profile.", "Claude 프로필을 추가하지 못했습니다.");
        }
        finally { _addingClaude = false; AddClaudeButton.IsEnabled = _operation is null; }
    }

    private void OnAddCursor(object sender, RoutedEventArgs e) => StartCursorConnection(null, CursorAccountLabel.Text);

    private void StartCursorConnection(string? id, string label)
    {
        if (ConnectCursor is not { } connect) return;
        StartOperation(async token =>
        {
            var result = await connect(id, label, token);
            string? recoveryHint = null;
            if (id is not null && NeedsCursorSignIn(result))
            {
                token.ThrowIfCancellationRequested();
                if (OpenCursorDesktop())
                {
                    OperationStatus.Text = UiText.T("Cursor opened. Checking for the account’s login…",
                        "Cursor를 열었습니다. 계정 로그인을 다시 확인하는 중…");
                    for (var attempt = 0; attempt < 3 && NeedsCursorSignIn(result); attempt++)
                    {
                        await Task.Delay(CursorReconnectRetryDelay, token);
                        result = await connect(id, label, token);
                    }
                    recoveryHint = UiText.T("In Cursor, sign in to this profile’s account, then choose Reconnect here.",
                        "Cursor에서 이 프로필과 같은 계정으로 로그인한 뒤 여기서 다시 연결을 누르세요.");
                }
                else
                    recoveryHint = UiText.T("CycleArc couldn’t open Cursor. Open the Cursor desktop app, check the account, then choose Reconnect here.",
                        "Cursor를 열 수 없습니다. Cursor 데스크톱 앱을 직접 열고 계정을 확인한 뒤 여기서 다시 연결을 누르세요.");
            }

            token.ThrowIfCancellationRequested();
            await Dispatcher.InvokeAsync(() =>
            {
                if (result.Success && id is null) CursorAccountLabel.Clear();
                var code = result.Success ? result.UsageFailure : result.Failure;
                if (result.Success && code is null)
                {
                    OperationStatus.Text = UiText.T("Cursor connected. Usage updated.", "Cursor를 연결하고 사용량을 갱신했습니다.");
                    return;
                }

                if (NeedsCursorSignIn(result))
                    OperationStatus.Text = recoveryHint ?? UiText.T("Open Cursor on this PC and sign in, then choose Connect Cursor.",
                        "이 PC에서 Cursor를 열고 로그인한 뒤 Cursor 연결을 누르세요.");
                else if (code == "cursor-live-busy")
                    OperationStatus.Text = UiText.T("Connected. A Cursor usage check is already running.",
                        "연결했습니다. Cursor 사용량을 조회하는 중입니다.");
                else
                {
                    var failure = CursorUsagePresentation.FailureText(code);
                    OperationStatus.Text = !string.IsNullOrEmpty(failure) ? failure : result.Success
                        ? UiText.T("Connected. Cursor usage could not be updated.", "연결했지만 Cursor 사용량을 갱신하지 못했습니다.")
                        : UiText.T("Could not connect this Cursor profile.", "이 Cursor 프로필을 연결하지 못했습니다.");
                }
                LogFailure?.Invoke("cursor-connect-" + (code ?? "failed"));
            });
        }, id is null ? UiText.T("Reading the current Cursor login…", "현재 Cursor 로그인을 읽는 중…")
            : UiText.T("Reconnecting Cursor…", "Cursor를 다시 연결하는 중…"));
    }

    private static bool NeedsCursorSignIn(CursorConnectionResult result) =>
        (result.Success ? result.UsageFailure : result.Failure) is "cursor-live-auth-required" or CursorSession.ExpiredFailure;

    private void StartCursorDisconnect(string id)
    {
        if (DisconnectCursor is null) return;
        StartOperation(async token =>
        {
            await DisconnectCursor(id, token);
            await Dispatcher.InvokeAsync(() => OperationStatus.Text = UiText.T(
                "Cursor disconnected from CycleArc. Cursor's own sign-in was not changed.",
                "CycleArc에서 Cursor 연결을 해제했습니다. Cursor 자체 로그인은 변경하지 않았습니다."));
        }, UiText.T("Disconnecting Cursor…", "Cursor 연결을 해제하는 중…"));
    }
    private void StartLogin(string? id, string label)
    {
        if (SignIn is null) return;
        StartOperation(async token =>
        {
            var result = await SignIn(id, label, token);
            var message = result.Status switch
            {
                _ when result.Detail == "codex-identity-conflict" => UiText.T("This login is already connected to another profile. Try again and choose the intended account in the browser. The existing connection was kept.",
                    "다른 프로필에 이미 연결된 로그인입니다. 다시 시도해 브라우저에서 원래 계정을 선택하세요. 기존 연결은 유지했습니다."),
                _ when result.Detail == "codex-reconnect-quota-failed" => UiText.T("Signed in, but the quota check failed. The existing connection was kept; try reconnecting again.",
                    "로그인했지만 사용량 조회에 실패했습니다. 기존 연결은 유지했으니 다시 연결해 주세요."),
                CodexQuotaStatus.Available => UiText.T("Signed in. Each account in the list shows its quota-check result.", "로그인했습니다. 사용량 조회 결과는 목록의 각 계정에서 확인하세요."),
                CodexQuotaStatus.Cancelled => UiText.T("Sign-in cancelled. You can try again.", "로그인을 취소했습니다. 다시 시도할 수 있습니다."),
                CodexQuotaStatus.TimedOut => UiText.T("Sign-in timed out. Try again.", "로그인 시간이 초과됐습니다. 다시 시도하세요."),
                CodexQuotaStatus.CodexNotFound => UiText.T("Install Codex CLI, or select its executable in Settings → Connection.", "Codex CLI를 설치하거나 설정 → 연결에서 실행 파일을 지정하세요."),
                _ => UiText.T("Sign-in could not be verified. Update Codex and try again.", "로그인 상태를 확인하지 못했습니다. Codex를 업데이트하고 다시 시도하세요.")
            };
            await Dispatcher.InvokeAsync(() =>
            {
                OperationStatus.Text = message;
                if (result.Status != CodexQuotaStatus.Available) LogFailure?.Invoke("account-login-" + result.Status);
            });
        }, UiText.T("Preparing Codex sign-in…", "Codex 로그인을 준비하는 중…"));
    }

    private void OnDiscover(object sender, RoutedEventArgs e) => StartDiscovery(null);
    private void OnChooseHome(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = UiText.T("Choose your Codex home folder", "Codex 홈 폴더 선택"), Multiselect = false };
        if (dialog.ShowDialog(this) == true) StartDiscovery(dialog.FolderName);
    }
    private void StartDiscovery(string? home)
    {
        if (Discover is null) return;
        StartOperation(async token =>
        {
            var result = await Discover(home, token);
            await Dispatcher.InvokeAsync(() => OperationStatus.Text = DiscoveryMessage(result));
        }, UiText.T("Checking existing Codex sign-ins…", "기존 Codex 로그인을 확인하는 중…"));
    }

    private string DiscoveryMessage(CodexDiscoveryResult result)
    {
        if (result.Failed > 0 || result.SignedOut > 0)
            return UiText.T($"Connected {result.Added}; signed out {result.SignedOut}; could not check {result.Failed}. For a new login, use New account sign-in. If Codex cannot be checked, verify its installation/path in Settings → Connection.",
                $"{result.Added}개 연결 · {result.SignedOut}개 로그인 필요 · {result.Failed}개 확인 실패. 새로 로그인하려면 새 계정 로그인을 누르세요. Codex를 확인할 수 없다면 설정 → 연결에서 설치와 경로를 확인하세요.");
        if (result.Added > 0) return UiText.T($"Connected {result.Added} existing accounts. Their quota-check results are shown in the list.",
            $"기존 계정 {result.Added}개를 연결했습니다. 목록에서 사용량 조회 결과를 확인하세요.");
        return _accounts.Count > 0
            ? UiText.T("No additional Codex accounts found. Already connected accounts remain in the list. To add a different account, use New account sign-in.",
                "추가로 연결할 Codex 계정이 없습니다. 이미 연결된 계정은 목록에 있습니다. 다른 계정을 추가하려면 새 계정 로그인을 누르세요.")
            : UiText.T("No signed-in Codex accounts found on this PC. Use New account sign-in to connect one in your browser.",
                "이 PC에서 로그인된 Codex 계정을 찾지 못했습니다. 새 계정 로그인을 눌러 브라우저에서 연결하세요.");
    }

    private void StartOperation(Func<CancellationToken, Task> action, string message)
    {
        if (_operation is not null) return;
        var owner = new CancellationTokenSource();
        _operation = owner;
        OperationStatus.Text = message;
        SetBusy(true);
        _active = RunAsync();
        async Task RunAsync()
        {
            try { await action(owner.Token).ConfigureAwait(false); }
            catch (OperationCanceledException) { await Dispatcher.InvokeAsync(() => OperationStatus.Text = UiText.T("Cancelled.", "취소했습니다.")); }
            catch { await Dispatcher.InvokeAsync(() => { LogFailure?.Invoke("account-operation-failed"); OperationStatus.Text = UiText.T("Could not complete the operation. Try again.", "작업을 완료하지 못했습니다. 다시 시도하세요."); }); }
            finally
            {
                await Dispatcher.InvokeAsync(() =>
                {
                    _operation = null;
                    owner.Dispose();
                    SetBusy(false);
                    if (_closing) Close();
                });
            }
        }
    }
    private void SetBusy(bool busy)
    {
        AddAccountButton.IsEnabled = DiscoverButton.IsEnabled = ChooseHomeButton.IsEnabled = NewAccountLabel.IsEnabled = !busy;
        AddClaudeButton.IsEnabled = ClaudeAccountLabel.IsEnabled = !busy;
        AddCursorButton.IsEnabled = CursorAccountLabel.IsEnabled = !busy;
        OperationProgress.Visibility = CancelOperationButton.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        Bind(_accounts, _selected);
    }
    private void OnCancelOperation(object sender, RoutedEventArgs e)
    {
        _operation?.Cancel();
        OperationStatus.Text = UiText.T("Cancelling…", "취소 중…");
    }
    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_operation is null) return;
        _closing = true;
        e.Cancel = true;
        _operation.Cancel();
        Hide();
    }
    public void CancelOperation() => _operation?.Cancel();
    private void OnDone(object sender, RoutedEventArgs e) => Close();
    // The whole header strip moves the window, not only the heading text.
    private void OnHeadingDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && e.ButtonState == MouseButtonState.Pressed
            && e.OriginalSource is not System.Windows.Controls.Primitives.ButtonBase) DragMove();
    }

    private bool ConfirmRemove(string name) => System.Windows.MessageBox.Show(this,
        UiText.T($"Remove {name} from CycleArc?\n\nIts nickname and position are removed and it is not added back automatically. The provider login and saved data are kept.",
            $"{name}을(를) CycleArc에서 제거할까요?\n\n별명과 순서가 삭제되며 자동으로 다시 추가되지 않습니다. 서비스 로그인과 저장된 데이터는 유지됩니다."),
        UiText.T("Remove account", "계정 제거"), MessageBoxButton.OKCancel, MessageBoxImage.Warning,
        MessageBoxResult.Cancel) == MessageBoxResult.OK;
    private void OnPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { e.Handled = true; Close(); }
    }
}
