# CycleArc

**Your Codex, Claude and Cursor limits, one click away.**

A native Windows tray app for checking Codex, Claude and Cursor profiles, remaining percentages, reset times, verified credit/spending amounts and locally observed trends. Codex reset credits and Claude's read-only reset inventory appear when available.

Below the ring, the selected account's detail popup links to its **Credit balance** (Codex), **Extra usage**
(Claude), or **On-demand** (Cursor), with the amount in brief. Open it for the reported balance or spend/cap,
remaining allowance and original check time; Cursor also shows the reported billing-period end.
Each account remembers its expansion across refreshes and restarts. Codex credits keep their own
unit and remain separate from reset credits. Claude's remaining amount is the monthly cap minus
spend, not a prepaid balance; Cursor keeps the server's remaining value. Off, zero, unlimited
and missing values stay distinct. Healthy, truly unprovided credit details read **Not provided**
in the same line; opening it shows the full card. Missing reset-credit metadata follows the same rule.
Unknown values, zero, stale data, failures and reconnection requirements retain their visible
meaning. A compact widget monetary summary is optional and off by default; account-list and
tray layouts stay compact.

Widget status appears as a small icon in each account header: a rotating arc while that
Codex, Claude or Cursor account is participating in refresh, including its queued wait,
a warning triangle for **Previous data**, a known failure or a needed account action, and a
pending or information icon for other states. Healthy server status hides the icon. Hover for
the full status, detail and original **Last checked** time; local Claude receipts use
**Last received**. Screen readers retain the same information. A retry uses an amber rotating
arc and retains the previous warning explanation and observation time; after a failed check,
the warning triangle returns. Status changes add no footer or reserved bottom space, so they do not change
the widget height. Quota rings and amounts keep the colors of their own limit whatever the status.

The **Codex**, **Claude** or **Cursor** label in the account window, selected details, tray tooltips and the widget identifies the usage provider. Connect the current Claude login or sign in through the official browser flow; CycleArc can actively check the shared Claude quota through the connected Desktop login and keeps **statusLine** and Desktop history as fallback sources. See [Claude Code connection](#claude-code-connection) and [Cursor connection](#cursor-connection). Gemini is not supported.

> **Codex:** five-hour and weekly limits appear when the official App Server reports them, including on Plus; display is not restricted by plan name. Missing windows are omitted and unknown percentages stay unknown. **Claude:** manual and scheduled refreshes first try a read-only quota check through the connected Desktop login; statusLine and Claude Desktop subscription history remain fallback sources. Missing windows stay unknown, and history samples have no reset timestamps.

[![Windows build](https://github.com/frozenvoice/cyclearc/actions/workflows/windows.yml/badge.svg)](https://github.com/frozenvoice/cyclearc/actions/workflows/windows.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](../LICENSE)
[![Platform: Windows x64](https://img.shields.io/badge/Platform-Windows_x64-0078D4.svg)](#get-started)

[Download for Windows](https://github.com/frozenvoice/cyclearc/releases/latest) · [Multi-account examples](#accounts) · [한국어](README.ko.md) · [Quick start](../README.md) · [Report an issue](https://github.com/frozenvoice/cyclearc/issues)

Previews use synthetic accounts. The account switcher and Settings previews show the current development build.
The [image guide](images/README.md) records the source versions for other previews and historical comparisons.

<table>
  <tr>
    <td align="center"><strong>Dark</strong></td>
    <td align="center"><strong>Light</strong></td>
  </tr>
  <tr>
    <td><img src="images/overview-dark.png" alt="Dark detail popup: a ring with 72% of the weekly limit left, its reset beside it, the current pace and links to trends, credits and details" width="440"></td>
    <td><img src="images/overview-light.png" alt="The same detail popup in the light theme" width="440"></td>
  </tr>
</table>

*English previews rendered from the production WPF views using sample quota data. Available windows and reset-credit details depend on what your account reports.*

## Cursor connection

1. Sign in to the intended account in the Windows Cursor app.
2. Open **Manage accounts → Add an account → Connect Cursor** in CycleArc. No token copying is needed.
3. Manual refresh and the configured automatic interval query usage. The popup shows each allowance separately, its reported reset and the last successful check; the widget offers a compact summary with those details on hover.

If the server sends an invalid percentage or a malformed team budget, other valid allowances still update. Missing plan or on-demand amounts can show an earlier reading with its original time only when a matching billing boundary confirms the same open period. A new or unconfirmed period clears those amounts. If a whole check fails, the last good reading stays visible with a warning. Amounts from a period that has ended are labeled accordingly.

If a refresh reports **Cursor sign-in required**, choose **Reconnect** on that account in **Manage accounts**. Reconnect first checks the saved login. If authentication fails, it opens the installed Cursor app and briefly retries while Cursor restores its session. If Cursor requires sign-in, sign in to the same account and choose **Reconnect** again. Manual and scheduled refreshes read the available login without opening Cursor. Cursor's own sign-in session now lasts about a day and only the running Cursor app renews it; CycleArc does not. When it has expired, the account shows **Open Cursor to update** with its last values, without a warning, and updates by itself as soon as you open Cursor.

**Cursor Models · Monthly**, **Other Models · Monthly** and **Grok Bot · Weekly** use the official names in both languages. Account cards, popup, tray and widget show the allowance and its cadence; the large ring names the allowance whose remaining percentage it shows. Reported on-demand budgets remain separate. Missing limits and reset times stay unknown; legacy dollar accounting is never added to model percentages. Failed checks keep the last good values and success time visibly stale. A changed Cursor login hides the previous account's quota; sign back in to the original Cursor account to reconnect that profile.

The Cursor widget prioritizes **Cursor Models**, **Other Models**, then **Grok Bot**, showing at most three reported allowances under Monthly / Weekly headings. Inside the ring, **Cursor**, **Other** or **Grok Bot** identifies the allowance above what is left of it; the adjacent rows and tooltip retain the full name. The ring prefers a known value in that same order, regardless of response order. Disabled on-demand and other budget rows stay in the tooltip and detail popup, along with exact reset and update times. Healthy server data hides the account's status icon; pending, stale-data and authentication states use an icon with their full explanation in the tooltip.

The existing Monthly / Weekly heading row also shows the reset countdown, in the same format as Codex and Claude (for example, **in 12d 3h**). Monthly allowances share one heading only when their reported deadlines match; differing deadlines, or a deadline known for only one allowance, stay separate. Missing dates show **Reset not provided** and passed dates show **Awaiting refresh**. Exact dates and times remain in tooltips and the detail popup. The countdown uses existing server samples and local clock arithmetic, with no additional requests or inferred next cycle. Module width, quota values and rings retain their existing sizes. Normal countdowns keep the existing single heading row; exceptionally long localized missing, elapsed or imminent-reset states use a second line without shrinking or clipping the text.

If only Grok Bot is unavailable, the monthly allowances remain updated and continue refreshing. Grok Bot's retry delay applies only to Grok Bot; its unverified value is omitted, with an explanation in the popup. Account mismatch still respects the configured automatic interval, including after reopening the popup or restarting CycleArc.

In the widget, the allowance the ring shows is named in bold ordinary text. It is the limit shown in the ring. With **Show the model of the last Cursor request on this PC** on, that is the shared pool of the last request's model when Cursor's plan documentation states one (below); otherwise it is the representative limit.

**Recent request model (optional):** turning on **Settings → Connection → Show the model of the last Cursor request on this PC** adds only CycleArc's own `beforeSubmitPrompt` and `stop` entries to Cursor's user `hooks.json`, keeping every other hook and setting. The popup adds one **Last request · this PC** row below the last check (**Last completed · this PC** once that same request's agent run completes); the widget keeps its size and shows it in the tooltip only. It covers what Cursor on this PC reported, not use on other PCs or the web, and not billing. The model is the one selected in Cursor's composer (`model_id`, otherwise `model`); a reasoning level appears only when Cursor supplies it. A model chosen inside Auto is not reported by Cursor and is never guessed. Cursor's [legacy plan documentation](https://cursor.com/docs/account/pricing/legacy-cursor-plans) places a selected third-party model (Claude, GPT, Gemini and the other third-party models on [Models & Pricing](https://cursor.com/docs/models-and-pricing)) in **Other Models** and Cursor's own Grok 4.5–4.7 and Composer in **Cursor Models**. When the latest request on this PC for that verified account, at most 12 hours old, names such a model, the popup, widget and tray ring switch to that pool's already received value, for example **Other Models 95%** after a Claude request; the row and tooltips then say **Ring shows Other Models**, with the model, the original receipt time and the linked limit. The ring names the shared pool, never the model, and every other limit keeps its own number and bar. Auto, a model without a documented pool (older Grok ids included) or a missing model keeps the representative limit (**Auto · ring unchanged**, **Limit link unconfirmed**); so does an account that reported no current value for that pool, a disabled pool (**No Other Models value · ring unchanged**) and an older receipt (**Not recent · ring unchanged**). Grok Bot's weekly allowance is never chosen this way. The pool is what the plan documents for a selected model, not a billing record: subagents, Auto and on-demand usage can draw differently. A receipt is attached only when the hook's `user_email` matches the server-verified Cursor account; it never changes the selection, remaining usage, alerts, check time or the Codex/Claude display period, and adds no server request. Only the model, reasoning setting, a hashed account and the receipt time are kept in `%LOCALAPPDATA%\ProMeter\cursor-activity.json`; prompts, code, tool output and credentials are neither stored nor logged. The hook always lets Cursor continue, but each prompt briefly starts PowerShell and the CycleArc receiver. Turning it off or uninstalling removes only CycleArc's entries. If those entries disappear, the row shows **Disconnected** and they are never re-added silently, including when other settings are saved; turn the option off, apply, then turn it on again to reconnect.

CycleArc reads only the required access-token key in Cursor's local account database and uses it in memory for first-party queries. When Cursor has sealed that value with `cursor-safe-storage:v1:`, CycleArc unwraps it in memory with the local OS encryption key and still does not persist, log or renew the token or modify Cursor settings. Disconnect affects CycleArc only. The standard Windows user-data location is supported; custom `--user-data-dir` locations are not searched. These observed internal interfaces may change. See [Windows verification and quota semantics](CURSOR.md).

| Cursor popup | Cursor widget |
| --- | --- |
| ![Cursor popup with a ring for Cursor Models, bars for Other Models and Grok Bot, and Details open](images/cursor-popup-en-light.png) | ![Cursor widget with three allowances under Monthly and Weekly reset countdowns](images/cursor-widget-en-light.png) |

Production views with synthetic usage values; these images do not show a real account.

## At a glance

- **Codex, Claude and Cursor together.** Connect an existing CLI login or sign in through the official browser flow. Connected Claude accounts appear immediately, with **Awaiting usage** until the first sample. Select an account for the detail card and tray; the widget compares accounts side by side and highlights the selection.
- **Usage in the tray.** A Windows notification-area icon keeps the meter within reach. Click for the detailed card; use the **Pin** button at the bottom to keep it above other windows. The account switcher at the top selects the account displayed throughout CycleArc. This changes the display only; hover over any account there for its limits, errors and connection-recovery notices.
- **Clear quota windows.** See usage and remaining percentages, reset times and countdowns for each reported five-hour or weekly window. The ring, tray and widget share one display period: **Auto** uses a known five-hour percentage first, then weekly. Choose **Auto / 5 hours / Weekly** from the period name beside the detail ring, or click the ring to switch when both values are known. The selection applies immediately to all three views and is saved across restarts. If the selected period has no known value, a known available period is shown with an explanation in the detail card. The detail and widget rings fill with what is left of the limit they show and are labeled **left**, for example **Weekly left 86%**; the exact used percentage stays in **Details** and the tooltips. An exhausted limit keeps an empty ring labeled **Limit reached** in red, and an unknown value stays **?** without a fill. Every ring is colored by the actual usage percentage of the limit it shows, never by another limit or the account's highest one: blue below 70%, amber from 70%, orange from 85% and red from 100%, the same for selected and other accounts. Tooltips and screen readers add **Caution**, **Near limit** or **Limit reached**. In the widget, detail popup and account summaries, quota numbers keep their normal text color even when a check fails; their rings still describe the last received usage. Yellow status icons in the widget and detail popup carry refresh failures or stale-data warnings separately. Unknown values remain unknown, and the selection marker keeps its color.
- **Reset credits.** The popup shows the available count; open it to see each credit, its expiry and **Use reset**. The list is only as tall as its credits (up to three before it scrolls). Use an individual reset after confirmation. Missing expiry information stays explicitly unknown.
- **Optional desktop widget.** A compact, draggable summary that compares every displayable Codex, Claude and Cursor account side by side: one fixed-width module each, with aligned account names and usage rings. Codex and Claude show one line per reported period: its name, the reset countdown and what is left; Cursor uses the three-allowance summary described above. An amount turns orange near its limit and red when it is used up. Accounts keep their managed order and are never combined. One row holds as many modules as the widget's own monitor allows and the rest wrap to the next row; a list taller than the work area scrolls inside it. The opacity setting fades only the widget background, so names, numbers and rings stay fully legible; new installations start fully opaque. Always-on-top and click-through are unchanged. The selected account sits on a slightly lifted surface; blue stays reserved for usage rings, and other accounts keep full contrast. Pointing at a module lifts it slightly. Click another account's module to select it and open the usage popup, or the selected account's to open and close the popup; clicking the edge or an empty part of the widget only gives it the keyboard, without opening the popup. The widget has no title bar: its size controls, refresh, mini widget, settings and hide buttons open just above it while you point at it, or below it at the top of the screen. Off-screen positions recover automatically.
- **Usage alerts.** Choose 50, 30, 20, 15, 10 or 5% left in **Settings → Alerts**. The default is 15%. Each account gets one warning per limit near that threshold and another at exhaustion. You can turn off **Available again** and the early run-out forecast separately. Forecasts require a Codex or Claude limit with at least 30% used and projected exhaustion at least 10% of the period before reset. Repeated checks and restarts preserve the last warning stage. A new period or a recovery of more than 15 percentage points above the remaining threshold rearms it. Unknown, stale and out-of-range percentages do not trigger alerts. Click the notification to open the most urgent account.
- **Your preferred appearance.** Dark, Light, or live System theme; English and Korean; keyboard zoom from 80% to 150% for the detail card and the widget, each kept separately.
- **Honest refresh states.** Codex, Claude and Cursor refresh on the selectable 1, 2, 5, 10, 30 or 60-minute interval (default: five minutes). Scheduled checks and account alerts pause while Windows is locked. A few seconds after unlock, CycleArc waits for any active check, checks overdue accounts and evaluates alerts again using recent observations. Claude actively checks the shared quota through the connected Desktop login during manual and configured scheduled refresh. Successful live data is **Updated** with a last-checked time; statusLine and Desktop history fallbacks are **Received** with source time. Failed checks keep previous values visibly stale.
- **Usage pace on the detail ring.** For a healthy Codex or live Claude server check, the popup marks an even-pace point on the ring (named in the ring's tooltip) and shows the current pace beside it. The three possibilities are **On track · about 45% left at reset** (green), **Tight · about 8% left at reset** (under 15%, amber), or **Runs out around 16:29** (orange) with **1h 40m before reset** on the next line. When a limit would end well before its reset (the same rule as the alert), both widgets show its countdown in orange with **↘**. It extends the average rate since the window began as of the check time and makes no extra requests. Nothing is shown for Claude Desktop history or statusLine receipts, stale or failed data, Cursor allowances, unknown or passed resets, unused or used-up limits, or the first 10% (at least 30 minutes) of a window.

## Get started

These .NET 10 requirements describe the 0.16.0 source build. The latest-release link serves the published version; check its release notes for the bundled runtime.

**Requirements:** Windows x64 on a supported Windows 11 release or Windows 10 Enterprise LTSC 1809 or Enterprise/IoT Enterprise LTSC 21H2 edition. The Windows API minimum remains 1809; ordinary Windows 10 editions are outside .NET 10 vendor support. See [OS compatibility](DOTNET10-MIGRATION.md#operating-systems). Codex monitoring requires the installed Codex CLI and network access; discover an existing CLI login or sign in to another account through CycleArc. Claude monitoring requires the official Claude CLI for connection verification, Windows PowerShell, a signed-in Claude Desktop account for live checks, and a signed-in Claude Pro or Max account. StatusLine and Desktop subscription history remain fallbacks.

1. Download **`CycleArc-Setup.exe`** from the [latest release](https://github.com/frozenvoice/cyclearc/releases/latest).
2. Run the setup program, review the installation location, optionally select **Create a desktop shortcut**, and choose **Install**. The shortcut option starts unchecked for a new installation; reinstalling reflects whether this installation currently has a desktop shortcut. Clearing it removes only this installation's shortcut. Updates and silent reinstalls do not recreate a deleted desktop shortcut, and the Start menu entry remains available. Follow its progress, then choose **Run CycleArc → Finish**. If installation fails, the window shows the installer log location and the cause as copyable text, and does not start CycleArc. A new installation goes under `%LOCALAPPDATA%\Programs\CycleArc`; an existing installation keeps its registered location, including the former `%LOCALAPPDATA%\CycleArc` path. Both distributions bundle the .NET 10 runtime. Your settings, accounts and quota cache remain under `%LOCALAPPDATA%\ProMeter`.
3. Open the tray icon and **Manage accounts → Add an account**. For Codex, existing CLI sign-ins are discovered automatically; choose **New account sign-in** to add another account. For Claude, choose **Connect Claude**, then connect the current login or sign in through your browser.
4. Codex appears after a successful quota check; Claude appears after verified connection and attempts a Desktop live check, with statusLine/history fallback when needed. If Codex cannot be found, install the [Codex CLI](https://developers.openai.com/codex/cli/) or open **Settings → Connection**, choose **Browse…** and select `codex.exe` or `codex.cmd`; a path that cannot start Codex is explained beside the box. For Claude setup, follow the [connection steps below](#claude-code-connection).

CycleArc discovers `codex.exe` or `codex.cmd` through PATH and supported installation locations. The Codex CLI itself is not bundled. Sign-in remains managed by Codex.

Starting with v0.10.1, the same Release offers both `CycleArc-Setup.exe`
and `CycleArc-<version>-win-x64-portable.zip`, built from the same self-contained Windows x64 EXE.
Extract the ZIP to a writable folder and run its single `CycleArc.exe`; neither a .NET installation
nor a managed CycleArc installation is required. It runs in place, without installing itself,
creating shortcuts/uninstall entries, initializing Velopack, or changing installation/tray registry
entries. Windows startup registration is unavailable in portable mode; an installed startup
preference is retained in shared settings.

### Running and updating versions

An ordinary launch keeps the first running instance in the current Windows session and opens its popup, which shows the running version. Development, installed and portable builds have equal priority. New builds use a shared data lock to prevent another desktop from starting in a different session under the same Windows account. Older releases do not acquire this lock; exit older desktops in every session before switching versions or distributions. Windows startup uses the installed launcher and does not bring an already running window forward. It is a per-account Task Scheduler task (`CycleArc Startup <SID>`) triggered at sign-in, so CycleArc starts right away rather than after every other startup app; Explorer starts HKCU Run values one by one, which left it minutes late. An earlier Run value moves to the task on the next start. If Task Scheduler refuses the task, the Run value is used instead, and if CycleArc was switched off under **Startup apps** it stays off there. Turning startup off, or uninstalling, removes only this installation's task.

Portable users check Releases manually: exit CycleArc, download the new ZIP, replace `CycleArc.exe`
in the same folder, then run it again. Portable and installed copies share the existing accounts,
settings, quota cache and backups under `%LOCALAPPDATA%\ProMeter`; the ZIP does not isolate user
data. Passive Claude and Cursor callbacks also belong to these shared integrations and can refer
to the configured portable executable path. Keep that path for ZIP replacement. If you move or
delete its folder, explicitly reconnect the affected Claude integration or turn Cursor recent
request off, apply, then on again. Managed startup retains its verified owned-callback migration.

The setup installs the stable channel and keeps it current through GitHub Releases. CycleArc checks 20 seconds after startup and then every six hours. A stable release is offered with English/Korean release notes; choose **Download update**, then **Restart & update** to apply it, or choose **Later**. Updates are not applied automatically at startup. The complete `.nupkg` is SHA-256 checked after download and again before Velopack applies it.

Release artifacts are unsigned unless the release pipeline is configured for code signing. Installing with `CycleArc-Setup.exe` alone does not remove Windows SmartScreen warnings.

Before replacement, CycleArc keeps a verified copy of the previous app outside its installation. If replacement fails or the new desktop does not become ready, a separate helper restores and restarts the previous version. Accounts and settings stay outside both app versions. If recovery itself is blocked, the backup is retained and its location is shown; this check covers startup, not failures later in a session.

The installed desktop runs from `current\CycleArc.exe` under its managed installation root. For a new install that is `%LOCALAPPDATA%\Programs\CycleArc\current\CycleArc.exe`; an existing install can remain at `%LOCALAPPDATA%\CycleArc\current\CycleArc.exe` or another registered `InstallLocation`. The root `CycleArc.exe` is the stable launcher used for desktop and Windows-startup entry points; Claude statusLine and failure callbacks use the current executable directly so stdin/stdout forwarding remains synchronous. Existing exact CycleArc-owned Claude callbacks migrate after a matching CLI identity check, including when their old executable has already been removed. Unrelated settings, the previous statusLine command, account bindings and nicknames remain intact.

The first setup launch can close an older canonical legacy desktop after verifying its current-session IPC identity. A development build running from another path keeps the normal first-instance policy. The former `%LOCALAPPDATA%\CycleArc` installation is retained when it already exists, while development builds use `%LOCALAPPDATA%\Programs\CycleArc-dev` and are not updated by the GitHub release checker.

Removing CycleArc through **Settings → Apps** (or `Update.exe --uninstall`) restores the Claude settings this installation changed before its files are deleted. Only callbacks that belong to the installation being removed are touched: the previous statusLine comes back exactly as it was, the CycleArc failure hook is removed, and a statusLine you replaced yourself, another tool's hooks and any wrapper belonging to a different CycleArc installation stay as they are. Accounts, preferences, quota caches and Claude connection records under `%LOCALAPPDATA%\ProMeter` are never deleted or signed out, so reinstalling finds them again. The cleanup is time-boxed and cannot delay removal; when settings are locked, damaged or edited at the same moment, the file is left untouched and the outcome is recorded in `%LOCALAPPDATA%\ProMeter\claude-uninstall-cleanup.json`.

<details>
<summary><strong>Update preview</strong></summary>

<p><img src="images/updates-en-light.png" alt="CycleArc update window with current and new versions, release notes, Later and Download update" width="480"></p>
<p>Production WPF view showing a sample 0.6.0 → 0.6.1 upgrade with release highlights for the multi-account widget, independent popup/widget sizing, and install progress. Downloading does not restart the app; a separate Restart &amp; update action appears after verification.</p>

</details>

### Accounts

**Manage accounts** is available in the popup and **Settings → Connection → Manage accounts**. **Add an account** offers Codex login/discovery, Claude connection and Cursor connection. It opens automatically when there is no previously checked account; existing users see their account list first. Accounts retain separate percentages, reset windows and refresh states; values are never added together. Codex reset credits and Claude's read-only inventory belong to their respective selected accounts.

**Codex profiles keep their verified login.** Profiles marked **Login changed** or **Check connection** stay visible with quota and reset credits hidden. If the affected profile is selected, the detail card, tray and widget retain that selection. Follow [Codex connection recovery](#codex-connection-recovery) to restore it.

**Connected Claude accounts remain visible while awaiting usage.** They show **Awaiting usage** and unknown limits, without increasing the attention count. Unconnected profiles stay in **Manage accounts** and do not increase the main account count. Previously received values remain visible as stale during a temporary update failure. Popup and tray show the selected account; the widget lists every visible account and marks the selected one. If none is available, the widget stays hidden and the popup shows a connection hint.

<table>
  <tr>
    <td align="center"><strong>Two ready accounts · Dark</strong></td>
    <td align="center"><strong>Two ready accounts · Light</strong></td>
  </tr>
  <tr>
    <td><img src="images/accounts-overview-en-dark.png" alt="Dark popup with a switcher for Personal, 82% left, and Work, 36% left and selected; the unconnected Claude profile is not listed" width="440"></td>
    <td><img src="images/accounts-overview-en-light.png" alt="The same popup and account switcher in the light theme" width="440"></td>
  </tr>
</table>

*These are production UI renders with entirely fictional accounts and quota data, not captures of a user's account. Names, `example.invalid` email addresses, percentages, reset times and credits are samples.*

The popup has the account switcher at the top and the selected account below it. The ring sits beside the limit it shows, that limit's reset and the current pace; every other reported limit follows as a bar with what is left. **Trends**, credits, **Reset credits** and **Details** open below from one line of links, with **Usage page** for Claude. **Details** holds the used percentages, exact reset times and the last check. The bar at the bottom shows how long ago the account was checked and its status. Received samples, stale data and failures show their notice above the ring. In the example above:

1. **Compare accounts separately.** Personal has used 18% and Work 64% of their own Codex weekly windows. These percentages are not combined into one allowance.
2. **Choose the detail account.** The raised part of the switcher marks Work as selected; accounts keep their order. The ring shows Work's **36% left**, and **Details** gives **64% used**. The reset credits also belong to Work. Hover over another account to see its limits; clicking it changes the popup, tray and widget; it does not switch the login used by your other Codex apps or start a refresh.
3. **Keep unconnected profiles out of the overview.** The previously registered Research Claude profile has not been connected. It remains in account management, but the popup lists only the two connected accounts. Connecting it makes it visible immediately; see the [Claude example](#claude-code-connection).

To connect an account, choose the option that matches your setup:

| Your situation | Choose | What happens |
| --- | --- | --- |
| First Codex use, or adding another Codex account | **Add an account → New account sign-in** | Complete the official browser login for that account; CycleArc checks its usage and keeps its Codex home separate. |
| Already signed into Codex CLI on this PC | **Find accounts on this PC** | Connect the existing login from a known Codex home. A ChatGPT website-only login is not enough. |
| Already use a custom `CODEX_HOME` | **Connect a specific Codex folder (advanced) → Choose Codex home folder** | Select that home folder, not the Codex executable or a project folder. |
| Already signed into Claude Code | **Add an account → Connect Claude → Connect current login** | Verify the current official CLI login and configure usage updates automatically. |
| Adding a separate Claude login | **Add an account → Connect Claude → Sign in to Claude** | Complete official browser login in a separate Claude configuration. When already signed in, this button reads **Sign in to another account**. |
| Already signed into the Windows Cursor app | **Add an account → Connect Cursor** | Verify the existing local Cursor login and query its separate allowances without changing Cursor's sign-in. |

Set a **Nickname in CycleArc** to recognize an account; leaving it empty shows the reported email, or a provider/profile label when email is unavailable. Codex supplies email/plan through its account API; Claude supplies login metadata through its official CLI. The circular icon shown when you hover over an account in the popup is generated locally from the displayed name and a stable account color. It is not a synced web avatar; saving a nickname does not change the provider profile. The widget shows this name even when only one account is connected. Expand **Nicknames and account actions** for details.

The account window lists each account with its ring, name and remaining limits. The **…** button beside an account unfolds its nickname, order, connection and **Remove** controls, one account at a time; an account that still needs connecting opens unfolded. Use **↑ / ↓** there to move an account. The popup follows the same order among visible accounts, which is saved immediately and retained after restart. Reordering keeps the selected tray/widget account and does not initiate a quota refresh. Select an account with usage to change which account drives the tray/widget. **Reconnect** gives a linked Codex profile an independent login; **Sign in again** renews or changes a Codex login already managed by CycleArc. **Connect** opens a Claude profile's connection window; once the profile is connected the same button reads **Connection**. A Claude profile that was never connected shows **Not connected** and asks you to choose **Connect**, because refresh cannot check it before then. **Remove** asks for confirmation, then forgets the profile from this list, including its nickname and position. The account window can be resized, moved by its header and closed with its **×** button. When another account has at least 10 percentage points more left, **Most room** names the period or Cursor allowance being compared. Only healthy accounts on the same service with the same displayed period or pool qualify. An explicit Codex restriction excludes a candidate even when the displayed limit has room. Click the recommendation to display the account.

Selecting a restricted Codex account shows **Ordinary usage limited** alongside the reported balances. The pace forecast is hidden while the restriction applies.

For login and identity errors in the popup, **Open account settings** expands the affected profile. You choose whether to reconnect. Use **Manage accounts** for profiles absent from the popup.

<p><img src="images/claude-auth-required-en-light.png" alt="A Claude login warning with an Open account settings button for the selected profile" width="440"></p>

<details>
<summary><strong>Account manager · Dark preview</strong></summary>

<p>The account manager retains all three profiles, including the unconnected Research profile. It cannot be selected yet, so it opens unfolded with its Connect, nickname and order controls. The popup above lists only the two ready accounts. Work stays selected while you arrange the list.</p>
<p><img src="images/accounts-manage-en-dark.png" alt="Dark account window with Personal and Work as one row each, and the unconnected Research Claude profile unfolded with its nickname, order, Connect and Remove controls" width="520"></p>

</details>

<details>
<summary><strong>Account manager · Light preview</strong></summary>

<p><img src="images/accounts-manage-en-light.png" alt="The same three synthetic profiles in the light account window, with Work selected" width="520"></p>

</details>

**Find accounts on this PC** checks `CODEX_HOME` from the process/user/machine environment and the default `~/.codex` directory through `account/read`. It cannot discover an account signed in only on the ChatGPT website. **Connect a specific Codex folder (advanced) → Choose Codex home folder** connects another known home; choose the home, not the executable or a project folder. It does not search the disk for credentials or copy an existing login. Imported homes stay linked to their original Codex installation until **Reconnect** creates an independent login for that CycleArc profile.

New and reconnected Codex profiles receive separate homes under `%LOCALAPPDATA%\ProMeter\accounts\<local-id>\codex-home`. Only the installed Codex process stores and renews credentials there. One browser login can run alongside usage checks for other accounts.

Removing a profile forgets its reference without logging out or deleting its Codex home. It will not be automatically re-added. A custom home can be connected again with the folder picker.

The first launch opens the detail card. Later launches start in the tray; `CycleArc.exe --show` opens the card at startup. If Windows hides the tray icon, move it out of the notification-area overflow. Starting with Windows and showing the desktop widget are optional settings.

#### Codex connection recovery

Nicknames are local display names. **Same reported login email as another profile** means that the profiles report the same login email; the official protocol cannot distinguish workspaces sharing that email. When a profile linked from an existing Codex home matches a profile signed in separately through CycleArc, the linked profile instead shows **Check connection** and hides its quota and reset credits. That conflict remains until reconnection, including after restart or removal of the matching profile. **Check connection** also appears when the saved account binding cannot be verified.

1. Open **Manage accounts** and find the affected Codex profile. Choose **Reconnect** for a linked profile, or **Sign in again** for a login managed by CycleArc.
2. Complete the official browser login with the intended account.
3. **Reconnect** verifies login and usage before replacing the old link. It preserves the nickname, list position and selection. Cancelling, choosing an already connected account or failing the usage check keeps the existing link.

Browser sign-in has a five-minute deadline and can be cancelled. If it times out and the browser later cannot connect to the localhost callback, start sign-in again from the same profile button to open a new session.

### Claude Code connection

**Claude subscription usage is shared across Web, Desktop and Code.** CycleArc actively checks the shared quota during manual refresh and the configured automatic interval through the connected Claude Desktop login. A successful server check is labeled **Updated** with its last checked time. Claude Code statusLine and Claude Desktop's local subscription usage history remain fallback receipts, labeled **Received** with their source time; Web/Desktop activity also consumes the same allowance. [Official usage-limit explanation](https://support.claude.com/en/articles/11647753-how-do-usage-and-length-limits-work).

To check current usage independently, choose **Usage page** on the Claude detail card, or **Open usage page** in the connection window. It opens [Claude Settings → Usage](https://claude.ai/settings/usage) in your browser; check that the intended account is signed in. Opening the page does not refresh CycleArc. Public API, CLI and SDK documentation still provide no supported stable personal-subscription quota query. CycleArc uses a narrow private first-party Desktop profile/usage path for its live check; it may change without notice. See the [dated research and decision](CLAUDE-USAGE-RESEARCH.md).

1. Open **Manage accounts → Add an account → Connect Claude**. Set an optional nickname.
2. Choose **Connect current login** to verify the existing Claude CLI login, or **Sign in to Claude** to complete the official browser flow. CLI verification establishes the CycleArc connection; live quota requests use the connected Claude Desktop login. Other settings and the existing status line are preserved; no JSON copying is required.
3. Sign in to the **same account in Claude Desktop**, then choose **Refresh** in CycleArc. Manual and automatic refresh query the shared quota directly, without a model request. The interval in **Settings → Connection** applies to Codex, Claude and Cursor (default: five minutes).

When a live Claude response also reports a per-model weekly limit, the detail popup shows that model's usage, share of the weekly limit and reset below the shared weekly limit, without changing the ring, widget, tray or history.

Claude Code statusLine and Desktop subscription history also provide local fallback samples. CycleArc preserves their observation times; rereading a file does not count as a successful server check. Desktop history may be delayed and has no reset timestamps.

Previously supplied resets can survive a continuous source transition with a **prior** marker and their original source/time in the tooltip. Usage decreases, contradictory clocks or a long observation gap leave that period as **Reset not provided**. When a previously supplied reset time has passed and no new one has arrived, the detail says **Next reset unconfirmed** and the widget says **Reset unconfirmed**. A full remainder does not start a new period, and CycleArc does not invent a countdown until a source supplies a future time. See the [reset evidence and cache policy](CLAUDE-RESET-CONTINUITY.md).

Only the running Claude Desktop app renews its local OAuth access token; CycleArc never writes or refreshes Desktop credentials. When that access token has expired while Desktop is closed, CycleArc sends no network request, keeps the last valid values visible without a warning as **Open Claude Desktop to update**, and automatically re-checks as soon as Claude Desktop writes a usable token again. If authentication fails or no Desktop login is present, the profile shows **Claude Desktop login required** and keeps the last valid values marked as stale. If the Desktop identity does not match the connected account, CycleArc hides all Claude quota for that profile. Sign in to the intended account in Desktop, then refresh. Rate-limit and request failures also retain previous values and show the reason the check failed.

If Desktop is already signed in but the login warning remains, an older CycleArc build may be looking in Desktop's previous data location. Update CycleArc and refresh; reconnecting the CLI alone does not repair this path mismatch. CycleArc recognizes the migrated `%LOCALAPPDATA%\Claude-Data\claude_pzs8sxrjxfjjc` location as well as the previous packaged and roaming locations. These are observed app-owned locations, not a documented Anthropic interface. See the [Desktop path compatibility review](CLAUDE-USAGE-RESEARCH.md#desktop-data-location-review--2026-10-23).

A Claude plan change keeps the same account when its email and organization match. After sign-in recovery, callbacks from an older connection generation cannot change the latest sample or its receipt time. Older saved bindings are upgraded only after their identity is verified; see [connection compatibility](CLAUDE-INTEGRATION.md#account-identity-compatibility).

**CycleArc actively checks the shared quota through the connected Claude Desktop login.** StatusLine and Claude Desktop history remain fallback receipts. A connected account can show **Awaiting usage** until the live or fallback source returns a valid sample. When live data succeeds it is labeled **Updated** with its server-fetched time; fallback data is **Received** with its source time. When sources are available together, the newer observation wins. Repeating **Connect current login** reuses the same verified binding and preserves its name and cached quota. Closing or cancelling a new connection before it succeeds removes its empty draft.

<details>
<summary><strong>Connected, awaiting usage · Dark and Light</strong></summary>

<p><img src="images/claude-waiting-en-dark.png" alt="Connected Claude awaiting its first usage: a gray ring with a question mark, what to do next and a Usage page link" width="440"> <img src="images/claude-waiting-en-light.png" alt="The same connected waiting state in the light theme" width="440"></p>

</details>

<table>
  <tr><td align="center"><strong>Automatic connection · Dark</strong></td><td align="center"><strong>Automatic connection · Light</strong></td></tr>
  <tr>
    <td><img src="images/claude-connection-en-dark.png" alt="Production Claude connection window with synthetic signed-in identity, current-login connection, another-account connection and Open Claude Code terminal buttons" width="530"></td>
    <td><img src="images/claude-connection-en-light.png" alt="The same automatic Claude connection window in the light theme; no manual JSON entry" width="530"></td>
  </tr>
</table>

*Research is selected below, alongside two Codex accounts. Synthetic server data (46% five-hour, 11% weekly, with reset times) shows the **Updated** state. These previews do not access a real login.*

<table>
  <tr><td align="center"><strong>Desktop live quota · Dark</strong></td><td align="center"><strong>Desktop live quota · Light</strong></td></tr>
  <tr>
    <td><img src="images/claude-live-en-dark.png" alt="Synthetic Claude live quota: 54% of the five-hour limit left with its reset and pace, and a bar with 89% of the weekly limit left" width="440"></td>
    <td><img src="images/claude-live-en-light.png" alt="The same synthetic Claude live quota in the light theme" width="440"></td>
  </tr>
</table>

The official statusLine JSON has **no account email or account ID**. Desktop history carries an organization ID, not an email. The live Desktop reader reads only the app-owned config.json and Local State, decrypts the protected OAuth access token in memory with Windows DPAPI/AES-GCM, verifies the profile response email and organization against the bound identity, then requests usage. It never writes or refreshes Desktop credentials, reads cookies, or stores the token. A mismatched identity hides all Claude quota for that profile and cannot replace the last-good projection. Email stays in memory for display; a nickname takes precedence.

A successful live response is **Updated** and shows its server-fetched time. StatusLine and Desktop history fallbacks stay **Received** with their original source time. Authentication, rate-limit and ordinary request failures preserve the last-good values as **stale**. A Desktop profile identity mismatch hides all Claude quota for that profile and never replaces the last-good projection. Manual and scheduled refreshes attempt the live check, while the two-second passive loop reads only local sources. No reset is inferred when a source omits it, and percentages never roll back to zero locally. Claude has no Codex reset-credit controls.

A Claude server rate-limit warning means the usage lookup was throttled; it does not mean the displayed subscription quota is exhausted. A one-minute interval is supported, but frequent checks can meet the server's request limit. If the warning repeats, increase the interval from **Settings → Connection**, starting with the five-minute default. Manual and automatic checks both respect the server's retry delay; if none is provided, CycleArc waits one minute. No interval is guaranteed to avoid server throttling.

<details>
<summary><strong>Claude Desktop history fallback · Dark and Light</strong></summary>

<p>This separate preview shows a Claude Desktop history sample: 91% five-hour and 47% weekly usage, with unknown reset times. It is labeled <strong>Received</strong> with its original observation time. A server-check failure additionally marks retained values as stale. The two Codex accounts still show current data.</p>
<table>
  <tr>
    <td><img src="images/claude-overview-en-dark.png" alt="Dark popup with Research Claude selected from Desktop history: 9% of the five-hour and 53% of the weekly limit left, resets not provided, and a notice about the source" width="440"></td>
    <td><img src="images/claude-overview-en-light.png" alt="The same Claude Desktop history values in the light theme" width="440"></td>
  </tr>
</table>

</details>

**Connection details → Disconnect** first saves the disconnected state, then restores the previous status line and removes CycleArc's own failure hook. The profile stays hidden from the main view across restarts while its last-good cache and configuration remain in account management. Reconnecting shows **Awaiting usage** until a live or fallback source succeeds; it does not log out of Claude.

If setup reports that the statusLine command is too long, move the existing inline statusLine into a script file and use a short command to call it, then connect again. The limit applies to the full generated command, including paths and encoded options; failed setup preserves the existing settings.

Usage comes from the Desktop live profile/usage check when available, then the official statusLine input or Claude Desktop app-owned history fallback. The live reader reads only config.json and Local State, decrypts the OAuth access token in memory with Windows DPAPI/AES-GCM, verifies the bound profile, requests quota and discards the token. It never writes or refreshes Desktop credentials, reads cookies, launches a model turn, inspects transcripts or stores raw history. The private endpoint is an internal compatibility dependency and is not claimed as an official public API. It saves projected quota fields, source/receipt/status metadata and local connection paths/fingerprint.

### Controls

| Action | Result |
| --- | --- |
| Point at the tray icon | Show a card with every limit of the selected account, when it was last checked and what each other account has left |
| Click the tray icon | Open the detail card; hide it when it is in view, or bring it forward when another window covers it |
| Refresh button | Check account limits immediately |
| Period name beside the ring | Choose **Auto / 5 hours / Weekly**, the period shared by the detail ring, tray and widget; saved across restarts |
| Click the usage ring | Switch between five-hour and weekly usage when both values are known |
| Account switcher at the top of the popup | Select the account displayed in CycleArc; hover over an account to see its other limits and status |
| Trends, credits and Details under the ring | Open or close that part of the popup |
| Status icon at the bottom of the popup | Hover for the full status; green means confirmed current usage, a warning means attention, neutral means pending, unknown or local receipt |
| Rightmost × | Hide the detail popup, including when pinned; CycleArc, the widget and background checks keep running |
| Pin button | Toggle keeping the popup above other windows; upright filled means pinned, angled outline means unpinned. Use Tab, then Space or Enter. The state is saved. |
| `Ctrl` + `+` / `Ctrl` + `-` | Enlarge or reduce the focused window - the detail card or the widget |
| `Ctrl` + `0` | Restore the focused window to 100% |
| Zoom out / Zoom in (−/+) | The same step as the shortcut, for that window only. They appear while you point at the popup's bottom bar or at the widget |
| Drag the widget | Move it and save its position; a finished drag never opens the popup |
| Click a widget account | Select another account everywhere and open the usage popup; on the selected account, open or close the popup, or bring it forward when another window covers it. A double-click counts as one click |
| Settings or Manage accounts is open | The widget and popup stay usable, and display options changed on the widget or in the tray menu show in the open Settings window |
| Click the widget's edge or empty area | Give the widget the keyboard, without opening the popup |
| Hover over the widget | Buttons open above it, or below it at the top of the screen: resize the widget, refresh, switch to the mini widget, open Settings, or hide it without exiting CycleArc. They never cover an account, and tooltips and accessible names identify each action |
| Movement in the widget | The refresh icon turns while accounts are checked and shows a check mark when all of them succeeded; rings move to a new value; a ring spreads three times when that account's most urgent limit gets worse. Turning off Windows animation effects turns all of this off |
| Tab in the widget | Move through the accounts in their order, then to the buttons beside the widget, with a visible focus indicator; Escape returns to the accounts |
| Enter or Space on a focused widget account module | The same as a mouse click on that account |
| Right-click the widget | Open its menu, including Close widget |
| Right-click the tray icon → Show widget | Enable and reopen the widget at its saved position and size; it stays hidden when no account is displayable |
| Right-click the tray icon → Accounts | Switch the account shown in the popup, tray and widget, or open Manage accounts |
| Right-click the tray icon → Widget | Show or close the widget and toggle click-through, always on top or the mini widget, including while a click-through widget cannot be right-clicked |
| Settings → Widget → Mini widget | Shrink the widget to one slim pill: what is left and the time to reset for the selected account, a small ring for each of the others. Rest the pointer on an account to see everything it has left and when it resets; for a small ring that works without switching to it. Also among the buttons shown when you hover over the widget, and in the widget's and the tray's right-click menus. The two layouts fade into each other unless Windows animation effects are off |
| Small rings in the mini widget | Each fills as much as the account's own ring does when you open it: nearly full with plenty left, a sliver at 2%. The empty part turns pale orange near the limit and pale red once used up; gray means the last check failed or nothing is known. A small dot on a ring means another limit is more urgent than the one shown |
| Settings → General → Show usage as | **What is left** (default) or **What is used**. Numbers, rings, bars and tooltips in the popup, both widgets, the account window and the tray, and the wording of usage alerts, all change together. Colors and the moment an alert comes stay the same. Details lists both values, and money amounts keep their own labels |
| Click in the mini widget | A small ring switches to that account; the account with numbers opens or closes the detail popup |
| Hover over the mini widget | Zoom, refresh and full-widget buttons appear on its left, or on its right when the left has no room. With the keyboard, Tab continues from the last account to these buttons |
| `F5` or `Ctrl` + `R` in the popup or widget | Refresh all accounts, the same as the refresh button |
| `Ctrl` + mouse wheel over the popup or widget | Enlarge or reduce that window one step per notch |
| `Ctrl` + `Alt` + `U` (optional) | Open or hide the popup from any application. Turn it on in **Settings → General**; if another program owns the keys, CycleArc says so |

Drop the widget or detail popup near a screen edge, or push it partly past one, to align it with a 2-DIP inset on the monitor where you release it, keeping its size. Hold **Shift** when releasing a drag to skip snapping for that move. Attached edges keep their inset when you zoom or the content changes. Turn this off in **Settings → General → Snap windows to screen edges**.

The small percentage between those −/+ buttons shows the current size relative to the original 100%, updating with buttons or shortcuts. The zoom shortcuts also support the numeric keypad. The detail card and the widget keep their own size: a shortcut or button changes only the window it was aimed at, and both sizes are saved across restarts. The tray menu resets either one: **Reset size (100%)** for the detail card, **Reset widget size (100%)** for the widget. Widget position can be reset from **Settings → Widget**; applying or saving moves it to the primary screen and recreates its window so a missing widget can recover even when Windows reports it as visible.

With **Show widget** enabled and a displayable account, CycleArc checks the native window every two seconds and restores unexpected hiding, minimization or displacement behind ordinary windows despite an enabled always-on-top setting, without taking keyboard focus. After sleep, unlock or display changes it recreates the widget with the saved position, opacity and interaction settings. Turning the widget off still keeps it hidden. Recovery events are recorded in the local app log.

The **Number** tray style, the default, shows bold digits as large as the native icon slot allows, keeping their original font proportions on a transparent background. The **%** sign is omitted: **33** means **33% left**, or **33% used** with **Show usage as → What is used**. Text is white on a dark Windows taskbar and dark on a light taskbar, independently of the app theme. The number is for the selected account and the period chosen in the detail card. **Auto** prefers a known five-hour value, then weekly. The tooltip identifies the period being shown; switching periods only changes the display of the received data. Unknown usage is **?**. Check the tooltip or detail card for status and receipt time. It always counts the same way as the popup and widget; the separate usage-number style of earlier versions is gone, and updating turns it into **Number**. The optional **Ring** empties as you use the limit and is a thin red outline once nothing is left (orange for a Codex 100% the server may have rounded up); counting what is used, it fills instead. It colors a valid sample by its actual, unrounded percentage used: blue below 70%, amber from 70%, orange from 85% and red from 100%. A value such as 99.6% used can read **0** but stays orange and is not treated as used up. Stale data or a lookup/connection problem keeps its yellow ring whatever the percentage. Without a known value, the ring is gray with **?**.

<p><img src="images/ring-bands-widget-en-dark.png" alt="Dark widget with ten synthetic accounts, by usage: Personal 69.99% blue, Research 70% and Design 84.99% amber, Work 85% and Writing 99.6% orange, Prototype and Confirmed Codex used up, Rounded Codex about 0% left, stale Travel 90% orange with a yellow status warning and unknown Lab gray" width="900"></p>
<p><img src="images/ring-bands-detail-en-light.png" alt="Six light detail popups with Details open, by usage: 69.99% blue, 70% amber, 99.6% orange with a sliver left, a used-up Cursor limit, a rounded Codex limit at about 0% left and a confirmed used-up one" width="900"></p>
<p><img src="images/ring-bands-tray.png" alt="Ring tray icons showing what is left, at 16, 24 and 32 pixels on dark and light taskbars, by usage: 69.99, 70, 84.99, 85, 99.6, 100, stale 90 and unknown" width="560"></p>

*Ring colors on synthetic sample accounts. Codex's tray glyph rounds 99.6% used to 0, but the ring stays orange.*

All three providers use whole-percent text in the widget and up to two decimal places in the detail popup, including its ring, bars and **Details**. Widget rounding uses the received value: **76.91% → 77%**, while **76.499% → 76%**. For a complementary used/remaining pair, the remaining display complements the rounded usage: **76.5% / 23.5% → 77% / 23%**. Nonzero values below 1% show **<1%**, and values above 99% but below 100% show **>99%**. Detail values omit trailing zeros (**97.1%**, **77%**) and preserve tiny values as **<0.01%** or **>99.99%**. Unknown or invalid percentages stay **?**. Monetary amounts, unlimited/off labels, precise widget tooltips, original values and warning colors keep their existing meaning; popup and widget ring arcs fill with the share they name, what is left unless you chose what is used. Tray digits, tooltips and rings keep their existing policy, including Cursor's **76.91% → 77** tray digits.

Codex App Server rounds its usage values before CycleArc receives them, so actual usage such as 99.6% can arrive as 100%. When the server still explicitly allows ordinary usage (`ordinaryUsageAllowed: true` without a limit-reached signal), CycleArc displays **1% left** (99% used) to match the official Codex app. When that permission is absent or false without an unambiguous single-window quota-reached signal, the widget and detail ring show **about 0% left** for that boundary. **Limit reached** requires the server's quota-limit signal for the selected allowance bucket, no explicit permission to continue ordinary usage, and exactly one reported period in that bucket, at 100%. A bucket with multiple periods keeps the approximate wording because the signal does not identify which period reached its limit. Workspace credit and spending-limit signals do not establish that a five-hour or weekly allowance is exhausted. Claude and Cursor retain fractional usage supplied by their source, so 99.6% used shows **<1% left** in the widget and **0.4% left** in the detail popup. Values describe their last check time.

The widget uses a small icon beside the account name for status, with no status footer or reserved bottom space. Successful server samples hide the icon. Hovering over an account in the popup's switcher shows each reported limit as a bar filled with what is left, at popup precision, and any status that needs attention. Exact check times and source information remain in the account tooltip and detail popup. Claude Desktop history and Code statusLine samples retain **Received** in the widget tooltip; stale data, failed checks, sign-in/account changes and initial waiting states show an icon with their full status and original time in the tooltip and screen-reader description. A new failure shows the warning icon, and a subsequent successful server check hides it again without changing the quota rows, ring alignment, widget width or height. Changes to the account list or reported quota windows can still change the layout.

<details>
<summary><strong>Settings and compact widget</strong></summary>

Settings has four tabs, **General**, **Widget**, **Alerts** and **Connection**. Each setting is one row, and longer tray/connection instructions expand on demand. The running app's version is at the bottom left, with its full build identifier in the tooltip. **Apply** puts changes into effect and keeps Settings open, so you can check the widget, tray and popup; **Save** applies and closes. Apply is available only while something has changed, and **Cancel** afterwards keeps what was already applied. Closing Settings with **×**, **Esc** or Alt+F4 while something is unsaved asks whether to save it; **Cancel** discards without asking. Dragging the widget **Opacity** slider previews it on the widget immediately; closing without applying returns the widget to its applied opacity. **Settings → Widget → Compact accounts** shows each account as its name and a ring that names its period, fitting more accounts per row; period details stay in the popup.

Saving a display preference does not start a usage check. Changing only the Codex executable rechecks Codex. Changing the interval keeps each account’s last check as its starting point. If another app already uses Ctrl+Alt+U, click the notification to open the shortcut setting in **General**.

The popup briefly identifies the actual display period and any fallback. The full explanation
of the period shared by the popup, tray and widget is centralized in **Settings → General →
Display period & tray guide**.

<p><img src="images/settings.png" alt="Dark Settings window with four tabs, one row per setting and the running version" width="560"></p>
<p><img src="images/settings-alerts-en-dark.png" alt="Alerts settings with a usage threshold, early forecast and recovery switches, and separate spending controls" width="560"></p>
<p><img src="images/widget.png" alt="Dark desktop widget comparing three sample accounts side by side, each with a ring, its limits and reset countdowns" width="740"></p>
<p><img src="images/compact-widget-en-dark.png" alt="Dark widget with Compact accounts on: three synthetic Codex accounts showing only names and rings labeled Weekly" width="474"></p>
<p><img src="images/mini-widget-en-dark.png" alt="Dark mini widget: Claude with 12% left and 23 hours to its reset, and two synthetic accounts as small rings" width="285"></p>
<p><img src="images/mini-widget-preview-en-dark.png" alt="Dark mini widget with a preview above a small ring that carries an orange dot: Claude has 76% of its 5-hour and 12% of its weekly limit left" width="362"></p>
<p><img src="images/mini-widget-preview-open-en-dark.png" alt="Dark mini widget with the same preview above its open account: Claude has 76% of its 5-hour and 12% of its weekly limit left" width="282"></p>
<p><img src="images/tray-preview-en-dark.png" alt="Dark card for the tray icon: Claude has 94% of its 5-hour and 59% of its weekly limit left, Main has 4% left and Cursor 99.53%" width="306"></p>
<p><img src="images/tray-menu-en-dark.png" alt="Dark tray menu with Open, Show widget, Refresh all, Accounts and Widget submenus, Settings and Exit" width="265"></p>

</details>

## How it works

CycleArc starts a bounded, short-lived **Codex App Server** process per account and requests account/rate-limit metadata. Every UI entry point shares the same refresh batch, with at most two simultaneous reads. One interactive login may run alongside reads for other accounts. It does not run a model turn to measure usage.

Percentages come from the reported limit windows. CycleArc does not turn them into invented request counts or combine unrelated reset periods. A successful Claude Desktop live check is labeled **Updated** with its fetched time; statusLine and Desktop history fallback values are **Received** with source time. A temporary failure leaves last-good values visible as stale. Claude manual and scheduled refreshes use the active Desktop check; the two-second passive loop reads only local projections. The newer fallback observation is displayed when live data is unavailable.

Countdowns and “last checked” ages update locally once a minute without another server request.

The detail popup's **Trends** link opens **Observed trends**, with 24 hours / 7 days / 30 days and a separate metric selector. Usage percentages always use a 0–100% scale and amounts start from zero, with gridlines and the time range under the chart; point at the chart to read the nearest measurement and its source. **Export CSV…** saves the selected range (original UTC times, values, units, sources, changes and gaps, without account identity) for a spreadsheet. It shows only measured percentages, credit balances, signed balance changes and actual extra spending. No past data is invented and unmeasured time stays blank. Source times, failures, old observations and period/cap/source changes remain distinct; no consumption-rate forecast is made. A balance decrease is not proof of spending.

<details>
<summary><strong>Credit monitor previews · synthetic data</strong></summary>

The views below use synthetic accounts and observed points. The widget
summary is enabled for the preview; it is off by default. Claude grants are read-only and
depend on the account's supported data source.

<p><img src="images/monitoring-en-dark-detail.png" alt="Dark Claude popup with the spending trend and the read-only reset inventory open" width="440"></p>
<p><img src="images/monitoring-en-light-widget.png" alt="English light three-account widget retaining rings and reset timers with optional amount summaries" width="720"></p>

</details>

**Settings → Widget** has separate credit/spending and reset-count switches, both off by default. The compact optional line shows Codex credits, Claude extra spend or personal Cursor on-demand spend; its tooltip and existing detail action provide the full data. Unknown amounts occupy no extra space.

In **Settings → Alerts → Credit, spending & expiry alerts**, choose a Codex credit threshold, separate Claude and Cursor spending thresholds (1–100%) or a reset expiry warning (1–30 whole days). You can enter `90` or `90%` for a percentage. If any number is invalid, applying or saving returns you to the field and keeps the previous settings.

Spending alerts fire once when the threshold is met and once at the cap. A first reading at or above the cap gives only the cap alert. A drop at least five percentage points below the threshold, a new reported period or a policy change rearms the warning. Older versions stored just one warning flag. A previously reached cap may be announced once more after upgrading. When a Cursor percentage and amount trigger the same stage in one check, CycleArc shows it once. Failed checks, disabled or unlimited budgets and observations older than 15 minutes cannot trigger a spending alert. Claude does not supply the monthly billing boundary, so a calendar month change alone does not reset the warning.

A missing reset time or a shift of up to ten minutes no longer breaks a trend line or marks a new period in the CSV. Real changes in the reported period, data source, cap or cumulative counter are still recorded.

Claude reset inventory is read-only. Active, unpaused, unexpired grants contribute to the count; usable-now and type are shown only when supplied. Choose **Usage page** on the Claude card to use them. The existing Desktop OAuth GET may omit the private program entirely; this is **Not provided**, not zero. No additional program request, CLI impersonation, credential renewal or Claude reset POST is sent. [Provider sources and compatibility limits](CREDIT-SOURCES.md) separate prepaid funds, spending caps, included usage and actual charges.

### Privacy

- No prompt, response, conversation, project, or rollout collection.
- Claude live refresh reads only the app-owned Desktop config.json and Local State needed to obtain its protected OAuth token; DPAPI/AES-GCM decryption is memory-only. It never writes or refreshes Desktop credentials, reads cookies, or persists the token. StatusLine and Desktop history are projected fallbacks.
- No external telemetry or analytics.
- Only local preferences, profile references/labels, projected quota metadata, bounded typed measurements, source/receipt metadata, connection paths/identity fingerprints and safe diagnostic logs are retained. Reported emails stay in memory for display. The Desktop token is discarded after the read; raw provider history, credentials, cookies, prompts, responses and transcripts are never copied into CycleArc.

Settings and quota cache remain under `%LOCALAPPDATA%\ProMeter` for upgrade compatibility. Settings use atomic replacement with a previous-good backup and recovery if the primary file is damaged.
An open canonical backup can defer its rotation to one fixed `settings.json.bak.next` recovery copy, keeping settings saves working. After the lock is released, the next successful save moves that copy back to the usual backup. Builds that know this recovery copy prefer it over the older backup if the primary is damaged; older builds only know the usual backup.
The account registry (`codex-accounts.json`) also uses atomic writes and a previous-good backup. The legacy default profile uses `codex-snapshot.json`; new profiles and profiles replaced through **Reconnect** have separate quota caches. Reconnection preserves the old home and cache. Existing preferences and historical files are preserved.

The new bounded measurement history is stored in `usage-history` with hashed provider/profile/verified-identity keys. It retains at most 31 days, 8,192 points and 256 status records per account; files are limited to 2 MiB each plus a backup, with at most 64 saved identities and 16 loaded full states. Bounded pending tails keep unsaved changes when a full state is evicted. Changed measurements coalesce within one minute, unchanged newly observed values at 15 minutes; older points thin to 15 minutes / one hour while preserving boundaries until hard limits. Extreme activity can evict points earlier. The two-second passive loop never writes history. Tokens, emails, account labels, messages and code are excluded. Source-provided observation times are never renewed by cache reads.

The legacy observation history remains retired. CycleArc does not read,
write, create or delete `quota-observations.json`, `quota-observation-epoch.json` or their
`.bak` files. Existing files stay untouched for rollback. This does not remove quota caches
or Claude's bounded local `plan-usage-history.json` fallback reader. See
[current quota and retired observation history](ARCHITECTURE.md#current-quota-and-retired-observation-history).

CycleArc is an independent project and is not affiliated with or endorsed by OpenAI, Anthropic or Cursor. Compatibility depends on the installed Codex App Server, Claude CLI/statusLine protocol, Desktop OAuth/history formats, Cursor local authentication/usage endpoints, first-party quota responses and the metadata available to your account.

## Build from source

Requires Windows, PowerShell 7, and the .NET 10 SDK selected by `global.json`. Building `CycleArc-Setup.exe` from source also requires Visual Studio Build Tools 2022 with the **Desktop development with C++** workload (including the MSVC x64/x86 tools and Windows SDK) because the setup window is Native AOT. Running a shipped installer does not require Visual Studio or these development tools, and `build-local` reuses an existing Visual Studio installation when it already provides suitable components.

`build-local.cmd` also starts on Windows with only built-in Windows PowerShell. It surveys PowerShell 7, the stable Windows x64 .NET 10 SDK actually selected by this checkout's `global.json`, VS2022, MSVC/link.exe and the Windows SDK import library together. Direct interactive execution automatically installs or repairs missing official tools in that order without a prerequisite selection menu, re-probes after each installation and continues the existing build/test/package gate in the same run. Use `build-local.cmd -ManualPrerequisites` to show the environment state and official manual instructions without preparing tools or building. PowerShell prefers the official winget source, with an official PowerShell release MSI fallback; the SDK uses Microsoft's stable release metadata and a signed x64 SDK installer (not a runtime). Downloads follow approved HTTPS endpoints and must pass Microsoft Authenticode verification before execution (accepting Microsoft's documented `.NET` certificate subject as well as `Microsoft Corporation`); the SDK also checks its published SHA-512. Existing VS2022 instances are modified or repaired in place. Other SDKs are retained. Policy blocks and required reboots from an interactive `build-local.cmd` show a Windows error acknowledgement with the cause and log location before the console closes.

Company-managed PCs may require Windows UAC or IT approval; these controls are not bypassed. A cancelled, blocked or failed prerequisite stops before any CycleArc build or installation. A prerequisite installer that requires a reboot reports it and stops; the next run recognizes tools already installed. Diagnostics are recorded under `artifacts/build-local`. `-NoPrerequisitePrompt`, `-SilentInstall`, CI and redirected consoles never prompt or install tools automatically. Direct `dev-run.ps1` remains a fail-fast verification gate. The shipped app is self-contained and its Setup wrapper is Native AOT; running `CycleArc-Setup.exe` never installs or probes developer SDKs, PowerShell 7, Visual Studio or Windows SDKs.

```powershell
git clone https://github.com/frozenvoice/cyclearc.git
cd cyclearc
pwsh -NoProfile -File ./dev-run.ps1 -DevelopmentOnly
```

Double-click **`build-local.cmd`** in the repository root to build the current checkout, package `CycleArc-Setup.exe`, install that package into the managed Velopack location (new installs use `%LOCALAPPDATA%\Programs\CycleArc`; existing installs keep their registered `InstallLocation`), and start the root `CycleArc.exe` launcher from that location. It runs `dev-run.ps1 -NoLaunch` in a separate process, then uses Setup.exe. It does not copy the development EXE to the managed install.

**`quickinstall.cmd`** is the personal shortcut for the same installer. It still builds Release, publishes the single-file executable, packages `CycleArc-Setup.exe`, checks that this run produced the package, and verifies the package hash in an isolated temporary directory. It skips unit tests, the UiSmoke suite, test-flavour builds and script regressions, then shows the same setup window. Cancelling or a failed build leaves the running installation alone. A successful install still checks the installed executable's SHA-256 against the build just packaged, including when the version number did not change. It is not a full validation and does not replace `build-local.cmd` or a release gate.

The running desktop is only stopped after the gate is green and this run's Setup.exe exists, and it is stopped by a verified desktop IPC request for the current user's session, never by name. A failed build therefore leaves the installed app running. On failure the window prints the stage the run actually reached from `artifacts\build-local\last-failure.txt` (`Failed at:` plus a sub-stage such as `ui-smoke-desktop-instance`, not a blanket `Stage: build`), so a failure after Setup.exe started is not reported as "the previous installation is intact", and the nonzero exit code reaches CMD. `dev-run.ps1` stdout and stderr are captured to `artifacts\build-local\dev-run.out.log` and `dev-run.err.log`; a failed gate prints a tail of those files so a UiSmoke error is visible in the same window, then ends with a short summary of the stage, the failing UiSmoke suite (`[ui-smoke] FAIL <suite>`), the child's first exception, its exit code and the stderr path. A field the logs do not show is printed as not identified rather than guessed. Successful runs print each stage's elapsed time instead of dumping those logs.

`.\dev-run.ps1` remains the development publish path. It is fail-fast: restore and **Release** compile first, then the desktop-instance process check, installer/build-local script regressions, the unit suite, remaining WPF checks, then publish, package and package verification. It then publishes the development **single-file Windows x64 `CycleArc.exe`**, without debug symbols. Development output uses `%LOCALAPPDATA%\Programs\CycleArc-dev\CycleArc.exe`; it is separate from the stable Velopack installation, whose new-install default is `%LOCALAPPDATA%\Programs\CycleArc` and whose existing location is preserved, and it is not selected by the GitHub update checker. Build staging stays in the current checkout; `-NoLaunch` does not stop or replace the installed app. Filesystem deployment can restore the previous build when replacement fails; a successful file rollback does not guarantee that a newly started app passed a health check.

Preflight reports existing desktop PIDs and executable paths. After validation, the installer stops verified CycleArc desktops in the current Windows session and checks that the single-instance lock is gone before replacing files. If a desktop is running directly from build output, preflight identifies it before cleanup; exit that instance and rerun the script.

- `-NoLaunch`: validate the staged executable without replacing the running local app.
- `-Fast`: skip the unit suite only when it has already passed for the same changes.
- CI builds and checks the self-contained single-file executable and packages both distributions plus the Velopack update assets for the stable release workflow.

For ordinary development, `dev-run.ps1 -DevelopmentOnly` reuses SDK/process preflight, restore, Release build and unit tests. Add `-TestFilter "<matching-filter>"` to run only relevant tests, or `-BuildOnly` to compile only. It never publishes, packages, installs or launches the app/UiSmoke, and does not need the packaging AOT tools. Run affected WPF checks explicitly. A local partial check is not full validation.

All three Windows workflows use only `workflow_dispatch`; push/PR work has no remote CI-completion wait. The `Windows` workflow runs the full `dev-run.ps1 -NoLaunch` gate on `windows-2022` with the existing VS2022 Native AOT tool contract. Its install/repair, shortcut-choice, managed-startup and standalone portable jobs consume `CycleArc-win-x64` from that same run, including installed/portable executable hash checks and evidence. The portable job runs on a fresh disposable profile without a CycleArc installation and checks its tray/widget and registry behavior. The managed-startup job verifies startup consent, registration, execution of the actual registered logon task command, the absence of a Run value, and opt-out and uninstall removal on a disposable profile. This tests the registered command directly; it does not establish a real logoff/logon transition. A manual run does not publish a release.

`scripts/Verify-BuildLocalEntryPoint.ps1 -ConfirmDisposableEnvironment` drives the real `build-local.cmd` entry point end to end with nothing injected: build A through the real `dev-run.ps1` gate and the real `CycleArc-Setup.exe`, build B installed over it with the same version number but different executable content, and a deliberately broken build to check that the cause and a nonzero exit code reach CMD while the running installation is left alone. It installs and replaces a real installation for the current Windows user, so run it only on a disposable Windows VM or throwaway user; the `Windows build-local entry point` workflow runs it on a discarded GitHub-hosted runner.

`scripts/Verify-InstalledUpdate.ps1` verifies the installed application end to end: it builds three test executables with different versions and hashes, installs the first with its real `Setup.exe`, updates to the second through the production update window, coordinator, updater and recovery supervisor, forces a build that fails to start so the supervisor restores and restarts the previous version, and finally removes the installation and checks the Claude cleanup and data preservation. It installs, updates and removes CycleArc for the current Windows user and cannot isolate the data root, uninstall registry entry, shortcuts, single-instance mutex or desktop IPC, so run it only on a disposable Windows VM or a throwaway user account, with `-ConfirmDisposableEnvironment`. Its update feed is a local directory read by a test-only build flavour; HTTPS enforcement and package verification are unchanged, and its Claude accounts are synthetic rather than a live subscription check.

Manual commands below require the user's explicit request for that Actions execution before dispatch/watch/rerun, including during release preparation. A delivery or publication request alone is insufficient. Without authorization or exact-SHA success evidence, report the unmet release gate and do not publish. Choose a branch containing the final target commit and record its SHA; a moving branch can dispatch a different commit, which release preflight rejects.

```powershell
# Full local validation, including publish/package; no installation
pwsh -NoProfile -File ./dev-run.ps1 -NoLaunch
# General full remote validation; choose the intended branch
gh workflow run windows.yml --repo frozenvoice/cyclearc --ref <branch>
# Inspect the selected run ID, SHA, attempt and all job results
gh run view <run-id> --repo frozenvoice/cyclearc --json databaseId,headSha,event,attempt,status,conclusion,jobs
# Additional independent manual checks, only when their entry points change
gh workflow run windows-build-local.yml --repo frozenvoice/cyclearc --ref <branch>
gh workflow run windows-e2e.yml --repo frozenvoice/cyclearc --ref <branch>
```

For installer delivery, require the full local gate and a successful full remote run for the delivered SHA. Changes to build-local/CMD/prerequisite/install entry points additionally require `windows-build-local.yml`; setup/update/recovery/removal/runtime migration changes additionally require `windows-e2e.yml`. Run both when both scopes apply. These workflows stay separate and are not automatically chained to a full run. The E2E workflow retains its default .NET 8 baseline; pass `-f baseline_ref=` only when intentionally checking current-runtime fixtures alone. Local equivalents require `-ConfirmDisposableEnvironment` on a disposable VM or throwaway user. Never perform these installations on a working profile, and keep account/update fixtures synthetic.

For a GitHub release, pass the local full gate on the final versioned changes, commit/push, then dispatch `Windows` for that SHA only after the user explicitly requests that Actions execution. Select its run ID and run `pwsh -NoProfile -File ./scripts/Release.ps1 -Version <version> -Commit <target-sha> -FullRunId <run-id> -NotesPath <notes-file> -Preflight`. After successful preflight, the same command without `-Preflight` publishes when requested. Preflight checks source metadata, remote run/commit/job/artifact state and the downloaded package without creating tags, drafts, uploads or public releases; it does not run a local build/test gate.

`-FullRunId` is required: the tool checks the exact `windows.yml` manual run, target SHA, completed success of `build`, `managed-setup-install`, `setup-shortcut-choices`, `portable-distribution` and `managed-startup`, and one exact unexpired artifact each named `CycleArc-win-x64` and `CycleArc-published-win-x64`. Original publish, full-package and portable EXEs must have identical SHA-256 and the requested FileVersion; self-contained and asset/checksum validation must pass. Failed, cancelled, skipped, missing or in-progress validation cannot authorize publication. There is no fallback to a latest successful artifact, no automatic dispatch and no automatic deployment from validation. The app's updater still consumes published GitHub Releases, not Actions artifacts.

To package both distributions locally from one validated publish directory:

```powershell
pwsh -NoProfile -File ./scripts/Package.ps1 -PublishedDir ./publish/.dev-staging -OutputDir ./publish/velopack -Version <version>
```

The full local gate already invokes packaging; this command does not substitute for validation.
The formal release command above publishes Setup and portable ZIP together, retaining the full
package, feed and checksum assets Velopack requires. The original-publish evidence EXE stays in
Actions and is never an extra public release asset.

The script downloads that commit's tested executable and distribution assets, checks their
versions and uploaded SHA-256 values, and publishes the draft only after verification.
Existing draft notes are preserved; a new release requires `-NotesPath "./release-notes/0.6.1.md"` (replace the notes path with your prepared file). Public assets and existing tag targets
are never overwritten. Publish does not start a new build, test or packaging run.

| Path | Purpose |
| --- | --- |
| `src/CycleArc` | Active WPF tray application |
| `src/CycleArc.Core` | Quota protocol, presentation logic, persistence, and retained legacy logic |
| `tests/CycleArc.Tests` | Unit and regression tests |
| `tests/CycleArc.UiSmoke` | Production WPF layout checks and documentation previews |

See [Architecture](ARCHITECTURE.md), [Validation](VALIDATION.md), and [preview generation](images/README.md) for implementation and verification details.

## Upgrading from earlier releases

Run the new `CycleArc-Setup.exe`. Existing preferences and quota-cache paths remain compatible. The former ChatGPT history reconstruction, browser companion, and WebView2 features are retired; old history data is neither read nor deleted by the active app. The old browser extension can be removed through your browser's extension manager.

Retained legacy source and tests are identified in the architecture document. The companion host and retired screens are excluded from the shipped executable.

## License

[MIT](../LICENSE). Contributions and reproducible bug reports are welcome. Please omit account credentials and conversation content from issues and attachments.
