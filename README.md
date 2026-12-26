# CycleArc

**Your Codex, Claude and Cursor limits, one click away.**

A native Windows tray app for checking each account's usage, credit balance, extra spending and reset times. An optional desktop widget compares accounts side by side. Each Codex, Claude and Cursor account keeps separate limits, observation history and refresh states; unknown values stay unknown. English/Korean and Dark/Light/System themes are included.

[![Windows build](https://github.com/frozenvoice/cyclearc/actions/workflows/windows.yml/badge.svg)](https://github.com/frozenvoice/cyclearc/actions/workflows/windows.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

[Download for Windows](https://github.com/frozenvoice/cyclearc/releases/latest) · [한국어](docs/README.ko.md) · [Detailed user guide](docs/README.en.md) · [Report an issue](https://github.com/frozenvoice/cyclearc/issues)

## At a glance

<table>
  <tr>
    <td width="42%" rowspan="4"><img src="docs/images/overview-dark.png" alt="Dark detail popup: 72% of a weekly limit left, its reset time, the current pace and reset credits" width="360"></td>
    <td><strong>Desktop widget</strong><br>Every account side by side.<br><br><img src="docs/images/widget.png" alt="Dark desktop widget comparing three synthetic accounts, each with a ring, its limits and reset countdowns" width="500"></td>
  </tr>
  <tr>
    <td><strong>Mini widget</strong><br>One slim pill: the selected account, and a small ring for each of the others.<br><br><img src="docs/images/mini-widget-en-dark.png" alt="Dark mini widget: Claude with 12% left and 23 hours to its reset, and two other accounts as small rings" width="285"></td>
  </tr>
  <tr>
    <td><strong>A look without switching</strong><br>Rest the pointer on any account, even a small ring, to see all its limits.<br><br><img src="docs/images/mini-widget-preview-en-dark.png" alt="Mini widget with a preview above a small ring that carries an orange dot: Claude has 76% of its 5-hour and 12% of its weekly limit left" width="362"></td>
  </tr>
  <tr>
    <td><strong>Tray icon</strong><br>Point at it for the selected account's limits and what the others have left.<br><br><img src="docs/images/tray-preview-en-dark.png" alt="Dark card for the tray icon: Claude has 94% of its 5-hour and 59% of its weekly limit left, Main has 4% left and Cursor 99.53%" width="306"></td>
  </tr>
</table>

*Production views with synthetic accounts.*

### Mini widget

Switch with the inward-arrows button that appears when you point at the widget, **Settings → Widget → Mini widget**, or the widget's or tray icon's right-click menu.

| Do this | To |
| --- | --- |
| Read a small ring | See how much that account has left; an orange dot on it means another limit is tighter |
| Rest the pointer on an account | Preview its limits and reset times without switching |
| Click a small ring | Switch CycleArc to that account |
| Click the open account | Show or hide its detail popup |
| Point at the pill | Bring up zoom, refresh and full-widget buttons beside it |
| Drag the pill | Move it; it attaches to screen edges like the full widget |

### Display basis and settings

**Settings → General → Show usage as** switches every number, ring, bar, tooltip and alert wording between **What is left** (default) and **What is used**, while keeping usage colors and alert timing unchanged. **Tray icon** uses **Number** or **Ring** on the same basis (a Codex 100% that may be rounded stays orange in the tray ring). **Settings** and **Manage accounts** stay non-modal, so the widget and popup remain usable beside them and widget or tray display changes appear in Settings right away.

<p><img src="docs/images/settings.png" alt="Dark Settings window with General, Widget, Alerts and Connection tabs, display choices and the running version" width="480"></p>

## Get started

**Windows x64:** use a supported Windows 11 release or Windows 10 Enterprise LTSC 1809 or Enterprise/IoT Enterprise LTSC 21H2 edition. The Windows API minimum remains 1809; ordinary Windows 10 editions are outside .NET 10 vendor support. See [OS compatibility](docs/DOTNET10-MIGRATION.md#operating-systems). Both distributions bundle the .NET 10 runtime; no separate .NET installation is needed.

1. Download **`CycleArc-Setup.exe`** from the [latest release](https://github.com/frozenvoice/cyclearc/releases/latest).
   Starting with v0.10.1, the same GitHub Release also offers **`CycleArc-<version>-win-x64-portable.zip`**. Extract it to a writable folder and run its single self-contained `CycleArc.exe` in place; no separate .NET installation is needed. Portable runs do not install themselves, register Windows startup, change installation/tray registry entries, or use the managed in-app updater.
2. Run it, review the installation location, optionally select **Create a desktop shortcut**, then choose **Install → Run CycleArc → Finish**. New installations use `%LOCALAPPDATA%\Programs\CycleArc`; existing installations keep their registered location, including `%LOCALAPPDATA%\CycleArc`.
3. Open the tray icon and **Manage accounts → Add an account**. Connect an existing Codex login or sign in to another account; choose **Connect Claude** or **Connect Cursor** for those providers.
4. Point at the tray icon for a quick look, or click it for details or to refresh immediately. Right-click the tray icon and choose **Show widget** to enable or reopen the widget at its saved position and size; it stays hidden until an account is displayable. Closing the widget turns it off, and **Show widget** turns it back on without opening Settings. Installed Windows startup is opt-in; portable startup registration is unavailable. An ordinary launch opens the first running instance and shows its version.

Codex requires the installed [Codex CLI](https://developers.openai.com/codex/cli/) and network access; the CLI is not bundled. Claude requires the official Claude CLI for connection verification and the same signed-in Claude Desktop account for live checks (Pro/Max). Claude statusLine and Desktop history remain fallback sources. Cursor uses the current login in the Windows Cursor app; custom `--user-data-dir` locations are not searched.

## Running and updating versions

Installed CycleArc checks GitHub Releases 20 seconds after startup and every six hours. Review the release notes, choose **Download update**, then **Restart & update** when ready, or choose **Later**. Updates require these actions. Packages are checked for SHA-256, size and path before they can be applied.

For portable updates, exit CycleArc, download the new ZIP from Releases, replace `CycleArc.exe` in the same folder, and run it again. Portable and installed copies share `%LOCALAPPDATA%\ProMeter` accounts, settings and cache. In the same Windows session, the first desktop instance wins; exit it before switching distributions. New builds use a shared data lock across sessions of the same Windows account; older releases do not participate, so exit older desktops in every session first. Keep the portable folder path when updating so configured callbacks can still find the EXE; reconnect those integrations after moving it. See the [portable and callback details](docs/README.en.md#running-and-updating-versions).

If replacement or initial desktop readiness fails, a separate recovery process restores and restarts the verified previous app. If recovery is blocked, CycleArc retains the backup and reports its location. Settings, accounts and quota caches stay in `%LOCALAPPDATA%\ProMeter` across installation, update, recovery and removal. [Installation, callbacks and removal details](docs/README.en.md#running-and-updating-versions).

Settings are saved atomically with a previous valid backup. If the usual backup is held open, one additional recovery copy keeps settings saves working; it returns to the usual backup after the lock is released and another save succeeds.

Release artifacts are unsigned unless an approved code-signing pipeline is configured; an installer alone does not remove Windows SmartScreen warnings. [.NET migration, compatibility and signing conditions](docs/DOTNET10-MIGRATION.md).

## Troubleshooting

- **Codex not found:** install the CLI, or select its executable in **Settings → Connection**. **Login changed / Check connection:** [reconnect the affected profile](docs/README.en.md#codex-connection-recovery); account selection does not change another app's login.
- **Codex offline:** If an account lookup fails after CycleArc has verified the login, the widget keeps its last known usage and check time with a warning. A successful refresh clears the warning. After restarting CycleArc, the login must be verified again before cached usage can appear.
- **Claude awaiting usage, expired session or stale data:** sign into the same Claude Desktop account and refresh. When Claude Desktop's local OAuth access token expires while Desktop is closed, CycleArc never renews it: the account shows **Open Claude Desktop to update** with its last values, without a warning, and automatically re-checks once Claude Desktop stores a fresh token. If Desktop is already signed in but CycleArc still requests its login, older CycleArc builds may miss Desktop's migrated data location; update CycleArc and refresh. Reconnecting the CLI alone does not repair that discovery failure. Local receipts keep their original time; unknown reset times stay unknown. Repeated server throttling can require a longer interval in **Settings → Connection**. [Claude connection and recovery](docs/README.en.md#claude-code-connection).
- **Claude reset source:** a date retained across continuous Desktop/Code observations is marked **prior**; its tooltip keeps the original source and time. Ambiguous periods stay unknown, and elapsed dates stay unconfirmed until a source supplies a future time. [Reset evidence policy](docs/CLAUDE-RESET-CONTINUITY.md).
- **Cursor login changed:** sign back into the original account in Cursor to reconnect the profile. [Cursor connection and quota details](docs/CURSOR.md).
- **Cursor sign-in required after refreshing:** choose **Manage accounts → Reconnect** for the affected Cursor account. If the saved login fails authentication, CycleArc opens the installed Cursor app and briefly retries. If Cursor asks you to sign in, use the same account and choose **Reconnect** again. Older CycleArc builds may also miss Cursor's sealed access token, so update CycleArc first. [Cursor connection and recovery](docs/README.en.md#cursor-connection).
- **Cursor recent request shows Disconnected:** CycleArc's entries are no longer in Cursor's `hooks.json`. Turn **Settings → Connection → Show the model of the last Cursor request on this PC** off, apply, then turn it on again to reconnect; remaining usage is unaffected. [What the recent request means](docs/README.en.md#cursor-connection).
- **Widget missing:** right-click the tray icon and choose **Show widget**, check that an account is displayable, then reset its position in **Settings → Widget**. A click-through widget can be changed from the tray's **Widget** submenu. [Controls and widget recovery](docs/README.en.md#controls).
- **Tray icon missing:** Windows may place a new icon under **Show hidden icons (^)**; drag it onto the taskbar to keep it in view.
- **Report a failure:** include the running version, error and reproduction steps in an [issue](https://github.com/frozenvoice/cyclearc/issues). Omit credentials and conversation content.

## User guide and implementation

<a id="accounts"></a>
<a id="claude-code-connection"></a>
<a id="cursor-connection"></a>
<a id="controls"></a>
<a id="codex-connection-recovery"></a>
<a id="how-it-works"></a>
<a id="privacy"></a>
<a id="upgrading-from-earlier-releases"></a>

The [detailed user guide](docs/README.en.md) includes account examples, production-view previews, controls and earlier-release guidance. Previews use synthetic accounts; the [image guide](docs/images/README.md) records their source versions. The bar at the bottom of the popup uses a green dot for confirmed current usage, a warning icon for accounts needing attention and a neutral icon for pending or local receipts. Hover for the full status; the refresh button spins during a check. The bar groups refresh/settings and pin/close; its zoom buttons appear while you point at it or reach it with Tab. The pin button toggles keeping the popup above other windows; an upright filled pin with selected chrome means pinned, and an angled outline means unpinned. Tab to it and press Space or Enter to toggle. The rightmost **×** hides the popup while CycleArc keeps running, including when pinned. The account switcher at the top selects the account displayed in CycleArc, with each account's ring and what it has left; hover over an account for its other limits, errors and connection-recovery notices. Selection changes the CycleArc display only.

The popup and widget keep separate saved zoom levels. A small percentage between each window's −/+ buttons shows the current size relative to the original 100%, and updates with buttons or shortcuts. Localized tooltips and accessible names match `Ctrl + +` / `Ctrl + -` (80–150%); `Ctrl + 0` restores 100%. The popup briefly identifies the actual display period and any fallback. Full shared-period behavior is explained once in **Settings → General → Display period & tray guide**. Healthy, unprovided credit details use a small folded row; zero, unknown, old data, failures and reconnection requirements remain distinct.

Codex App Server rounds usage to whole percentages before sending it. When a period reports 100% while the server still explicitly allows ordinary usage (`ordinaryUsageAllowed: true` without a limit-reached signal), CycleArc shows **1% left** (99% used) to match the official Codex app. When that permission is absent or false without an unambiguous single-window quota-reached signal, a reported 100% shows **about 0% left** on the widget and detail ring. **Limit reached** requires the server's quota-limit signal, no explicit permission to continue ordinary usage, and exactly one reported period in that allowance bucket, at 100%. Buckets with multiple periods keep the approximate wording. Claude and Cursor keep any fractional percentages supplied by their usage source.

For a healthy Codex or live Claude server check, the popup marks an even-pace point on the ring: what would be left now if the shown limit were spent evenly through its window. The ring's tooltip names it. A line beside the ring states the current pace: **On track · about 45% left at reset**, **Tight · about 8% left at reset** (under 15%), or **Runs out around 16:29 · 1h 40m before reset**, in green, amber or orange. It extends the average rate since the window began, as reported at the check time, and makes no extra requests. Nothing is shown for Claude Desktop history or statusLine receipts, stale or failed data, Cursor allowances, unknown or passed resets, unused or used-up limits, or the first 10% (at least 30 minutes) of a window. When a live Claude response also reports a per-model weekly limit, the detail popup shows that model's usage, weekly-limit share and reset below the shared weekly limit without changing the ring, widget, tray or history.

In the widget, Tab moves through the accounts and then the buttons beside the widget, with a visible focus indicator. Press Enter or Space on another account to select it and open its details, or on the selected account to open and close them. Clicking does the same; dragging the widget moves the widget and saves its position.

Cursor's Monthly / Weekly widget headings show the same reset countdown format as Codex and Claude, once for allowances with the same reported deadline. Exact dates remain in tooltips and details; missing dates show **Reset not provided**, elapsed dates show **Awaiting refresh**, and differing or partly unknown deadlines get separate headings. This uses existing samples without new requests or inferred dates. Module width stays fixed; normal countdowns keep the existing single heading row, while exceptionally long localized states use a second line without shrinking or clipping the text.

Expand **Observed trends** in an account's detail popup for 24-hour, 7-day and 30-day observed history. Select a metric to keep usage percentages, credit balances, balance changes and actual extra spending separate. Unmeasured time is blank; changes in source, cap or period and failed observations are identified. No balance change is presented as consumed credits, and no depletion forecast is made. Local measurements retain at most 31 days with bounded files and age-based sampling; old conversation/observation files are untouched.

Usage percentages in **Observed trends** use a fixed 0–100% scale; point at the chart for the nearest measurement, or choose **Export CSV…** to save the range for a spreadsheet without account identity.

Right-click the tray icon for **Accounts** (switch the displayed account, Manage accounts) and **Widget** (show/close, click-through, always on top, mini widget). `F5` or `Ctrl` + `R` refreshes and `Ctrl` + mouse wheel zooms the popup or widget; an optional `Ctrl` + `Alt` + `U` shortcut in **Settings → General** opens the popup from any app. The tray icon shows what is left by default, and **Settings → General → Show usage as** switches every surface and alert between **What is left** and **What is used**. A click on the tray icon, the shortcut, or the selected account in either widget closes a popup in view and brings a covered one forward (a double-click counts as one click). Settings and Manage accounts stay non-modal so the widget and popup remain usable beside them. The popup recommends an account only when it has at least 10 percentage points more left for the same service and period or Cursor allowance. Accounts that Codex reports as blocked are excluded. For a visible account with a login error, **Open account settings** takes you to that profile. **Settings → Widget → Compact accounts** shows only names and rings, and [**Mini widget**](#mini-widget) shrinks the widget to one slim pill. **Settings → Alerts** lets you choose a near-limit threshold and get notified when a used-up limit is **available again**. Closing Settings with unsaved changes asks first, and removing an account asks for confirmation.

Saving display preferences keeps the account check schedule intact. While Windows is locked, CycleArc holds scheduled checks and account alerts. After unlock it checks overdue accounts and only sends alerts that still apply.

Recreating the widget after a display change, desktop recovery or position reset keeps an active refresh marked as busy until the shared refresh finishes.

**Settings → Widget** offers optional credit/spending and reset-count summaries, off by default. **Settings → Alerts → Credit, spending & expiry alerts** provides independent opt-in Codex low-credit, Claude monthly-cap, Cursor on-demand-cap and reset-expiry warnings with configurable thresholds. Spending alerts fire once at the threshold and again at the cap. If the first reading is already at the cap, you get a single alert. Usage alerts work independently. Claude resets are read-only: use the official Usage page. Private program fields may be absent or surface-gated, which is shown as **Not provided**, never zero. Claude prepaid funds and Codex consumed-credit amounts are not available through the current verified paths. [Provider sources and compatibility limits](docs/CREDIT-SOURCES.md).

Cursor shows each valid allowance even if another field is malformed. It keeps previous plan or on-demand amounts only within a confirmed, open billing period and shows their original check time. A new period with missing amounts shows them as unavailable.

CycleArc makes no model requests to measure usage and collects no prompts, conversations or telemetry. Credentials used for read-only provider checks stay in memory; projected quotas and local preferences remain local. [Data and privacy details](docs/README.en.md#privacy).

## Build from source

These requirements describe the 0.16.0 source build. Release downloads (installer and portable ZIP) bundle the .NET 10 runtime; their release notes identify it.

Use Windows, PowerShell 7 and the .NET 10 SDK selected by [`global.json`](global.json). Building the Native AOT Setup window also requires Visual Studio 2022 / Build Tools with **Desktop development with C++**, MSVC x64/x86 tools and a Windows SDK.

After you approve the `build-local.cmd` installer, it waits for verified desktop IPC shutdown, including an existing `CycleArc-dev` instance, before starting the installation engine. Cancellation or failed shutdown prevents installation. The completion page's Run choice is preserved, and a running app must match the installed path, build version and published SHA-256; an older development instance cannot count as this build running.

`build-local.cmd` can start with only Windows PowerShell: it surveys PowerShell 7, the selected stable .NET 10 SDK and the VS2022 C++ toolchain together. Direct interactive execution automatically prepares missing official Microsoft tools without a prerequisite selection menu, verifies signatures and actual installed commands/files after each installation, then continues the build in the same run. Windows UAC and company policy still apply; a required reboot stops the run. Use `build-local.cmd -ManualPrerequisites` to show the environment state and official manual instructions without preparing tools or building. CI, redirected/noninteractive consoles, `-NoPrerequisitePrompt` and `-SilentInstall` fail without installing prerequisites. The shipped self-contained `CycleArc-Setup.exe` needs none of these development tools.

The SDK signature check accepts Microsoft's documented `.NET` certificate subject as well as its `Microsoft Corporation` signer, and still requires a valid Windows Authenticode result and the official SHA-512. Policy blocks and required reboots from an interactive `build-local.cmd` show a Windows error acknowledgement with the cause and log location before the console closes. Other prerequisite failures record their cause in the console and failure log without requesting input.

```powershell
git clone https://github.com/frozenvoice/cyclearc.git
cd cyclearc
pwsh -NoProfile -File ./dev-run.ps1 -DevelopmentOnly
```

This runs the shared Release build and unit tests without publishing, packaging, installing or launching the app. Add `-TestFilter "<matching-filter>"` for relevant tests or `-BuildOnly` for compile only. Run affected WPF checks explicitly. `dev-run.ps1 -NoLaunch` remains the full publish/package gate; dropping `-NoLaunch` also installs/runs the separate development installation. Double-click `build-local.cmd` to build, fully verify and install the stable package from the current checkout. Double-click `quickinstall.cmd` to package and install without unit tests, the UiSmoke suite or script regressions; it is not a full validation. All Windows Actions workflows are manual-only; ordinary push/PR work requires relevant local checks and no remote CI wait. Releases select an explicit successful full run with `Release.ps1 -FullRunId <id>`. See [developer workflow and disposable installer checks](docs/README.en.md#build-from-source) and [agent instructions](AGENTS.md).

## License

[MIT](LICENSE). CycleArc is an independent project and is not affiliated with or endorsed by OpenAI, Anthropic or Cursor.
