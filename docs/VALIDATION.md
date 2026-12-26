# CycleArc validation

## Current work — Codex, Claude and Cursor

- Post-0.16.0 development checks (2026-12-26 Asia/Seoul, source recorded in `1b740e6`, based on `6313ecc`).
  - Windows, .NET SDK 10.0.401 and a 96 DPI host. `dev-run.ps1 -DevelopmentOnly` built
    Release with zero warnings or errors and passed 2,007 tests. The desktop-instance
    process checks passed. The first default UiSmoke run exposed a portable check that
    called the old private save method. It now invokes Apply and verifies both the edited
    value and preserved startup consent. After rebuilding, argument-free UiSmoke exited
    0 with `[ui-smoke] COMPLETE all default suites`.
  - Synthetic Codex and Cursor fixtures exercised selection, blocked recommendations,
    reset times, cents, missing balances, cross-period cache reads and failed refreshes.
    Simulated lock and deadline tests covered pending accounts and alert marks.
    Reviewed EN/KO light and dark WPF captures. The suite covered 152 settings checks,
    108 pace layouts and 204 credit-card states, including the 80/100/150% zoom matrix
    for pace and credits.
  - Update preparation used fake helper starts and isolated snapshots. The symbolic-link
    case was skipped for lack of privileges. A separate NTFS junction probe verified
    that cleanup kept the linked preparation and outside sentinel, then removed the
    same preparation with the junction detached. SDK, setup prerequisites, installed
    update script planning and idle comparison fixture tests passed.
  - The Native AOT wrapper built without a bundled installer engine. The single-file
    application publish contained only `CycleArc.exe` and used the 10.0.16 .NET and
    Windows Desktop runtime packs. The test-flavour native SQLite probe passed with a
    synthetic Cursor row. These are component checks. No live accounts, real Windows
    lock cycle, notification delivery, installed update, release package or remote CI
    were exercised.

- CycleArc 0.16.0 published (2026-12-26 Asia/Seoul) from `0054370a`: hosted run 51829892301 (all five jobs) and the
  `Release.ps1` preflight passed on that commit.
  - The published Setup.exe was installed over a local 0.15.0 build on one working PC: the installed file matches the
    released package, the desktop answered as 0.16.0, and Setup left the account list and settings unchanged.
    This was a Setup install, not an in-app update; a real lock and unlock, a displayed early run-out notification
    and screens with real accounts were not checked.
- CycleArc 0.16.0 release preparation (2026-12-26 Asia/Seoul): the full local gate `dev-run.ps1 -NoLaunch` passed
  (exit 0) on the release source with synthetic accounts at 125% host DPI, including all 1,921 unit tests,
  `[ui-smoke] COMPLETE all default suites`, packaging and package-verify. Only this entry was added afterwards.
  - The popup and the pictured settings tabs did not change, so the documentation previews stay those of 0.15.0.
  - The hosted `Windows` run for the released commit is selected separately by `Release.ps1 -FullRunId`.
  - Not verified locally: a real installed update, a real lock and unlock, a displayed notification, or real accounts.
- Early-end alert and widget mark, and no scheduled checks while locked (2026-12-26 Asia/Seoul), development source:
  - Change: a limit that its pace so far uses up well before the reset (at least 30% used, ending at least 10% of the
    window early) is announced once per period (**Settings → Connection**, on by default) and its countdown is orange
    with `↘` in both widgets. Scheduled checks and renewed-login checks wait while the Windows session is locked; a due
    check runs about three seconds after unlock or resume. Manual refresh is unchanged.
  - Checks: all 1,921 unit tests, `--usage-pace` (EN/KO, all themes, both widgets, height unchanged by the mark),
    `--settings-window`, and the argument-free UiSmoke, with synthetic accounts at 125% host DPI. The widget and settings
    previews were inspected in EN/KO and Dark/Light.
  - Not verified: a real lock and unlock (only the unlocked state was read from Windows), a displayed Windows
    notification, real accounts, 100% DPI on a real host, or an installed build.
- CycleArc 0.15.0 published (2026-12-26 Asia/Seoul) from `4da2fa68`: the local gate `dev-run.ps1 -NoLaunch` (exit 0)
  and hosted run 51822090043 (all five jobs) passed on that commit.
  - The published Setup.exe was installed over a local 0.15.0 build on one working PC: the installed file matches the
    released package, the desktop reported ready, and Setup left the account list and settings unchanged.
    This was a same-version Setup install, not an in-app update; screens with real accounts were not inspected.
  - `BuildLocal.Tests.ps1` no longer opens terminal windows for its stand-in installers. It passed while the desktop
    was watched for new console windows, and none appeared.
- CycleArc 0.15.0 release preparation (2026-12-24 Asia/Seoul): the full local gate
  `dev-run.ps1 -NoLaunch` passed (exit 0) on the final release source with synthetic accounts at
  125% host DPI (120 DPI): workflow/SDK/toolchain/release guards, Release compile, `--desktop-instance`,
  installer/build-local/installed-update script regressions, all 1,909 unit tests (0 failed, 0 skipped),
  `[ui-smoke] COMPLETE all default suites`, test-flavour publish, single-file publish, Velopack
  packaging and package-verify.
  - Hosted run 51509441774 at `5c3babbf` failed `settings-window` on 100% DPI (Windows Server 2022):
    General overflowed `560x536` by 2 DIP across EN/KO Dark/Light after PR #121 added the **Show usage as**
    row. Increased `SettingsWindow.Height` from `536` to `544` (+8 DIP) and refreshed `settings.png` and
    `settings-ko-dark.png`.
  - Fixed `TrayPreviewChecks` to render `tray-preview-*.png` at 192 DPI (2x) so the card fills its
    612×415 frame without transparent margins; refreshed `settings*.png`, `tray-preview-*.png`,
    the 18 `--usage-period-screenshots` detail previews and added `mini-widget-preview-ko-light.png`
    after visual inspection.
  - The hosted `Windows` run for the released commit is selected separately by `Release.ps1 -FullRunId`.
  - Not verified locally: a real installed update on a working profile, real accounts, or the opt-in native pointer modes.
- One display basis everywhere, and small rings in the mini widget (2026-12-24 Asia/Seoul), development source:
  - Change: collapsed mini-widget accounts are small rings filled like the opened one instead of solid dots.
    **Settings → General → Show usage as** switches every number, ring, bar, tooltip and alert text between
    what is left (default) and what is used. The tray icon choice is now Number or Ring. Settings is 16 px taller
    so the General tab still opens without scrolling. A Codex 100% that may be rounded is orange, not red,
    in the tray ring, as it already was in the mini widget.
  - Checked with synthetic accounts at 125% host DPI: all 1,909 unit tests; the new `--usage-basis`, which changes the
    basis in open windows and compares number, caption and fill on the widget, mini widget, popup, hover cards, pace mark,
    account window, tray card, tooltip and icon in EN/KO and Dark/Light; `--widget-mini`, `--ring-bands`, `--tray-icons`, `--tray-preview`,
    `--settings-window`, `--usage-percent`; and the argument-free UiSmoke, exit 0 to `COMPLETE`.
    Pictures of each surface in both bases were inspected. The new check found an open account window keeping
    the old numbers until the next refresh; it now follows the choice at once.
  - Not verified: an installed build, a real settings file being updated, the choice saved in a running app with real
    accounts, and a delivered Windows notification.
- What is left everywhere, and one popup toggle (2026-12-24 Asia/Seoul), development source:
  - Change: the tray number (new default, moved once by settings version 3), the tray ring, the
    native tooltips and the usage-alert text now count what is left. The tray icon, the shortcut and
    the selected account in both widgets share one toggle: a popup in view closes with one click, a covered one is raised.
    A double-click counts as one click. Settings and account management no longer disable the widget
    and popup, and options changed on the widget show in the open Settings window.
  - Checked with synthetic accounts at 125% host DPI: all 1,892 unit tests; the affected UiSmoke modes
    (`--flyout-activation`, `--usage-periods`, `--cursor-ui`, `--widget-mini`, `--widget-buttons`,
    `--widget-zoom`, `--settings-window`, `--tray-icons`, `--tray-preview`, `--ring-bands`); and the argument-free UiSmoke, exit 0 to `COMPLETE`.
    Tray icons, card and Settings text were inspected in the rendered images.
  - The run before it, on the same build, stopped in the mini widget keyboard check with
    "Tab was not handled (modifiers Shift…)". The check sends no Shift, so a real key was down; it was rerun unchanged.
  - "Covered by another app" is injected in `--flyout-activation`, because every fixture window belongs
    to the test process. Clicks there use the production handlers, not the real pointer.
  - Not verified: a real tray or widget click over another app's window, the hidden-icons panel, a
    delivered Windows notification, an installed build, and the update of a real settings file.
    The Claude connection step is still modal over account management.
- CycleArc 0.14.3 release preparation (2026-12-23 Asia/Seoul): the full local gate
  `dev-run.ps1 -NoLaunch` passed (exit 0) on the release source with synthetic accounts, 125% host DPI.
  The hosted `Windows` run for the released commit is selected separately by `Release.ps1 -FullRunId`.
  - While the Claude reset fix was checked, one of three default UiSmoke runs stopped in the widget motion check
    ("The switch left the widget faded or took the foreground"). It passed three times alone and in this gate;
    the cause was not found.
  - Real use on one PC, with a build of the fix still labelled 0.14.2: the startup check recorded a signed-out
    Claude Code and the saved server reset times stayed valid; the next live check succeeded. The screen itself
    was not inspected, and a rate limit at that moment was covered only by synthetic tests.
- CycleArc 0.14.2 release preparation (2026-12-23 Asia/Seoul): the full local gate
  `dev-run.ps1 -NoLaunch` passed (exit 0) on the release source with synthetic accounts, 125% host DPI.
  The hosted `Windows` run for the released commit is selected separately by `Release.ps1 -FullRunId`.
  - UiSmoke was also run as a DPI-unaware process (96 DPI) without animation effects. Its suites passed except
    the injected-DPI check in `--widget-motion`, which fails the same way there for the 0.14.1 source that
    passed hosted; it passes in the normal per-monitor mode. That run stopped at the failure; most later
    suites were run one by one, not every one.
  - Real use on one PC: the tray card opened above the taskbar with real accounts and no native tooltip beside it.
  - Not verified: the card for an icon in the hidden-icons panel or on another monitor, and the opt-in native pointer modes.
- CycleArc 0.14.1 release preparation (2026-12-22 Asia/Seoul): the full local gate
  `dev-run.ps1 -NoLaunch` passed (exit 0) on the release source with synthetic accounts, 125% host DPI.
  The argument-free UiSmoke also completed (exit 0) with `CYCLEARC_UISMOKE_NO_ANIMATION=1`.
  0.14.0 was never published; its changes ship in this version. The hosted `Windows` run for the
  released commit is selected separately by `Release.ps1 -FullRunId`.
  - Fixes since 0.14.0: at 125% the mini preview's reset time ran one pixel over, a click outlined
    whichever mini account had the keyboard last, and the open account had only a text tooltip.
  - Not verified: real accounts, the real pointer (`--widget-mini-native`), and a 100% host after these fixes.
- CycleArc 0.14.0 release preparation (2026-12-22 Asia/Seoul): the full local gate
  `dev-run.ps1 -NoLaunch` passed (exit 0) on the release source with synthetic accounts, 100% host DPI.
  The hosted `Windows` run for the released commit is selected separately by `Release.ps1 -FullRunId`.
  - Hosted run 50900563337 failed at `ui-reuse`: the check required a turning activity icon, but the
    failure matches Windows animation effects being off, where the widget deliberately does not turn.
    With `CYCLEARC_UISMOKE_NO_ANIMATION=1` the old check failed locally with the same message; the
    corrected one passes with the effects on and off, and the argument-free UiSmoke completes with them off.
  - Hosted run 50913032104 passed `ui-reuse` and failed at `widget-motion`: with the pointer resting on
    the test widget, its hover color broke a color comparison. Reproduced locally by placing the pointer
    there; those test windows now ignore it. The argument-free UiSmoke and `--widget-recovery-foreground`
    pass with the effects off and the pointer held at that spot. No product code changed for either failure.
- Mini widget dot preview (2026-12-22 Asia/Seoul), development source:
  - Change: resting the pointer on a dot for 0.3 s shows that account's limits and reset times above the
    pill (below it at the top of the screen). It replaces the dot's text tooltip. Every limit is listed
    with its urgency color, because the dot takes the most urgent one. A failed check says so.
  - `--widget-mini`: six account states in EN/KO Dark/Light at 80/100/150%, nothing cut, the pill and the
    selection unchanged, refreshed in place, closed by a drag, a switch and hiding.
    `--widget-mini-native`: the real pointer passing over a dot shows nothing, staying previews it clear
    of the tools without taking the foreground, and a click switches and closes it.
  - Unit suite: 1,860 passed, 0 failed. Argument-free UiSmoke, run alone: `[ui-smoke] COMPLETE`, exit 0;
    4 of 5,095 window samples touched the main monitor, at its bottom edge.
  - Not verified: real accounts, monitors with different scales, a screen reader, and the full
    `dev-run.ps1` gate.
- Mini widget button and switch fade (2026-12-22 Asia/Seoul), development source:
  - Change: a header button switches to the mini widget. The widget changes layout at once while a
    click-through picture of the old one fades out over it. With one account the product name, and in
    the compact view also the zoom buttons, make room for the other tools.
  - `--widget-motion`: both directions change size at once and crossfade, the picture stays at the old
    bounds, the settled widget is identical to a new one, the foreground window does not change, and
    hiding or switching back halfway leaves no picture. One-account headers are not cut.
    `--tray-widget` presses the button through the app and checks that the choice is saved.
    `--widget-motion-native` and `--widget-mini-native` pass with the real pointer.
  - UiSmoke now opens its windows on the monitor right of the main one (`TestDesktop`). By default the
    per-monitor checks visit only that monitor, so the main and left monitors are no longer covered
    unless `CYCLEARC_UISMOKE_ALL_MONITORS=1` is set; that mode was not run for this change.
  - Unit suite: 1,859 passed, 0 failed.
  - Argument-free UiSmoke, run alone: `[ui-smoke] COMPLETE`, exit 0. An earlier run stopped once at
    `widget-mini` with "Tab was not handled"; three repeats and the later full run passed. The cause is
    not proven; the check reads the real keyboard state, so its message now reports modifiers and focus.
  - Watching window positions during the full run, 11 of 4,425 samples still touched the main monitor
    (settings window, widget layout and single samples near its bottom edge).
  - Not verified: Windows animation effects turned off, a switch on a monitor with a different scale
    (all three here are 96 DPI), the installed app with real accounts, and the full `dev-run.ps1` gate.
- Full widget motion and layout (2026-12-22 Asia/Seoul), development source, not installed:
  - Change: the refresh icon turns and confirms, rings and bars move to a new value, selection fades,
    a ring signals an account that became more urgent, header tools are dimmed at rest, and accounts
    show the hand cursor. All movement follows the Windows animation-effects setting.
  - Fixed: at some zoom levels the last account on a row was cut by up to 2 DIP, including its
    selected border. The window was measured without the modules bound after the zoom.
  - `--widget-motion`, production windows with synthetic accounts in EN/KO and Dark/Light, full and
    compact: values seen in between, a settled widget identical to a new one pixel for pixel, no
    window movement or resize, nothing carried over to another account in the same slot, no check
    after a failed account, one signal per worsening, and the last account whole for 1/2/3/5
    accounts at 80/100/150% app zoom with injected 100/125/150/175/200% DPI.
  - `--widget-motion-native`: real pointer hover, cursor shapes, press and drag.
  - Unit suite: 1,859 passed, 0 failed.
  - The argument-free UiSmoke suite reached `[ui-smoke] COMPLETE` with exit 0 when run alone. An
    earlier run of the same build, alongside the unit suite, stopped at `flyout-activation` (the mini
    widget did not close the open popup); that check then passed four times on its own. The cause was
    not established; it depends on whether another window covers the popup.
  - `--widget-mini-native` failed five times while the desktop was in use, then passed the last three
    runs. In the one failure that was inspected, another app's window lay under the test pointer.
  - Not verified: Windows animation effects turned off, real Windows display scaling other than 100%
    (all three monitors here are 96 DPI), the installed app with real accounts, and the full
    `dev-run.ps1` gate.
- Mini widget (2026-12-21 Asia/Seoul), development source, not installed:
  - Change: `WidgetMini` (off by default) shows the floating widget as one 28 DIP pill: the selected
    account with what is left and its reset, a dot for each other account, and hover tools in a
    separate popup beside it. Settings, the widget menu and the tray menu switch it.
  - Unit suite: 1,858 passed, 0 failed.
  - Production WPF windows with synthetic accounts (`--widget-mini`): ten states in EN/KO and
    Dark/Light at 80/100/150% app zoom, uncut numbers and resets, constant width through a switch,
    corner attachment through zoom, mode and account-count changes, tool side, delayed zoom, refresh
    result, keyboard reach, live theme change, ground-only opacity and return to the full widget.
    `--settings-window`, `--tray-widget` and `--flyout-activation` cover the switch, the menus and
    opening and closing the popup from the pill.
  - Real pointer input over a synthetic widget (`--widget-mini-native`): hover delays, tool presses
    without taking the foreground, dot click, details toggle, drag, and no tools while click-through.
  - The argument-free UiSmoke suite reached `[ui-smoke] COMPLETE` with exit 0.
  - Not verified: Windows display scaling other than 100% (all three monitors here are 96 DPI; tool
    placement at 150% has a unit test only), Windows animation effects turned off, the installed app
    with real accounts, and the full `dev-run.ps1` gate.
- Cursor session expiry (2026-12-14 Asia/Seoul):
  - Diagnosis on the working profile, read only: the stored Cursor access JWT expired at
    2026-12-14 02:21, about 25 h after Cursor last wrote its database. Cursor's session logs
    showed no Cursor run 2026-11-01..11-30 while CycleArc checks succeeded daily; from
    2026-12-10 the usage-history status transitions failed about 25 h after each Cursor launch
    and recovered at the launch minute. One read-only probe with the expired token got
    `cursor.com/api/auth/me` 204 and `AuthService/GetUserMeta` 401. Only times and status codes
    were printed; no token was shown or stored.
  - Change: an expired token now yields `cursor-live-session-expired` with no request; the
    widget, popup rows and detail card keep the last values without the warning colour or
    icon ("Open Cursor to update" / "Cursor 열면 갱신"). While that state lasts, the passive
    loop compares only `state.vscdb`/`-wal` write times; on a change it reads the token's
    `exp` once and re-checks that account if it is usable. A locked read or a busy refresh
    leaves the renewal due. Nothing is written or renewed.
  - Real check (this PC): a scratch watcher using the production `ChangeStamp()` and
    `CursorSession.IsUsable` saw Cursor start at 23:47:12, a `-wal` write at 23:47:13 with the
    old token and a usable token at 23:47:24, detected at 23:47:26. The installed app was not
    changed, so the end-to-end re-check in the installed app is not yet observed.
  - Synthetic: `CursorSessionExpiryTests`, the updated `CursorUsageClientTests` case and a
    `CursorWidgetAccountModelTests` EN/KO case. An older build reading the new cache code
    rejects that cache and shows no last values until its next check (downgrade only).

- 0.13.1 release preparation (2026-12-07 Asia/Seoul)
  - The local `dev-run.ps1 -NoLaunch` gate passed in 10m 13s on the 0.13.1 versioned
    source based on `24e4d8bc`. All 2,550 unit tests passed and default WPF UiSmoke
    reached `COMPLETE` at 125% host DPI. The gate exercised the 0.13.1 package, including
    rejection of tampered updates and recovery of the previous files.
  - The release includes setup and update-recovery changes. Publication requires the
    Windows full workflow and installed-update E2E on the release commit, followed by
    package and uploaded-asset verification.

- 0.13.0 release preparation (2026-11-11 Asia/Seoul):
  - The local full `dev-run.ps1 -NoLaunch` gate passed in **7m 22s** on the final 0.13.0
    versioned source based on `2a6ccaf`: guards, Release build, desktop-instance and
    installer/script regressions, **2,509 unit tests** (zero failed/skipped),
    `[ui-smoke] COMPLETE all default suites`, publish, packaging and package-verify.
    Host DPI 100% (96 DPI).
  - Release changes since 0.12.0: the flyout usage-pace mark and line, the Claude
    per-model weekly limit rows, and Windows startup as a logon task. Version metadata is
    0.13.0 / 0.13.0.0, with English/Korean notes.
  - The user explicitly authorized the `Windows` full run and `windows-e2e.yml` for the
    release commit, because the uninstall hook changed. Publication depends on both
    succeeding for the exact SHA and on Release.ps1 artifact/hash verification.

- Windows startup as a logon task (2026-11-11 Asia/Seoul):
  - Diagnosis on the working profile, read only: the HKCU Run value was present and enabled
    under Startup apps, and Velopack/app logs showed `--autorun` launches 1-5 minutes after each
    sign-in (System event 7001 versus the stub log), last in Explorer's sequential Run order.
  - Startup is now a per-account logon-triggered scheduled task, `CycleArc Startup <SID>`,
    registered through Task Scheduler COM at the user's own rights. Run values migrate to it;
    the Run value is the fallback when the task is refused and stays when Startup apps switched
    it off; a task the user disabled is not re-enabled; opt-out and uninstall remove only this
    installation's entry. `WindowsStartupRegistrationTests` cover these decisions.
  - A non-elevated probe on this host registered, read, matched and deleted a task with the
    production definition (path with spaces and `&`); its trigger resolved to this account's
    sign-in, priority 5. The probe task was removed; the working installation was untouched.
  - Local full `dev-run.ps1 -NoLaunch` passed in **7m 01s**: **2,509 unit tests** (zero
    failed/skipped), `[ui-smoke] COMPLETE all default suites`, packaging and package-verify.
    Host DPI 100% (96 DPI).
  - Not run: the updated `--managed-startup` UiSmoke check (it installs, opts in/out and
    uninstalls and refuses non-disposable profiles; it runs in the manual `Windows` workflow),
    and a real sign-in with the new task.

- Popup usage pace, comfortable line (2026-11-10 Asia/Seoul, branch `feat/flyout-pace-ahead`):
  - After the 0.12.0+8a885c0 install, a comfortable pace showed only the ring mark, so the
    feature was hard to notice. The line under the ring now shows for every projected pace,
    including **On track · about 45% left at reset** with a green outline. Projection rules
    and thresholds are unchanged.
  - Unit tests: **2,482 passed**. `--usage-pace`: **108 layouts**, with the sentence now
    required for the ahead case too; the KO Dark ahead render was inspected.
  - Argument-free UiSmoke: `[ui-smoke] COMPLETE all default suites`, exit 0.
  - Synthetic accounts only; the installed app was not rebuilt.

- Popup usage pace (2026-11-09 Asia/Seoul, branch `feat/flyout-pace`):
  - The detail ring marks the even-pace point of the shown limit (named in the ring's
    tooltip and help text); a line under the ring appears only when the pace is tight
    (under 15% left at reset) or runs out before reset. `UsagePacePresentation` only
    projects a healthy Codex or live Claude server sample with known percentage, duration
    and future reset; Desktop history/statusLine receipts, stale/failed data, Cursor,
    unconfirmed resets and the first 10% (min 30 minutes) of a window show nothing.
    No request, storage or provider change.
  - `dotnet test tests/CycleArc.Tests/CycleArc.Tests.csproj -c Release`: **2,482 passed**
    (zero failed/skipped), including the new `UsagePacePresentationTests`.
  - `dotnet build CycleArc.sln -c Release`: succeeded; the three warnings are existing
    `UiReuseChecks.cs` nullability warnings.
  - `--usage-pace`: **108 layouts** (EN/KO × Dark/Light/System × runs-out/tight/ahead ×
    Codex/Claude × 80/100/150%) plus hidden Desktop-history and stale cases. Previews of
    the KO Dark runs-out/tight and KO Light/EN Light ahead (mark only) states were
    inspected visually.
  - Argument-free UiSmoke: `[ui-smoke] COMPLETE all default suites`, exit 0.
  - Synthetic accounts only; no live subscription, installed-app update or full
    `dev-run.ps1` gate was run. `docs/images` previews were not regenerated.

- 0.12.0 release preparation (2026-11-02 Asia/Seoul):
  - Release changes since 0.11.2 are the Cursor representative ring that follows the last
    request's documented pool, the sealed Cursor local access token, Cursor activity
    resilience to transient read failures, the elapsed Claude reset shown as unconfirmed,
    the widget Grok Bot growth and DPI-rounding fixes, and the `quickinstall.cmd` source
    entry point. Version metadata is 0.12.0 / 0.12.0.0, with English/Korean notes.
  - The local full `dev-run.ps1 -NoLaunch` gate passed in **9m 31s** on the 0.12.0 versioned
    source based on `061f546`: workflow/SDK/toolchain and release guards, restore, Release
    build, desktop-instance and installer/script regressions, **2,462 unit tests** (zero
    failed/skipped), `[ui-smoke] COMPLETE all default suites`, test-flavour build,
    self-contained publish, installer/portable packaging and package verification. Host WPF
    DPI was **125% (120 DPI)**.
  - The user explicitly authorized the `Windows` full run and `windows-build-local.yml` for
    the release commit, because `Build-Local.ps1`/`Bootstrap-BuildLocal.ps1` changed.
    `windows-e2e.yml` does not apply: setup/update/recovery/removal did not change.
    Publication depends on both succeeding for the exact SHA and on Release.ps1
    artifact/hash verification.

- Cursor sealed access token (2026-11-01 Asia/Seoul):
  - Reconnect reported `cursor-live-auth-required` while Cursor stayed signed in.
    `cursorAuth/accessToken` is now `cursor-safe-storage:v1:` plus Electron
    safeStorage ciphertext (Windows Chromium OSCrypt `v10`), not a JWT. The
    reader unwraps it in memory with the Local State DPAPI key and still does
    not read the refresh-token row or persist the JWT. A sealed value that
    cannot be unwrapped is `cursor-live-unavailable`.
  - `dotnet test tests/CycleArc.Tests/CycleArc.Tests.csproj -c Release --filter
    FullyQualifiedName~CursorAuthReaderTests`: **5 passed**.
  - On this PC the production reader unwrapped the current login to an unexpired
    JWT, and a read-only `GET /api/auth/me` identity hash matched the saved
    Cursor profile. No token, email or response body was recorded. The installed
    app was not replaced, so the running desktop still has the old reader until
    this build is started.

- Quick install entry point (2026-10-27 Asia/Seoul):
  - `quickinstall.cmd` calls `Build-Local.ps1 -QuickInstall`, which runs
    `dev-run.ps1 -NoLaunch -QuickPackage`. It is not `build-local.cmd -Fast`.
  - The quick path keeps Release restore/build, single-file publish, Velopack
    packaging, leftover-package rejection, setup approval, hash comparison and
    isolated package verification. It skips unit tests, the UiSmoke suite,
    test-flavour builds and script regressions, and says so. It does not claim
    a full validation.
  - `tests/DevRunDevelopment.Tests.ps1`, `tests/BuildLocal.Tests.ps1` and
    `tests/BootstrapBuildLocal.Tests.ps1` passed. No user installation was
    replaced and no release was published.

- Claude elapsed reset copy (2026-10-27 Asia/Seoul):
  - The `갱신 대기` label was the elapsed-observation state: the last supplied
    reset time had passed and no newer future timestamp was in the projection.
    A later OAuth or statusLine future `resets_at` already replaced it. Usage
    at 0% did not create that timestamp, and this change does not calculate one.
  - Detail now says **Next reset unconfirmed / 다음 리셋 시각 미확인**. The widget
    uses the shorter **Reset unconfirmed / 리셋 미확인** so the period bar stays.
    A reset that was never supplied stays **Reset not provided / 리셋 미제공**.
    The tooltip separates the usage receipt from the reset evidence.
  - Official status-line and usage-limit pages were rechecked on 2026-10-27.
    They do not say that 0% utilization opens the next five-hour session.
    No live Claude request or OAuth call was made; the recovery path uses
    official-schema fixtures. Codex and Cursor countdown copy is unchanged.
  - Release unit filter `ClaudeReset|CodexDeadline|CursorWidgetAccountModel`:
    **149 passed**, 0 failed. `dotnet build CycleArc.sln -c Release` succeeded.
    `--claude-reset` production WPF checks passed all **60** EN/KO × Dark/Light
    × 80/100/150% states. Host DPI was **100% (96 DPI)**; 150% here is widget
    zoom, not an OS DPI session. Argument-free UiSmoke, packaging and Actions
    were not run. No installation was replaced.

- 0.11.2 release preparation (2026-10-25 Asia/Seoul):
  - The local full `dev-run.ps1 -NoLaunch` gate passed in **7m 49s** on the final
    0.11.2 versioned source based on `43bdd74`: workflow/SDK/toolchain and release
    guards, restore, Release build, desktop-instance and installer/script regressions,
    **2,365 unit tests** (zero failed/skipped), `[ui-smoke] COMPLETE all default suites`,
    test-flavour build/publish, self-contained publish, installer/portable packaging and
    package verification. Host WPF DPI was **100% (96 DPI)**.
  - Release changes since 0.11.1 are the neutral-gray dark theme and the redesigned
    setup window. Version metadata is 0.11.2 / 0.11.2.0, with English/Korean notes.
  - The user explicitly authorized the `Windows` full run and `windows-e2e.yml` for the
    release commit, because the setup wrapper changed. Publication depends on both
    succeeding for the exact SHA and on Release.ps1 artifact/hash verification.

- Setup window dark redesign (2026-10-25 Asia/Seoul):
  - `CycleArc-Setup.exe` keeps the Native AOT Win32 wrapper and embedded Velopack engine;
    the window is now frameless and custom drawn (`SetupScene`/`SetupCanvas`/`SetupBackdrop`)
    while every button, checkbox and text line stays a real control with the previous IDs.
    Install logic only gained stage notifications for the status line.
  - Local full `dev-run.ps1 -NoLaunch` passed in **7m 48s**: guards, Release build,
    desktop-instance and installer/script regressions, **2,365 unit tests** (zero
    failed/skipped), `[ui-smoke] COMPLETE all default suites`, publish, package and
    package-verify. Host DPI **100% (96 DPI)**. The first attempt failed `release-guard`
    because an "Open log folder" button launched `explorer.exe`; the button was removed
    rather than the guard, and the failure panel shows the log path first instead.
  - The packaged `publish/.dev-velopack/CycleArc-Setup.exe` passed `--selftest` (layout
    and EN/KO text fit at 96-240 DPI); opened, it showed the confirmation page for the
    existing legacy-root installation without installing, and Cancel exited 2 with the
    running desktop and desktop shortcut state unchanged.
  - Live window flows used a locally built wrapper around a fake engine that writes only
    to a scratch `--installto` folder: confirm → progress → done (exit 0, Run cleared,
    nothing launched), and failure (exit 1, log path shown, no launch); Enter/Esc/Tab,
    WM_CLOSE and Esc ignored during install, close box disabled. These are component
    checks, not an installed-app update. 125/150/200% were checked through
    `--render-preview` images of the same drawing code, not live at those scales.
  - Not run: `Verify-SetupUi.ps1` and `Verify-InstalledUpdate.ps1` (they install for the
    current Windows user and need a disposable VM/user), Windows 10 frame/corner appearance,
    and a live multi-monitor DPI change.

- 0.11.1 release preparation (2026-10-23 Asia/Seoul):
  - The local full `dev-run.ps1 -NoLaunch` gate passed in **7m 07s** on the
    final 0.11.1 versioned source based on `d428193`: workflow/SDK/toolchain and
    release guards, restore, Release build, desktop-instance and installer/script
    regressions, **2,363 unit tests** (zero failed/skipped), argument-free UiSmoke
    through `[ui-smoke] COMPLETE all default suites`, test-flavour build/publish,
    self-contained publish, installer/portable packaging and package verification.
    Host WPF DPI was **100% (96 DPI)**. Existing UiReuseChecks nullability and
    Velopack packaging warnings remain; the gate exited 0.
  - Release changes since 0.11.0 are the migrated Claude Desktop data location
    fix, widget refresh-state preservation across recreation, and the existing
    test-only PowerShell PE fixture correction. Version metadata is 0.11.1 /
    0.11.1.0, with English/Korean patch notes.
  - Synthetic install/update checks used isolated roots; the working installation
    was not replaced. Public delivery still requires an explicitly authorized,
    successful exact-SHA Windows full run and Release.ps1 artifact/hash verification.

- Claude Desktop migrated data location (2026-10-23 Asia/Seoul):
  - Desktop **3.6556.2.0** was signed in and running with its user-data directory at
    `%LOCALAPPDATA%\Claude-Data\claude_pzs8sxrjxfjjc`. The old packaged root held
    only a migration marker, so previous discovery reported `claude-live-auth-required`.
    Credential and history readers now recognize the exact migrated root and retain
    packaged/roaming compatibility, bounded reads and the existing identity gates.
  - `dev-run.ps1 -DevelopmentOnly -TestFilter` covering
    `ClaudeDesktopCredentialReaderTests`, `ClaudeDesktopUsageReaderTests`,
    `ClaudeDesktopUsageTests`, `ClaudeLiveUsageTests`, `ClaudeLiveIntegrationTests`,
    `ClaudeIdentityBindingTests` and `ClaudeFailureConnectionTests` passed: Release
    solution build and **122 tests**, zero failed/skipped. The sandboxed attempt
    could not restore; the same command succeeded in the normal local environment.
    Three existing UiReuseChecks nullability warnings remain. No WPF behavior changed.
  - New isolated regressions read encrypted fixtures and source-timed history from
    each of the three known layouts with the other roots absent; preserve config
    bytes; reject unrelated/nested credential folders; and select the newest receipt
    for the intended organization while ignoring other organizations and folders.
  - A separate read-only real-account check using the built reader's default discovery
    found a valid Desktop credential. The existing OAuth client then verified the
    saved account binding and successfully fetched shared quota at **19:43 KST**.
    No credential/cache writes, token output, renewal, cookies or model request were
    involved. This verifies the observed compatibility path, not a public API contract.
  - No installed-app replacement, installer delivery, remote Actions or release was
    performed for this source-only fix.

- UI, usability and feature review for 0.11.0 (2026-10-22 Asia/Seoul):
  - Started from clean `main` `e0b8c83`. Presentation, local preference and tray changes only:
    no provider request, credential, cache format or identity rule changed. New settings
    (`UsageAlertNearLimitPercent`, `UsageAlertRestoredEnabled`, `GlobalHotkeyEnabled`,
    `WidgetCompact`) default to the previous behavior; the global shortcut is opt-in and uses
    RegisterHotKey, not a keyboard hook. Popup auto-hide stays off by design; only a tray click
    on a covered popup now brings it forward instead of hiding it.
  - Light-theme Accent/Danger/OK are re-themed; RingBandUiChecks asserts 4.5:1 text contrast
    (3:1 for the OK mark) on cards and ground in both themes.
  - The final local full gate `dev-run.ps1 -NoLaunch` passed on `491a816` (before the
    version-number-only bump): restore, Release build, desktop-instance, local-install,
    build-local and installed-update script regressions, all **2,355** unit tests, the
    argument-free UiSmoke run to `[ui-smoke] COMPLETE all default suites`, test-flavour
    build/publish, publish, package and package-verify. Host WPF DPI was **150% (144 DPI)**.
    The previous attempt failed in `environment-callbacks` because a theme callback could
    arrive before the tray existed; that defect was fixed before the passing run.
  - New regression coverage: tray toggle decision, unsaved-settings prompt (Stay/Save/Discard,
    Cancel, unchanged), account-removal confirmation, Codex path problems, alert threshold and
    available-again marks, account suggestion (same service, stale/unknown excluded, tie by
    reset), tray tooltip summary within 127 characters, CSV escaping and gaps, compact module
    layout, trends scale/hover/axis alignment, log retention/lock/stack, shared date format and
    12/24-hour choice, translation audit over 500+ `UiText.T` pairs, tray Accounts/Widget
    submenus in EN/KO Dark/Light, F5/Ctrl+R/Ctrl+wheel and hotkey register/conflict/release.
  - Synthetic accounts only. No real account, Actions run or installed-app update was used for
    this local evidence; affected documentation PNGs were regenerated from production views.

- Cursor widget reset countdowns (unreleased, 2026-10-14 Asia/Seoul):
  - Started from clean `f4384f2415c3c0e214d93b8a0a5da8b6119a65c3` with no open PRs;
    the other checkout and its `main` branch were preserved. This is presentation only:
    existing reported monthly/weekly deadlines use the Codex/Claude countdown formatter,
    with no new provider requests, inferred cycles, persisted fields or dependencies.
  - Matching cadence and exact original deadline share one heading. Different deadlines,
    including different seconds in the same displayed minute, or known/missing dates are
    kept independent. Missing dates stay **Reset not provided** and elapsed dates stay
    **Awaiting refresh**. Exact timestamps and existing stale/identity protection remain.
  - Release solution build passed; existing unrelated analyzer/nullability warnings remain.
    All **2,321** unit tests passed (zero failed/skipped), including **45** focused
    widget/deadline tests. New localized cases cover independent monthly/weekly times,
    ticking without a new sample, expiry and missing dates without sibling inheritance.
  - **96** synthetic production WPF Cursor previews passed EN/KO, Dark/Light,
    80/100/150% zoom, mixed/wrapped accounts, long nicknames, large monetary values,
    missing/different deadlines, imminent/elapsed resets and authentication/stale states.
    Actual layout/rebinding checks cover exact-second grouping, missing-date recovery,
    two-line to one-line recovery and in-place Cursor/other-provider transitions.
    Four affected documentation PNGs were replaced with inspected production renders.
  - The final argument-free UiSmoke run exited 0 with
    `[ui-smoke] COMPLETE all default suites`. It includes monitoring, Claude reset,
    native focus/recovery, account/zoom/layout, tray and **300** DPI/layout renders at
    injected 100/125/150/175/200% plus native windows on **3** monitors. Logged host WPF
    DPI was **100% (96 DPI)**. Fixed 232-DIP modules, 64-DIP rings and existing font sizes
    remain; normal countdowns share the existing heading row. Long localized state text
    alone may need another 14-DIP line; an independently dated monthly group needs its
    own 14-DIP heading and existing 4-DIP gap. Tests reject unnecessary extra lines,
    overlap, clipping and account/ring misalignment rather than shrinking text.
  - Runtime work is bounded local formatting and measurement of two existing header
    texts during layout; no polling, history write cadence, network or disk I/O path
    changed. No new CPU/memory benchmark, real-account probe, package/install or remote
    CI run was needed for this display change. Repository workflows are manual-only;
    the applicable local gate above is the ordinary-development procedure. The running
    installation was not replaced and no release was published.

- Claude reset continuity and build-local focus attribution (unreleased, 2026-10-13 Asia/Seoul):
  - On the unchanged source, both server→newer Desktop reproduction tests failed with
    expected future dates replaced by null. OAuth absent/null reset fields are a second
    overwrite path. The fix separates percentage arbitration from independent five-hour
    and weekly reset evidence. [Policy and alternatives](CLAUDE-RESET-CONTINUITY.md).
  - 72 new reducer/store cases plus 22 existing Claude-reset cases pass (94 reset cases).
    The earlier provider/history/alert integration checkpoint passed 242 cases. No existing
    test was removed or weakened. New cases cover actual OAuth parser omission/null,
    auth/identity/generation boundaries, clock conflicts, grants, invalidation persistence,
    corrupt primary/backup, CAS and one-minute ordinary write coalescing.
    A separate two-case pre-fix test reproduced five identical age-transition publications
    over five polls; the fix publishes once. All 176 focused reset/statusLine/failure cases pass
    without changing the existing tests, including clock rollback and immutable legacy
    snapshots. The broader gate initially found six compatibility failures and they were
    fixed in production code, not by loosening assertions.
    Final review added two pre-fix failing cases for an implausible date poisoning the
    other window's restart evidence, and four failing auth/identity recovery cases.
    The fix rejects bad receipt dates per window and persists failure-time boundaries;
    recovery/restart cannot revive old dates. Late failure and unchanged-poll disk
    checks also pass. The automated PR authentication-boundary finding is addressed.
  - Release build passes. Actual production WPF reset detail/widget checks pass all 60
    EN/KO × Dark/Light × 80/100/150% × reset-state cases; four native pairs were also
    shown. Eight previews were inspected, including an English long-label clipping issue
    corrected to the compact **prior** marker. Rings and financial/reset inventory remain.
  - Strengthened default widget recovery passes all 12 EN/KO/theme combinations on three
    local monitors, including rejection of injected transient native activation. The old
    ambient-foreground equality could attribute an external app change to widget theft;
    the user's summary alone does not identify which native condition failed there.
  - Explicit controlled foreground mode fails locally at safe acquisition: the pointer
    resolves to the Codex host HWND instead of the visible owned guard at the requested
    physical coordinate. No external click was sent. The manual Windows workflow requires
    this mode separately; its hosted result is recorded after the final gate.
    [Windows 38409972099](https://github.com/frozenvoice/cyclearc/actions/runs/38409972099)
    at `7567d7c` passed this controlled mode and all five workflow jobs. The final
    auth-boundary/cache isolation follow-up is verified in the exact-head run linked
    from PR #64, rather than treating that earlier SHA as its CI evidence.
  - No new request, model turn, credential access, redemption, release or installed-app
    replacement. Exact-binding typed reset evidence is capped at 8 KiB; ordinary writes
    are coalesced to one minute, invalidations/new dates are urgent and unchanged passive
    reads do not write. Existing settings and three provider caches retain their formats.
  - Final local `dev-run.ps1 -NoLaunch` on production source `e4f2fc7` passes all 2,318 unit cases, every default WPF
    suite (explicit COMPLETE marker), test-flavour/native dependency checks, single-file
    publication and real isolated Velopack package/update checks. The previous successful
    broad runs had 2,309/2,311 cases; the publication and final cache/auth cases were
    added after reproducing their pre-fix failures. The final gate exited 0 in 7m01.1s
    at 100% host WPF DPI. One preceding attempt failed the unchanged synthetic
    installer-hang assertion before unit/WPF execution; the same ThreadJob/native
    timeout path passed in isolation and the unchanged full gate passed on retry.
    Its transient cause is unconfirmed; no timeout or assertion was weakened.
    Installed CycleArc was never replaced or stopped.
  - One paired synthetic pilot (eight 5-second phases, five-second warmup, monitoring on)
    compares baseline `e2126f9` with source `00b9f12`. Both pass five-account isolation,
    visibility and timer assertions; both make four Claude live requests, four Codex quota
    requests, two Cursor usage requests and 25 passive ticks with 50 change events.
    Initial tray private memory is 26.75→26.92 MiB; post-refresh widget is 142.15→143.04
    MiB; after churn it is 211.66→219.72 MiB. Aggregate measured phase CPU is
    3,515.625→3,828.125 ms. This single short, instrumented WPF run establishes no
    statistical CPU/memory improvement or installed-app footprint; phase noise and
    uncollected churn allocations remain. [Paired readings](measurements/claude-reset-2026-10-13-pilot.csv).
    Disk behavior is verified by unchanged bytes/timestamps over repeated passive polls,
    bounded ordinary writes and immediate durable invalidations, rather than inferred
    from those CPU/memory readings.

- Credit, spending, observed trends and read-only reset inventory (unreleased, 2026-10-13 Asia/Seoul):
  - Verified provider fields stay distinct: raw Codex balance/change, Claude Extra usage
    spending/cap/room, Cursor personal on-demand and included-plan counters. Claude's private
    reset inventory is optional and read-only. An explicit unchanged-Desktop-client query
    returned a surface restriction; ordinary missing inventory remains unknown, not zero.
  - Account-isolated bounded history provides 24-hour/7-day/30-day observed series without
    fabricated past values. Optional widget summaries and all new financial/expiry alerts
    default off. Original timestamps, stale/failure states, identity checks, existing quota
    alerts and settings/cache data are preserved.
  - The initial full unit gate passed 2,245 tests without skips; the final notification helper
    passed its two focused tests. The final shared local `-NoLaunch -Fast` gate on executable
    source `ee6ef98` exited 0 in 4m32s, including argument-free UiSmoke with
    `[ui-smoke] COMPLETE all default suites`, Release/native contracts, single-file publish,
    Velopack packaging and real package recovery verification. The manual Windows CI runs
    all 2,246 final tests and disposable installer/repair/shortcut/portable/startup checks;
    its exact SHA, results and run link are recorded in the PR before merge.
  - Twelve new EN/KO, Dark/Light, 80/100/150% WPF cases passed. Eight production-view captures
    use synthetic data; the final host was 96 DPI, with separate injected 100–200% checks.
    No installed application or real user settings were replaced. An isolated 85-second
    history ON/OFF pilot kept provider-request counts identical and stored 5,473 bytes in
    seven files. This short pilot does not establish long-duration memory behaviour.
    See [full evidence and limitations](CREDIT-MONITOR-VALIDATION.md),
    [provider sources](CREDIT-SOURCES.md) and
    [capture hashes](measurements/credit-monitor-2026-10-13-previews.csv).

- Per-account widget refresh activity (unreleased, 2026-10-13 Asia/Seoul):
  - The production widget previously inferred refresh activity from the quota snapshot;
    only Codex published that temporary snapshot state. The shared manager now projects
    refresh participation separately for every eligible provider, including queued accounts,
    within the unchanged two-request limit. Each completion/failure/cancellation clears its
    own flag. Tracked accounts cannot be removed until their work ends.
  - Nine isolated manager regressions cover queued/executing accounts, individual completion,
    failure/cancellation, retained quota/time/warnings, automatic skips and cancelled waiters
    retaining the executing owners' slots. The coalesced-projection regression now checks
    the additional account notifications while retaining exactly two desktop projections.
  - The final Release build and all 2,163 unit tests passed without skips. The first full
    unit run exposed the old raw-event-count assertion; the corrected test verifies the
    new account activity sequence and unchanged coalesced projection count.
    Production WPF status transitions passed in EN/KO, Dark/Light and 80/100/150% zoom.
    Visual inspection confirmed blue healthy-check arcs and amber retry arcs for Claude and
    Cursor, unchanged compact bounds, and preserved quota/reset rows. Tooltips and the actual
    account button automation name include activity plus the previous warning. The 340
    temporary renders and read-only diagnostic project/output were removed after inspection.
    The final argument-free UiSmoke exited 0 with `[ui-smoke] COMPLETE all default suites`
    at host DPI 150%. Native widget layout/recovery, Pin/Hide/close/reopen, WPF keyboard/UIA,
    settings/zoom and injected 100/125/150/175/200% DPI checks passed. OS high contrast was
    off; resource-injection checks do not establish actual OS high-contrast rendering.
    Evidence is `artifacts/refresh-feedback-final-build-unit.log`,
    `artifacts/refresh-feedback-visual.log` and `artifacts/refresh-feedback-ui-full.log`.
    An earlier source's default run was intentionally stopped for review corrections;
    it is not a passing full gate. No installed-app replacement/restart, packaging, remote
    CI or release was performed.
  - Separately, authorized read-only production-client requests against the existing Cursor
    connection saw an identity endpoint HTTP 500 once, then verified identity and accepted
    the monthly summary (HTTP 200), with only the optional Grok Bot request timing out.
    The running installation subsequently retained updated monthly data with the optional
    failure. Current and previous Claude live caches both showed successful checks; the
    original brief Claude failure could not be identified from the retained diagnostics.
    No token, identity, quota value or raw HTTP body was recorded, and probes wrote no
    bindings, provider caches or settings. Provider authentication/query behavior is unchanged;
    actual server failures remain warnings rather than being hidden by the activity fix.

- Settings backup contention (unreleased, 2026-10-13 Asia/Seoul):
  - The reported build-local failure was `widget-recovery` saving its isolated settings:
    `SettingsStore.Save` / `File.Replace` returned Windows 1175 (`0x80070497`). A real
    `FileShare.Read` handle on the canonical `.bak` reproduces the same error, and the
    new backup-reader regression failed on the original implementation. The process
    responsible for the original transient lock remains unidentified.
  - Exact canonical 1175 can now select one fixed `.bak.next` recovery destination.
    Primary replacement still commits atomically after a flushed temporary write.
    The active recovery copy always contains the previous valid primary; post-commit
    normalization either moves it over `.bak` or leaves it intact with
    `BackupRotationDeferred`. Load prefers primary, then `.bak.next`, then `.bak`.
    An active recovery-slot or primary lock still propagates a save failure. The
    schema and primary/canonical paths are unchanged, with no delay/retry loop or
    growing backup collection. Older builds only know `.bak` if the primary also
    becomes damaged during deferred rotation; see [the contract](ARCHITECTURE.md#provider-and-presentation-contracts).
  - All 20 SettingsRecoveryTests passed, including exact native 1175, repeated
    locked-backup commits, immediate previous-version retention, restart/repair,
    corrupt recovery-copy fallback, primary/active-slot locks preserving all bytes,
    unusable recovery destination, pre-commit serialization failure, concurrent
    store instances, bounded files and temporary cleanup. An introduced fixture
    used unsupported zoom values; it was corrected to the existing 80–150%,
    10%-step policy without changing that policy or weakening assertions.
  - The final Release solution build and all 2,154 unit tests passed with no skips.
    The production widget-recovery fixture now retains a canonical backup reader
    through its three off/on cycles and native offscreen recovery. Its refusal and
    cleanup guards, and the pin fixture cleanup, include the new owned recovery file.
    Focused evidence: `artifacts/settings-backup-focused.log`; original failure:
    `artifacts/settings-backup-regression-before.log`.
  - The final `pwsh -NoProfile -File ./dev-run.ps1 -NoLaunch` passed with exit 0
    through `package-verify` in 10:05. Its argument-free UiSmoke reached
    `[ui-smoke] COMPLETE all default suites`, including the deliberately locked
    backup in EN/KO Dark/Light on two monitors at host WPF DPI 150%. Self-contained
    production/native-dependency checks and Velopack package component checks passed.
    Evidence: `artifacts/settings-backup-full.log`. Temporary staging/test-flavour
    outputs were removed after verification. Tests used isolated settings and
    synthetic accounts; no installed-app replacement/restart, real-account access,
    physical input, remote workflow or release was performed.

- Tray widget action (unreleased, 2026-10-12 Asia/Seoul):
  - The native tray menu now offers **Show widget / 위젯 표시** after Open CycleArc.
    It saves the enabled preference and reuses the production widget controller, preserving
    position, size, account selection and shared-refresh busy state. Closing the widget
    persists TrayOnly; showing it persists TrayAndWidget. Accountless and exiting desktops
    cannot create or revive a widget window.
  - Windows, PowerShell 7.6.5 and .NET 10.0.401: Release solution build passed with zero
    errors and three existing nullable warnings in UiReuseChecks. The focused synthetic
    `--tray-widget` check passed in EN/KO and System/Dark/Light, covering settings reload,
    repeated show, close/reopen on the same HWND, native-hide recovery, pending refresh,
    accountless/exit guards and no extra provider request or selection change. An initial
    default UiSmoke run passed with exit 0 and `[ui-smoke] COMPLETE all default suites`.
    Before integration with the widget-button change, tightening fixture cleanup was
    followed by a default run that passed the new tray suite
    but failed in the existing widget-recovery suite: SettingsStore's File.Replace threw
    `IOException: 바꿀 파일을 제거할 수 없습니다.` on re-enabling the fixture. The focused
    `--widget-recovery artifacts/previews` reproduction passed without source changes.
    A separate 1,000-operation .NET File.Replace probe, using only three isolated files
    under `.tmp`, reproduced the same error at operation 320 with HResult -2147023721
    (0x80070497 / Windows error 1175). The responsible process/filter remains unknown;
    that run was neither a demonstrated tray regression nor a final full-suite PASS. No retries,
    longer timeouts or atomic-storage changes were added. Host WPF DPI was 150%.
  - Both production native-menu captures were visually inspected. Optional widget captures
    showed partial retained visuals despite passing native lifecycle checks; that collector
    was removed from this menu-focused check rather than used as visual evidence. Existing
    widget layout/DPI suites remain in the default gate. Temporary fixture/captures were
    removed; logs remain in `artifacts/tray-widget-{build,ui,default,recovery}.log`.
  - Final integration with widget-button `main` at `a03fca4`: Release build passed with
    zero errors and six existing warnings (three xUnit1031 and three UiReuseChecks
    nullable warnings). All 11 WidgetInteractionTests passed without skips, and the
    focused EN/KO System/Dark/Light tray checks passed again. The argument-free integrated
    UiSmoke exited 0 with `[ui-smoke] COMPLETE all default suites` at host DPI 150%;
    evidence is `artifacts/tray-widget-integrated-default.log`. The earlier Windows 1175
    failure did not recur in this run; its underlying cause was not changed or resolved.
  - The sandbox's first restore exited 1 without diagnostics; the development build passed
    outside it. Verification used isolated settings and fake providers only. No installed
    app, real-account request, packaging, remote CI, installer or release was exercised.

- Widget button accessibility (unreleased, 2026-10-12 Asia/Seoul):
  - The production header buttons now expose 26×28 DIP targets instead of 22×22;
    area increases 50.4% while zoom paths remain 16×16 DIP and other glyphs remain
    12 DIP. Existing header padding/gap contains the larger targets without overlap.
    BEFORE/AFTER shown-HWND measurements match outer, header and module bounds in
    all 36 EN/KO, Dark/Light, 1/3/5-account, 80/100/150% app-zoom fixtures. At the
    host's 150% DPI, the one-account 100% widget remains 254×165.33 DIP / 381×248 px.
  - Header keyboard focus stays visible through zoom. Settings/Close and initial
    Refresh labels are localized; disabled actions reject automation. Tab reaches
    account modules and Enter/Space or UIA Invoke selects the account and opens the
    existing detail popup. Focus loss or rebinding cancels pending Space/Invoke.
    Modules remain Borders, preserving existing mouse click/drag classification.
    No provider, authentication, updater or settings schema was changed.
  - Release solution build passed with zero errors and three existing nullable
    warnings in UiReuseChecks. All 103 relevant unit tests passed, zero skipped.
    `--widget-buttons artifacts/previews` passed target-edge hit tests, unchanged
    geometry/icon size, WPF focus traversal and Enter/Space class handlers, module
    automation/rebinding and live local high-contrast resource fixtures. Injected
    100/125/150/175/200% layout checks passed; they are not physical monitor tests.
    All 982 independent zoom checks, 151 layout checks and 180 DPI/layout renders
    passed, including native placement on two monitors. A measured 0.33-DIP
    overlap at injected 150% DPI was fixed by restoring the percentage label's
    original 2-DIP gap. Header containment assertions now check actual widget bounds
    and module input overlap; horizontal order and text/icon clipping remain tested.
    Production renders were visually inspected in EN/KO Dark/Light, including focus
    and pressed contrast. Light-theme pressed icons use TextBrush on SelectionBrush.
  - Final argument-free UiSmoke on the integrated source exited 0 with
    `[ui-smoke] COMPLETE all default suites`, including Pin/Hide, account activation,
    widget recovery/restart, drag/snap, zoom, DPI, settings and status freshness checks.
  - Actual OS high contrast was **False**; a real OS high-contrast session was not
    exercised. Optional `--widget-buttons-native artifacts/previews` exited 1 at
    `Could not foreground synthetic widget for native input.` before any SendInput.
    Native click/drag/Tab delivery is therefore **unverified**, not a pass. No guard
    was weakened, and no actual-account access, install, restart or remote CI ran.
    Evidence: `artifacts/widget-buttons-{build,unit,before,after,native,default}.log`
    and the [paired measurements](measurements/widget-buttons-2026-10-12.csv).

- Portable installer-hook routing (unreleased, 2026-10-12 Asia/Seoul):
  - The 2026-10-12 build-local run showed `Unknown or incomplete CycleArc launch argument.`
    before Setup. The independent portable distribution change skipped Velopack startup in
    the package verification's `.portable` fixture, so Update.exe's obsolete/updated hooks
    reached the desktop parser. Update.exe ignores hook failures; package apply still passed.
    The actual managed installation completed and its EXE matched the published SHA-256.
  - Before the fix, the production framework entry point with `--veloapp-obsolete 0.5.9
    --quiet` exited 1 with that exact error. The new process check also rejects the original
    self-contained publish on its first installer hook (exit 1).
  - Recognized unmanaged installer hooks now delegate version validation and fast exit to
    Velopack 1.2.0 without registering managed uninstall cleanup. Ordinary portable launches
    still skip Velopack. The existing package-verify path now asserts production hook exits
    before apply, so an ignored hook failure cannot produce a false pass.
  - Windows, PowerShell 7 and .NET 10.0.401: Release solution build and **37 relevant unit
    tests passed, zero skipped**. Production process checks passed both from the loose
    framework build and a disposable `.portable` layout using the real package manifest and
    updater. Checks cover install/obsolete/updated/uninstall, legacy/case-insensitive hooks
    and malformed-version failure. Evidence: `artifacts/installer-hooks-development.log`,
    `artifacts/installer-hooks-before.log`, `artifacts/installer-hooks-process.log` and
    `artifacts/installer-hooks-portable.log`. The disposable fixture was removed.
  - The sandbox's initial restore exited 1 without diagnostic output; the same development
    check passed outside it. No installed app, real account, installer, updater or remote CI
    was run during verification. No new installer/release was delivered or installed.

- Fractional widget position preservation (unreleased, 2026-10-11 Asia/Seoul):
  - Restoring saved native pixels emitted an unconditional `Moved` event after layout.
    The desktop persists that event, so WPF's integer-pixel restoration could overwrite
    the saved fractional DIP coordinates without a user move. Restoration now stays
    silent; genuine drag, edge-anchor placement and off-screen recovery still save.
  - The production controller regression uses an explicit isolated SettingsStore and
    its real persistence callback. Initial display, three disable/enable cycles and
    environment recreation retain exact DIP/native coordinates and unrelated settings.
    A real off-screen HWND move still produces a recovery event and saves the correction.
    The old implementation fails on its first unnecessary restore notification; the
    corrected implementation passes EN/KO, Dark/Light and all three host monitors.
  - Windows PowerShell 7.6.5 and .NET 10.0.401: Release solution build and **86 relevant
    unit tests passed, zero skipped**. The final argument-free UiSmoke exited 0 at
    `[ui-smoke] COMPLETE all default suites`, including drag/edge snap, monitor recovery,
    widget zoom, DPI/layout and settings checks. Host WPF DPI was **100%**; injected
    100–200% layouts do not establish physical mixed-DPI monitor behavior. Production
    widget renders were visually inspected in both languages and Dark/Light.
  - Real-profile validation used a temporary self-contained executable from product
    commit `40623e25d3c013fe4b989ba11ae3560b35098b37`. The actual settings UI applied
    three off/on cycles: one widget HWND alternated hidden/visible, with saved position
    `(6534, 1878.4)` and native bounds `(6534, 1878)-(7678, 2110)` unchanged. The
    initial narrower startup layout had settled back to those bounds at the first off check.
  - The temporary desktop exited normally and the original managed v0.10.1 desktop
    was restored. All preference hashes except normal `UsageAlertMarks` bookkeeping,
    account-registry/binding hashes, HKCU startup command, original position and installed
    executable SHA-256 matched the pre-test baseline. Evidence:
    `artifacts/verification/widget-toggle-summary.json`. This is an unreleased source fix;
    v0.10.1 assets/tags were not replaced, and no new installer or release was delivered.

- UI update and Cursor client lifetime trimming (unreleased, 2026-10-10, Linux agent host):
  - Each refresh-state change reached the desktop twice (manager `Changed` and the
    desktop's own `StateChanged` handler), so each scheduled a full `RefreshSnapshot`.
    Both now share one pending projection (`CoalescedUpdate`), cleared before it reads
    state so a change during a projection schedules another. Synthetic manager wiring,
    one manual refresh: 2 state changes, 4 projections before, 2 after. This counts
    scheduled projections only; rendering, CPU, latency and resident memory were not measured.
  - Account management rebuilt every row per change, replacing the nickname editor.
    Rows are now kept per profile and updated in place; only a changed order moves one.
    The open popup keeps detail and reset-credit rows while their values, resolved
    theme resources, language and busy state are equal.
  - Cursor services never released the `HttpClient`-owning client the provider created.
    Removal, replacement, failed creation and shutdown now release only that owned
    client, after any in-flight live request or connection check finishes; factory-injected
    clients are never disposed. The post-request binding re-check is unchanged.
  - Local checks: 8 new unit tests (coalescing order/concurrency/failed post, refresh
    projection count; Cursor deferred release, injected client, failed creation,
    manager removal/shutdown) pass. Full unit suite on Linux: 1,985 passed, 59 failed —
    the same 59 test names fail on base `a73ee0c` (Codex/Windows-only environment).
    Desktop and UiSmoke compile with `EnableWindowsTargeting`; new `--ui-reuse` checks
    cover detail/credit row reuse, handler counts, theme/language/busy rebuilds and
    nickname text/focus/caret across usage updates, removal and repeated binds.
  - Not run (Linux host has no WPF runtime): any UiSmoke mode including the default
    full suite, visual inspection, IdleMeasure render/allocation/CPU comparisons, real
    IME composition, installed app, real accounts and remote CI.

- Deferred popup preparation test ordering (0.10.0 preparation, 2026-10-09 Asia/Seoul):
  - [Windows 37873976560](https://github.com/frozenvoice/cyclearc/actions/runs/37873976560)
    passed **2,036 unit tests** but failed the default `ui-reuse` check: the hidden popup
    still had the preceding selection. The fixture used a 150 ms `Background` timer to
    wait for production work queued at the lower `ApplicationIdle` priority.
  - A deterministic local reproducer queued 200 ms of higher-priority dispatcher work.
    The original timer-based check failed with the old selection and
    `_hiddenFlyoutSelectionBindQueued=True`; the production binding had not run yet.
    An equal-priority FIFO dispatcher barrier passed with the identical backlog.
  - Only `UiReuseChecks.cs` changed. Deferred-binding assertions now wait for that
    barrier, assert that visible updates run first and coalesced selections bind the
    latest account, and drain fixture callbacks before restoring the preceding App
    fields. Animation/frame timing checks retain their existing timed pump. The injected
    delay is absent from final source; no timeout was increased or assertion removed.
  - Focused Release compilation and final `--ui-reuse` passed. Evidence:
    `artifacts/ui-reuse-red.log`, `artifacts/ui-reuse-backlog-green.log`, and
    `artifacts/ui-reuse-final-green.log`. Product code and unit-test binaries are unchanged.
  - The following local integrated run passed `ui-reuse` but failed the existing
    widget-relayout global-foreground equality check once. That check lacked window
    identities, so the historical cause remains unconfirmed. Diagnostic-only additions
    now record foreground HWND/PID, thread-active/fixture/widget identities and widget
    activation counts before movement, after movement, after relayout and after pumping.
    The original equality assertion remains intact. Focused `--widget-layout` then passed
    **151 checks** with a stable external foreground, stable fixture thread activation
    and **zero widget activations**; this does not prove the earlier failure's cause.
    Logs: `artifacts/release-focus-failure.log` and
    `artifacts/widget-layout-focus-diagnostic.log`.

- Release setup-UI runner isolation (0.10.0 preparation, 2026-10-09 Asia/Seoul):
  - The initial release candidate `6aa572d05e85541bfd093ec1107102997ca31e3e`
    passed the local full gate: **2,036 unit tests, zero skipped**, argument-free
    UiSmoke through `[ui-smoke] COMPLETE all default suites`, and package verification.
    Actual local WPF host DPI was **100%**. The initial log-capture wrapper duplicated
    PowerShell transcript output; a minimal probe reproduced two marker lines with a
    merged-stream pipeline versus one without it. Running the official gate in its own
    PowerShell process resolved that harness failure without source changes.
  - [Windows 37871904836](https://github.com/frozenvoice/cyclearc/actions/runs/37871904836)
    passed build, managed installation/repair and shortcut choices; the installed and
    repaired executable matched the packed SHA-256. [Installed E2E 37871909940](https://github.com/frozenvoice/cyclearc/actions/runs/37871909940)
    passed the .NET 8 `0.9.1` baseline migration, failed-start recovery and removal checks.
  - [Build-local 37871907468](https://github.com/frozenvoice/cyclearc/actions/runs/37871907468)
    passed the real CMD entry point, distinct same-version A/B executable replacement,
    approval/completion interactions and preservation of build B after deliberate compile
    failure. Its later setup-UI step failed because that same runner already contained
    the managed installation, while `Verify-SetupUi.ps1` correctly requires a fresh user.
    This is a workflow isolation failure, not successful complete build-local verification.
  - The setup-UI check now runs in a separate disposable `windows-2022` job after the
    CMD job succeeds. It downloads that job's exact uploaded installer by artifact ID
    and checks the producer SHA-256 before running the unchanged guarded UI script.
    It neither rebuilds the installer nor deletes an installation to simulate a fresh user.
  - The focused workflow contract first failed against the original same-job wiring,
    then passed after isolation. Five unsafe synthetic mutations are rejected, and all
    five multiline workflow PowerShell blocks parse. Application, installer and UI-test
    runtime code are unchanged; the earlier 2,036 unit-test results remain applicable.
  - [Build-local 37873979123](https://github.com/frozenvoice/cyclearc/actions/runs/37873979123)
    subsequently passed both the real CMD job and the separate setup-UI job on
    `6aaf4a97c7c85a40958d07c43a64ba33a6dd9a2e`. The consumer matched the producer
    installer SHA-256 before validating cancellation, Run choice and desktop-shortcut repairs.

- Direct detail-header pin toggle (unreleased, 2026-10-08 Asia/Seoul):
  - Started with clean fetched `main` at `fbc8e4c2ccf02a6b357f7f2ed1d1948f8c2ea746`,
    branch `codex/flyout-direct-pin`. Removed the redundant Window options Popup,
    duplicate menu Close, menu-opening handler and three menu-only styles.
    Header groups are zoom/percentage, refresh/settings, then direct pin/Close;
    spacing separates actions without changing 440 DIP width, title, zoom percentage
    or minimum 28 DIP targets. Close remains last and hides only the popup.
  - A native WPF two-state ToggleButton exposes the real UIA Toggle pattern. An upright
    filled pin with a quiet GhostBrush surface and accent outline means pinned; an angled
    outline means unpinned. EN/KO name, tooltip and help describe the current state/action.
    Enabled vector contrast is asserted at least 3:1 from actual resolved/composited brushes,
    including checked/off, focus, pressed and fixture-local HC cases. System HC colors are
    read through a live resource; no Windows setting is changed.
  - Checked/unchecked routes mouse-class activation, Enter, Space and UIA Toggle through
    one authoritative Pinned/Topmost/PinChanged path. Existing App subscription/storage
    remains untouched. Settings restore assigns Pinned before synchronizing the control
    and emits no save. Tests retain Tab/ShiftTab traversal, disabled UIA rejection, focus,
    close/Escape/reopen, single notification, selection, position/anchors, live refresh,
    clock lifetime and widget visibility. Isolated explicit-path SettingsStore save/restart
    checks remove their fixed temporary fixture. ButtonBase hit filtering includes the
    pin vector so it cannot start header drag.
  - Release solution build passed with .NET 10.0.401: zero errors, three existing
    UiReuseChecks nullable warnings. Relevant unit tests: **86 passed, zero skipped**.
    Focused direct-pin/header, Cursor, **148** ring and **982** zoom checks passed.
    Pin and header each cover **60** separate injected DPI/zoom layouts in EN/KO,
    Dark/Light, app zoom 80/100/150%, DPI 100/125/150/175/200%. Actual shown-header
    host DPI was **150%**; the other DPIs are injected, not physical-monitor proof.
    Final argument-free default UiSmoke: **exit 0**, ending in
    `[ui-smoke] COMPLETE all default suites` on the final integrated source.
  - Initial failures are retained, not skipped. Object-valued Tag triggers compared the
    HC bool with a string; DataTrigger/MultiDataTrigger bindings corrected that defect.
    A sandbox File.Move failure in the isolated settings fixture passed under the same
    authorized elevated execution, without source/expectation changes. One initial default
    Space-release assertion failed; focused and the narrow four-stage reproducer passed.
    Its cause remains unconfirmed. Precise expected/actual pin, focus, capture, physical
    mouse and routed-key diagnostics remain, with no retry loop or timeout increase.
    Separately, reapplying zoom while collecting unpinned captures caused a one-pixel
    work-area refit; the collector now uses the actual UIA pin toggle instead.
  - [Before](images/flyout-pin-before-ko-dark.png) / [after](images/flyout-pin-after-ko-dark.png),
    [pinned](images/flyout-pin-pinned-ko-dark.png) / [unpinned](images/flyout-pin-unpinned-ko-dark.png)
    are actual synthetic-account production WPF captures. [Body comparison](measurements/flyout-pin-2026-10-08-body.csv)
    records **36/36** equal dimensions and **35/36** decoded body-region SHA-256 matches;
    the remaining KO/Dark warning capture differs only in existing ring hover background.
    [Widget comparison](measurements/flyout-pin-2026-10-08-widget.csv): **12/12** complete PNG
    hashes match. Provider/Core/App/widget/version files have no diff. Updated 31 current
    popup guide previews plus ten pin/before-after images; widget/settings/tray and dated
    menu/history images are preserved. Retired menu CLI modes fail explicitly; direct-pin
    and a narrow preceding-stage reproducer replace the default menu checks.
  - Logs: `artifacts/pin-{baseline,build,unit,focused,header,cursor,rings,zoom,prefix,ui-smoke}.log`,
    retained failure diagnostics, and comparison CSVs. No real Windows HC session, native
    SendInput, live-provider request, CI, packaging, installation or release was performed.
    Guarded native modes remain opt-in. Temporary captures are reduced to the checked-in
    images/CSVs and logs, then removed before delivery.

- Compact detail header and direct Close (unreleased, 2026-10-08 Asia/Seoul):
  - Started with clean `main` at `ded53c9cd0279e34e8856a4dab26bfb0fb4e9dac`;
    local branch `codex/flyout-header-icons`. Original production captures were taken
    before changing the header, using the same fixed three-provider synthetic accounts.
  - Removed the rendered global status/progress TextBlocks. A fixed 20×28 DIP status
    Label supplies an actual automation peer, full localized tooltip/name/help, a small
    green dot only for confirmed current usage, a warning shape that survives refresh,
    and a neutral icon for unknown/pending/local receipts. The existing refresh button
    still owns the sole spinner and its animation-clock lifecycle. Cursor's independent
    optional Grok failure keeps valid monthly usage current and its warning in detail,
    matching the existing global status contract; provider/cache policies are unchanged.
  - The permanent last header button uses the existing localized icon-button style,
    minimum 28 DIP hit target and `OnCloseClick` → `Hide()`. Shown synthetic-window
    checks retain widget visibility, selection, pin, position/anchors and active refresh;
    menu/dropdown/tooltips close, clocks stop while hidden and resume once on reopening.
    Zoom buttons, visible percentage, shortcuts and menu pin/keyboard/focus behavior remain.
  - Passed: .NET 10.0.401 Release solution build (three existing `UiReuseChecks`
    nullable warnings); **86** relevant unit tests, zero skips; focused production header
    checks in EN/KO, Dark/Light, 80/100/150% app zoom; **60** separately injected
    100/125/150/175/200% DPI layouts with exact action-bound equality; Cursor checks,
    **148** ring cases and **982** zoom checks. The final argument-free UiSmoke ran on
    the corrected integrated source: exit 0 and `[ui-smoke] COMPLETE all default suites`,
    including the existing **120** fixture-local normal/HC menu cases, clock/reuse,
    activation, edge-snap and native layout/recovery checks on two monitors.
    Header host DPI was **150%**. Other header DPIs are injected, not physical-monitor proof.
  - Initial failures were diagnosed rather than skipped: source assertions still matched
    the removed text header; injected layouts cached host-DPI measurement before injection;
    an unshown fixture was incorrectly required in the screen-reader content view; and
    Cursor's optional-warning test expected a visible Updated TextBlock. Assertions now
    inspect the real status peer and actual check timestamp. DPI is set before measurement;
    exact geometry comparison and shown-window content-view checks remain intact. No retry
    loop, timeout increase or weakened failure/metadata expectations.
  - Native direct-click mode was attempted separately and stopped **before input**:
    `Refusing native click because the foreground is not the synthetic popup.`
    Original pointer and foreground restoration were verified. Thus routed production
    Close/hit-target/state checks passed, while a native mouse click remains unverified
    on this host. Real Windows HC, live provider requests and installed-app behavior were
    not exercised. Logs: `artifacts/{build,unit,header,cursor,preview-export,ui-smoke}.log`,
    `artifacts/header-native.log`, `artifacts/header-native-restoration.txt`, and retained failure diagnostics.
  - [Before](images/flyout-header-before-ko-dark.png) /
    [after](images/flyout-header-after-ko-dark.png) and actual host
    [healthy](images/flyout-header-healthy-ko-dark.png),
    [refreshing](images/flyout-header-refreshing-ko-dark.png),
    [warning](images/flyout-header-warning-ko-dark.png) captures are production WPF.
    [Final body comparison](measurements/flyout-header-2026-10-08-body.csv): 33/36 exact
    body matches; three KO/Dark 150% captures differ only in the existing ring hover
    background, with unchanged values/layout. [Widget comparison](measurements/flyout-header-2026-10-08-widget.csv):
    12/12 whole-file SHA-256 matches. Widget sources, weekly secondary bars, quota values,
    colors, sizes and placement have no diff. Only 31 affected popup guide previews were
    refreshed; widget-only, settings and historical images remain untouched. Temporary
    capture output is removed after reducing it to these images, CSVs and logs.
  - Local modification/validation/commit only: no push, merge, CI, version/tag/release,
    packaging, reinstall or restart of the user's installation.

- Deterministic menu high-contrast tests (unreleased, 2026-10-07 Asia/Seoul):
  - Started at `8d04c32941b2ae4a29a629467f3ce4773f8c32cb`, clean working tree.
    Product code is unchanged. The old test expected app brushes while the product
    correctly resolved system HC brushes; a fixture merged-resource fallback `true`
    reproduced `Opened Popup did not resolve theme surface/border resources` without
    changing Windows settings (`artifacts/flyout-menu-hc-before.log`).
  - Synthetic menu fixtures explicitly set local `HighContrastKey=false/true`; exact
    normal/HC surface, text, border, separator, checked/disabled, highlight and focus
    assertions cover fallback true/false, true→false and theme changes. Overrides and
    fallback dictionaries are cleaned up. Opt-in native mode still observes the host.
  - UiSmoke Release build and focused `--flyout-menu` passed **120 state/layout cases**,
    EN/KO Dark/Light, app zoom 80/100/150% and injected DPI 100/125/150/200%.
    Final argument-free UiSmoke ran once on the final source: exit 0 and
    `[ui-smoke] COMPLETE all default suites` (`artifacts/flyout-menu-hc-default.log`).
    An initial DPI-focus failure is retained in `artifacts/flyout-menu-hc-focus-failure.log`;
    it was not reproduced after adding explicit focus/state diagnostics; final focused
    and default runs passed without weakening checks, adding retry logic or changing timeouts.
    Host HC was **false**, starting DPI 150%; simulated false/true both passed, but an
    actual Windows HC session remains unverified. Logs: `artifacts/flyout-menu-hc-*.log`.
    Unit/package/install gates and native input were not repeated for test-only changes;
    no CI dispatch, push, merge, version/tag/release or installed-app operation.

- Flyout window-options menu theme (unreleased, 2026-10-07 Asia/Seoul):
  - Started from clean `main` / fetched `origin/main` at `3ef21eb76887b7ff54010fe2e1c8c48cec6db6ef`
    on `codex/flyout-options-menu-theme`. Opened the production `WindowOptionsMenu` with
    synthetic account data before editing. The Popup resolved `CardBrush` / `LineBrush`,
    but both controls still used `DefaultStyle` templates: `GlyphPanel` painted
    `#3D26A0DA` / `#FF26A0DA`, and the default check used `#FF212121`.
  - Scoped ContextMenu, MenuItem and Separator templates in `FlyoutWindow.xaml` replace
    that system check panel with a small stroked vector, one themed row highlight/focus
    border and a thin themed separator. Explicit styles apply only to the two flat
    options and their separator; other WPF menus and the WinForms tray are unchanged.
    Native WPF input and the existing code-behind pin/hide handlers remain in use.
  - The new default `FlyoutOptionsMenuChecks` opens the real separate-HWND Popup and
    inspects its applied templates/brushes. Focused checks passed **96 state/layout
    cases** across EN/KO and Dark/Light: checked/unchecked, highlight, Up/Down/Enter/Escape,
    focus return, exactly one pin/unpin event, Close hiding only the Flyout, reopen,
    theme change, disabled state and high-contrast resource presentation.
    The Popup itself is rendered; a Flyout-body bitmap is not used as menu evidence.
  - Independent Popup-root DPI injection passed **100/125/150/200% × app zoom 80/100/150%**
    for each language/theme. Font size remains 13 DIP; the vector and rows scale once.
    This is simulated layout DPI, not evidence from four physical monitor settings.
    Opt-in native input passed **24 monitor/language/theme/zoom cases** on connected
    `DISPLAY1` (150%, work area 2560×1528) and `DISPLAY6` (100%, work area 1920×1032,
    negative X): actual check/Close hover, Up/Escape, pin click once, outside dismissal
    and final Close click. Each opened Popup stayed inside the right work-area edge.
  - `dev-run.ps1 -DevelopmentOnly -TestFilter
    'FullyQualifiedName~FlyoutRefreshAndLocalizationTests|FullyQualifiedName~ThemeSelectionStateTests|FullyQualifiedName~FlyoutWindowStateTests'`
    passed the Release solution build and **15 unit tests**, zero skips. The subsequent
    UiSmoke-project Release build passed after the final harness correction; three
    pre-existing CS8602 warnings remain in `UiReuseChecks`. Focused `--flyout-menu` and
    opt-in `--flyout-menu-native` both exited 0. The final argument-free
    `dotnet run --project tests/CycleArc.UiSmoke/CycleArc.UiSmoke.csproj -c Release --no-build`
    exited 0 with `[ui-smoke] COMPLETE all default suites`, including Flyout activation
    and the new menu suite; the starting host DPI was 150%. Logs use
    `artifacts/flyout-menu-*.log`. This is local UI validation, not a package/install gate
    or a remote CI success.
  - [Opened-menu before/after and input-state images](images/README.md#opened-window-options-menu)
    were visually inspected in EN/KO and Dark/Light, including unchecked, Close-hover,
    keyboard selection and representative injected DPI. Minimal Korean menu PNGs are
    retained; the temporary capture directory is removed after verification.
    No installed app was replaced, stopped or restarted, no live accounts were accessed,
    and no Windows DPI/high-contrast setting was changed. Physical 125%/200% monitors
    and an OS-enabled high-contrast session remain unverified. No packaging, installation,
    release or GitHub Actions dispatch was requested or performed.

- Build-local failure log ownership (unreleased, 2026-10-07 Asia/Seoul):
  - Starting from `37b40ded2f20f82add0ebe28df1f65f42ceb8549`, a synthetic consecutive-run
    fixture reproduced old stdout/stderr Check/Cause text after a real `Process.Start`
    failure. This is review-discovered reporting behavior, not an installed-app failure;
    the old stage was already removed by the existing production path.
  - Capture files are prepared before starting the child, with separate mutable start,
    capture ownership and exit facts. Only owned files supply tails/checks/stages; start,
    preparation, timeout and post-success failures retain their actual parent cause.
    Secondary tail/report/cleanup errors do not replace that failure or its exit state.
  - PowerShell syntax, final `BuildLocal.Tests.ps1`, and unchanged
    `BuildLocalFailure.Tests.ps1` passed. Same-location fixtures cover missing/prior logs,
    partial preparation, nonzero/empty stderr, timeout, exit-zero downstream failures and
    secondary diagnostic faults; existing flood, UTF-8/progress, CMD and acknowledgement
    coverage remains. Both stale-log and secondary-tail regressions failed before fixing.
  - `dev-run.ps1 -DevelopmentOnly -TestFilter BuildLocalScriptGuardTests` passed the
    Release build and **2 tests**, with three existing CS8602 warnings. Logs are
    `artifacts/build-local-diagnostics-*.log`, `artifacts/build-local-tail-read-before.log`
    and `artifacts/build-local-acknowledgement.log`; disposable fixtures cleaned themselves.
    Normal gate arguments/order/UI execution conditions are unchanged, so UiSmoke was not
    rerun. No packaging, real installation/app operation, performance run or Actions dispatch.

- Remove current observed usage/history (started 2026-10-06; completed 2026-10-07 Asia/Seoul):
  - Started at `173c2b526ebcdbdb5860f602be8dd1c5958fb91d` on
    `codex/remove-observed-usage`, preserving the preceding
    zoom-test and CPU-boundary corrections. Removed current popup/widget trends and
    their dedicated history recorder/store/models/worker, manager lifecycle wiring,
    account-history projections and trend-only UI strings. Current quota acquisition,
    provider identity/cache/retry, source/receipt/reset/optional-amount times, passive
    Claude history reader, alerts, selection and refresh intervals retain their contracts.
    No forecast or replacement analysis feature was added.
  - Retired `quota-observations.json`, `quota-observation-epoch.json` and their `.bak`
    files are not read, written, created or deleted. Existing files stay inert for rollback.
    Legacy ChatGPT reconstruction `UsageObservation` types and associated tests are
    separate and retained. The earlier observed-trend validation and measurements below
    remain historical evidence; [their dedicated report](OBSERVED-TRENDS.md) is marked removed.
  - Deleted seven feature-only production implementation files: `ObservedTrendView`,
    `FlyoutObservedTrend`, `QuotaSparkline`, `QuotaObservationHistory`,
    `QuotaObservationModels`, `QuotaObservationRecorder` and `QuotaObservationStore`.
    Removed their dedicated model/interface adapters and account-manager construction,
    observe/register/remove/change/stop wiring. Provider code changes remove only dead
    observation-binding properties; current quota collection and receipt semantics remain.
    Retained legacy model, ChatGPT, metering and observation-ledger files have no diff.
  - Core compilation passed with zero warnings/errors. The integrated
    `dev-run.ps1 -DevelopmentOnly` Release build and focused provider/account/quota/
    usage/flyout/widget/removal/`PhaseBoundary` filter passed **1,142 unit cases**,
    zero skips, including **13 observation-removal cases**. Release reported five
    existing warnings: two xUnit1031 and three CS8602 in `UiReuseChecks`.
    This was a filtered suite, not a full-unit-suite success.
  - Removed three feature-only unit classes: `QuotaObservationHistoryTests` (15 cases),
    `QuotaObservationStoreTests` (25) and `QuotaObservationManagerTests` (16),
    **56 cases** total. Thirteen replacement runtime-removal cases give a net decrease
    of **43** current unit cases. Provider identity, source timestamps, caches, restart,
    retry and lifecycle regressions remain; only history assertions were removed from
    shared tests. Legacy observation-ledger tests were retained.
    Removed `ObservedTrendUiChecks`' 36 language/theme/zoom/account matrix combinations
    and graph-only metric/state/geometry helpers, plus 24 graph-only Cursor layout cases.
  - Replacement production WPF checks passed **60 fixtures / 228 selections** across
    EN/KO, Dark/Light, 80/100/150%, one/three/five accounts, wrapped widgets and mixed
    providers/states. They require no trend/sparkline section, unchanged natural module
    height and outer HWND height when selection changes, correct selection and no clipping.
    The matched native geometry report contains **1,020 module rows**, captured on
    2026-10-06 around 23:55 Asia/Seoul:
    [before/after layout](measurements/observed-removal-2026-10-06-layout.csv).
    Baseline uses archived pre-removal product assemblies with the same collector and
    synthetic fixture, including the old **empty-history** graph; no observations were invented.
    Ring dimensions, fonts, current quota text and module surfaces match in all 1,020 rows.
    The measured implementation and shared collector source was committed as
    `068da233046bb9aa64ad53e6f332111ca046b204`. Checks ran before that commit, so the
    assemblies' inherited informational versions identify build-time HEAD metadata,
    not the exact compiled working-tree source. The archived baseline product source
    is unchanged between `bbc7d6a` and the starting `173c2b5`.
    [Assembly hashes and source identities](measurements/observed-removal-2026-10-06-artifacts.csv)
    distinguish both products from the shared current collector.
  - At English/Dark 100% zoom, the selected module's natural height is **143→109 DIP**.
    Native widget/popup sizes are pixels in the 96-DPI capture context:

    | Fixture | Widget before → after | Popup before → after |
    | --- | --- | --- |
    | One account | 254×199 → 254×165 | 440×589 → 440×539 |
    | Three accounts | 720×199 → 720×165 | 440×886 → 440×836 |
    | Five accounts | 1186×199 → 1186×165 | 440×1066 → 440×1016 |
    | Wrapped | 720×309 → 720×275 | 440×1066 → 440×1016 |
    | Mixed providers | 1186×199 → 1186×165 | 440×1128 → 440×1078 |

    Equal-content modules retain their height across selection; legitimate provider rows
    and warnings may still have different heights. The smaller popup/widget and upward
    content shift are intentional; quota values, rings, badges and selection treatment remain.
  - Other affected WPF checks passed: accounts (60 identity / 120 multi-account),
    Codex windows (144), display periods (108), usage credits (180), widget status,
    widget layout (151), zoom (967), Cursor summary (76), Cursor UI, ring bands (148),
    simulated widget/flyout edge snapping, UI reuse including 40-cycle stress,
    flyout activation (four scenarios) and shutdown (five fault/cancellation/timeout/
    callback/log scenarios). Logs remain under `artifacts/observed-removal/checks`.
  - **Native input gap:** optional `--edge-snap-native` failed at “flyout native + clicks
    did not reach 150%” both before removal on the archived product and after removal
    at the same stage. Cause is unknown; this is not attributed to the environment.
    Original failures remain in `before-edge-native.log` and `edge-snap-native.log`.
    Widget native checks passed within those processes, but the full hardware gesture
    check did not pass. Production code and assertions were not weakened for the failure.
    Successful native HWND-size collection above does not replace this input check.
  - Refreshed and visually inspected **44 current PNGs**: 36 affected popup/widget guide
    images and eight zoom-percentage images. EN/KO Dark/Light sheets and individual
    mixed/wrapped/expanded examples were reviewed. Exact source paths/hashes remain in
    `artifacts/observed-removal/preview-manifest.csv`; settings and historical graph/
    before-after evidence were preserved. Current guides and architecture describe the quota-only UI.
  - One short default-GC IdleMeasure run completed with zero warmup and eight five-second
    phases, producing a schema-1 report and nine summary rows including warmup. It created
    no retired quota-observation files and exported no recorder `Observation*` counters.
    Counts: Codex starts/quota 4/4, Claude live 4, Cursor usage/HTTP 2/6, Claude auth 4,
    history reads 54, passive ticks 23 and `Changed` 30. Automatic refresh/display ticks
    were zero: this short run does not verify those timers. Their settings/regression
    coverage and unchanged production intervals are separate evidence. No forced GC,
    working-set trim, GC-setting change, long measurement batch or MiB-saving claim was used.
  - Not run: current full unit/full WPF suites, remote CI, full installer/package gate,
    installed E2E or real accounts. No main merge, version bump, tag/release,
    installation or restart was performed. Optional flyout hardware input remains unverified.

- Zoom header regression and corrected CPU boundaries (2026-10-06):
  - Starting source `bbc7d6a54bc8ea8934d563600cac0e6c6074897e`. The user's
    `build-local` unit stage passed 2,076 tests and failed one static header assertion:
    the new percentage label made eight header columns while the test expected seven.
    The assertion now checks the eight-column structure and the zoom label without
    weakening title/status safeguards. Product code, version and PR #49 behavior are unchanged.
  - Split phase CPU boundaries from handle/thread inventory: inventories and the
    memory sample precede start cycles; end cycles precede the sample and inventories.
    Fake diagnostics pin the exact start/end ordering without timing assertions.
    Cycle-query/bookkeeping overhead remains nonzero. Per-thread CPU is an auxiliary
    diagnostic, not the precision-equivalent of corrected UI/process cycles.
  - Passed locally: Release build and 34 scoped unit tests, including the repaired
    header assertion and boundary-order checks; 59 deterministic measurement/parser/
    summarizer script assertions. Actual earlier twelve reports with seven phases
    produced 84 summary rows; an actual current report with nine phases produced
    nine rows. The summarizer accepts both known phase lists without weakening schema checks.
    Previous 967 WPF zoom checks and UI reuse checks on `bbc7d6a` are reused because
    product code did not change. The failed user's full 2,077-test run is not represented
    as passing; the current full unit suite and full WPF suite were not rerun.
  - Six corrected default-GC runs completed in O/F/F/O/O/F order, once each, with
    20-second warmup/eight 30-second phases, 23:06–23:33 Asia/Seoul. Optimized product
    `50484a0` and fixed `e24fe9e` (production source identical to `e83c6e2`) used the
    same corrected harness DLL hash. Its inherited `50484a0` `HarnessVersion` is build
    metadata, not the correction's source SHA. Measured harness correction source was
    later committed as `50dc143`; source HEAD stayed `bbc7d6a` during timing.
    All raw runs remain available.
    The user explicitly continued using the PC; the session was not controlled idle.
  - Corrected `widget-visible` UI cycles, M, O→F: 33.555→32.801,
    33.913→32.281, 33.422→32.732; process cycles: 842.557→739.334,
    734.481→690.608, 735.367→702.476. Active counts matched at paired boundaries;
    each run had 133 passive ticks and 280 history reads. Dispatcher queue metrics
    were mixed. **A: no repeatable UI-thread CPU regression was observed in this
    corrected synthetic session; product changes retained.** Desktop use limits
    causal attribution, and this does not exclude regressions in other conditions.
  - After-churn resident Private WS was lower in three pairs, Private Bytes mixed,
    whole-run allocation higher in three fixed runs. Pooled reopen-until-idle timing
    improved, but prebind shifts work and does not establish reduced overall work.
    Handle counts fell during each after-churn phase; the prior 50-cycle evidence is
    retained, not rerun, without claiming thread-pool ownership or a universal no-leak result.
    [Detailed results and all five CSV summaries](IDLE-MEMORY.md#corrected-cpu-boundaries-2026-10-06).
  - Not run: current full unit/full WPF suite, full installer gate, package, installed
    E2E or real accounts. No remote CI, main merge, version bump, tag/release,
    installation or restart was performed. Old burst causes, quiet-session causality,
    installed footprint, long-session retention and real-account latency remain unresolved.

- Visible window zoom percentages (2026-10-06):
  - Widget and detail headers reserve a compact muted percentage between −/+,
    showing each window's own size relative to 100%. Buttons, keyboard shortcuts,
    Ctrl 0, saved restoration and rebind keep the label and localized accessible
    description current. Fixed label dimensions retain room at fractional DPI.
  - Passed: .NET 10.0.401 Release solution build; 30 targeted zoom/account-identity unit tests;
    967 production WPF zoom checks in EN/KO, Dark/Light, 80/100/150%, 1/3/5 accounts,
    and injected 100/125/150/175/200% DPI. Inspected synthetic production captures
    including the minimum-size single-account widget and full detail popup.
    Evidence: `artifacts/zoom-percent`; eight current zoom previews in `docs/images`.
    Integrated upstream UI reuse improvements through `e24fe9e`; final Release,
    zoom checks and popup/row/avatar/tray reuse checks passed on the combined source.
  - SDK/NuGet cache access and isolated temporary-file replacement required the
    scoped checks outside the restricted sandbox. No installation, restart,
    packaging, release or remote workflow was performed.

- Manual full validation and release preparation policy (2026-10-06):
  - Removed push/PR events from `windows.yml`; all three Windows workflows are
    manual-only, with no indirect/scheduled/replacement CI. The full job body is
    identical to its previous version: VS2022/windows-2022 AOT source build,
    build-dependent packaged install/repair and shortcut choices, hashes and evidence.
    Separate build-local/E2E workflows and their disposable/synthetic boundaries are unchanged.
  - `dev-run.ps1 -DevelopmentOnly` shares SDK/process preflight, Release restore/build
    and unit tests, with explicit `-TestFilter` or `-BuildOnly`. It does not publish,
    package, install or launch the app/UiSmoke. Default and `-NoLaunch` full stages remain;
    build-local/CMD/environment preparation and user installation preservation are unchanged.
  - Release tooling requires `-FullRunId`: exact workflow_dispatch/SHA/repository/attempt,
    successful required jobs, unique live artifact identity and creation during that build.
    It rechecks identity after download and before public visibility; package/version/checksum
    and uploaded digest checks remain. Validation does not create a release.
  - Passed: all three YAML parses and parsed job/artifact graph; changed PowerShell parses;
    workflow, development-boundary/fail-fast and release-selection synthetic regressions;
    `git diff --check`. The real `-DevelopmentOnly` Release build passed with zero errors
    and two existing xUnit1031 warnings; **19/19** relevant script/install-path unit checks
    passed, zero skips, in `TestResults/manual-ci-policy-integrated`. Restricted restore initially
    failed; the same scoped command passed with SDK/NuGet cache access. This is partial
    local validation, not a full-gate success. Before push, integrated new upstream prerequisite
    and desktop-handoff commits through `25fa0dd`; retained all four newly added full-mode
    script regressions and rechecked the changed synthetic adapters plus the affected local gate.
  - Read-only GitHub checks: main branch protection returned `Branch not protected` (404),
    repository rulesets and effective main rules both returned empty lists. No required
    check needed adjustment and no protection was changed.
  - Not run by request: remote workflow dispatch/rerun/wait, local full publish/package gate,
    real installation/update/removal E2E, and release preflight against a real manual artifact.
    No product version, tag or release was created; real artifact/API end-to-end validation
    remains for an explicitly requested future full run and release preflight.

- Approved local-install desktop handoff (2026-10-06):
  - The actual `build-local-20261006-130156.log` shows official SDK `10.0.401`
    installation and the complete local gate succeeding, followed by managed
    `0.10.0` installation with matching SHA-256. Its desktop-status response was
    nevertheless PID `41396`, version `0.6.6+b129c51`, under `CycleArc-dev`.
    The interactive tail incorrectly accepted that existing development instance
    as the newly installed build running.
  - `321eab3` moved default desktop shutdown into `-SilentInstall` on 2026-09-19
    to preserve the app until installer approval, assuming the installer would
    stop it afterward. Velopack stops processes in its managed root; the separate
    development root sharing desktop IPC was omitted from that path.
  - Source-build interactive Setup now reports approved desktop preparation and
    waits for a fresh, bounded acknowledgement from its parent. The parent reuses
    verified desktop IPC shutdown and atomically publishes success or failure;
    only success permits the installation engine to start. Cancellation, failed
    shutdown and missing/invalid/timed-out acknowledgement do not start the engine.
    Direct Setup launches without this source-build boundary retain their existing
    behavior. The acknowledgement environment is consumed before child launch.
  - Both build-local running-status paths now verify responder path, full build
    version and installed hash. Run unchecked retains its no-launch behavior.
    Focused PowerShell fixtures reject old-development and stale-version responses,
    accept the managed response and preserve Run unchecked. A real fake child
    verifies approval-before-shutdown and ACK-before-engine ordering, cancellation
    and failed shutdown without stopping or installing a real app.
  - Four deterministic ACK tests cover direct launch, ordered readiness,
    cancellation/failure/read errors/timeouts and exact bounded file tokens.
    Native AOT Setup Release compilation passed without warnings/errors.
  - Final `pwsh -NoProfile -File ./dev-run.ps1 -NoLaunch` passed in 7m54s,
    including all 2,068 unit tests, desktop-instance and full WPF checks,
    installer/build-local regressions, test-flavour and single-file development
    publishes, packaging and isolated package apply/rollback verification.
    The source dependency guard initially rejected the tool name in an error
    string; the string was corrected, the unchanged guard passed, and the full
    gate then passed on the final code.
    No working-profile installation/update/removal experiment was performed.

- SDK prerequisite signature and failure visibility repair (2026-10-06):
  - Actual interactive executions stopped before installer launch in Authenticode
    validation (`artifacts/build-local/build-local-20261006-110811.log`). The
    downloaded official SDK `10.0.401` matches its release metadata SHA-512.
    Windows PowerShell 5.1, PowerShell 7.6.5 and Store PowerShell 7.6.6 each report
    `Valid`, with signer subject
    `CN=.NET, O=Microsoft Corporation, L=Redmond, S=Washington, C=US`.
    The former common-name-only policy incorrectly rejected this Microsoft signer.
  - The SDK caller now opts into this exact subject and `.NET` simple name while
    still requiring a valid Windows signature. This subject is documented in
    [Microsoft's signing guidance](https://github.com/dotnet/arcade/blob/main/Documentation/Signing.md#9-certificate-subjects).
    PowerShell and Visual Studio caller policy, official HTTPS/SHA-512 checks,
    mandatory re-probe and side-by-side installation remain unchanged.
  - Focused SDK tests pass on PowerShell 7 and Windows PowerShell 5.1, including
    the production default signature adapter, installation/re-probe ordering and
    no process launch for an untrusted `.NET` signer. Shared signature tests pass
    on PowerShell 7, rejecting other publishers, misleading organization fields,
    unexpected subject variants and invalid signatures. That shared test script
    requires PowerShell 7 and cannot run on 5.1; the SDK test and actual signed-file
    probes cover the changed path on 5.1. All three installed PowerShell hosts
    accept the real file through the fixed SDK-specific policy and its unchanged
    default policy continues to reject it for other prerequisite tools.
  - The CMD wrapper preserves failure exit codes and uses a native acknowledgement
    only for typed `PolicyBlocked` or `RebootRequired` prerequisite outcomes.
    Generic signature failures and cancellation remain input-free. CI, redirected
    consoles, manual mode and suppression switches never show the acknowledgement;
    explicit switch values are retained by the acknowledgement suppression guard.
    Focused visibility tests pass on both PowerShell hosts. Real CMD forwarding
    fixtures with fake build/presenter boundaries exercise the `pwsh` route;
    the existing PS5.1 `-File` handoff still requires bare switch arguments and
    cannot accept explicit Boolean switch values. BuildLocal and bootstrap record
    typed status plus the existing
    cause/log paths before any app build, shutdown or installation.
  - Final `dev-run.ps1 -NoLaunch -Fast` passed in 5m04.0s, including script
    regressions, Release/desktop-instance/full WPF checks, single-file production
    publish, Native AOT setup packaging and package/update component checks.
    Evidence: `artifacts/sdk-publisher-final-gate.log`. It uses the isolated
    official SDK `10.0.401`; unchanged C# unit-test sources reuse the 2,064 tests
    already passed by the preceding main Windows CI at `4353e87`.
  - Actual developer-tool installation/UAC and destructive installed-app testing
    have not been performed; the system SDK and running CycleArc remain unchanged.

- Automatic source-build prerequisite preparation (2026-10-06, local only):
  - Started from merged `fb3f017` on `codex/automatic-build-prerequisites`.
    Direct interactive `build-local.cmd` now prepares missing/repair-required
    official prerequisites without a CycleArc selection menu, reprobes after each
    tool and continues the same build invocation. No version/global.json change.
    CI, redirected/noninteractive consoles, `-NoPrerequisitePrompt` and
    `-SilentInstall` retain their automatic-install prohibition.
  - `-ManualPrerequisites` prints state and official instructions only. Both
    PowerShell entry points avoid console input during prerequisite outcomes and
    probe failures; cancellation, policy/reboot outcomes and failed probes stop
    before building, stopping or replacing the existing app. A pending reboot is
    detected before starting another installer. SDK progress reflects download,
    verified publisher, installation and actual post-install probe boundaries.
  - Focused coordinator, SDK and bootstrap tests pass in PowerShell 7 and Windows
    PowerShell 5.1 using fake installers. Coverage includes SDK8-only, SDK plus C++
    missing, repair-required, ready/zero-installer, ordered probes, UAC cancellation,
    policy/signature/hash/reboot failures, unsuccessful detection after exit 0,
    CI and explicit suppression, and manual option forwarding. BuildLocal fixtures
    exercise the real coordinator through the real build entry and production CLI
    tail, including input-attempt detection and nonzero failure exit codes.
  - Actual redirected `cmd /c build-local.cmd -ManualPrerequisites` reports system
    SDK `8.0.424`, selected `none`, shows official guidance and exits 0 without
    building, installing tools or waiting for input. Evidence:
    `artifacts/automatic-prerequisites-manual-cmd.log`.
    Actual Windows PowerShell bootstrap manual execution also displays the guidance
    and exits 0. Bootstrap streams child progress without mixing stdout into its
    numeric result; a real fake child printing progress and exiting 7 verifies both
    properties in PowerShell 7 and 5.1.
  - `dev-run.ps1 -NoLaunch -Fast` passed in 4m44.4s after the closing-input fix,
    including script, WPF, publish, Native AOT package and package/update component
    checks (`artifacts/automatic-prerequisites-final-gate.log`). It uses the isolated
    official SDK `10.0.401` and reuses the unchanged 2,064 C# unit tests from the
    preceding prerequisite change. The final stdout bridge then passed focused
    bootstrap tests on both PowerShell hosts and actual manual execution.
  - The full gate attempted again on final code stopped at desktop-instance smoke
    after 15.5s (`artifacts/automatic-prerequisites-confirmed-gate.log`). The existing
    `DesktopInstanceProcessChecks.ReadReports` uses `File.ReadLines` with an
    incompatible sharing mode; its repeated reads can exhaust the child's bounded
    shutdown-report append retries, yielding IOException and child exit 6.
    The standalone `--desktop-instance` reproduction passed
    (`artifacts/automatic-prerequisites-desktop-repro.log`). That initial prerequisite
    commit left the unrelated race unchanged; this records a failed gate attempt.
    During the subsequently requested push/merge delivery, the smoke reader was
    changed to the existing `ChildReportFile.ReadCompleteLines` helper, releasing a
    read/write-shared handle before JSON parsing and excluding incomplete records.
    Append retry limits and wait timeouts remain unchanged. Production app code and
    C# unit-test sources remain unchanged. UiSmoke Release build, seven existing
    `ChildReportFileTests` and the desktop-instance smoke check passed after repair.
    A subsequent full-gate attempt reached WPF recovery but an external Windows
    Terminal replaced Explorer as foreground during the focus assertion, while
    fixture activation counts and its thread-active window were unchanged
    (`artifacts/automatic-prerequisites-delivery-gate.log`). Standalone widget
    recovery then passed all EN/KO Dark/Light cases on both monitors
    (`artifacts/automatic-prerequisites-widget-repro.log`); its assertion and timeout
    were not changed. The next gate runs without additional console launches during
    the UI checks.
    Final `dev-run.ps1 -NoLaunch -Fast` passed in 4m41.9s on the repaired source,
    including the full WPF suite, test-flavour build/publish, production single-file
    publish, Native AOT Setup packaging and package/update component checks
    (`artifacts/automatic-prerequisites-push-gate.log`). The unchanged 2,064 C# unit
    tests are reused; the seven report-helper tests also passed during this delivery.
  - No real developer-tool installation/UAC/policy/reboot experiment was performed.
    System SDKs and the existing CycleArc installation remain unchanged. No disposable
    Windows VM/user is available for destructive installed-update verification.
    At initial validation, no push, merge, release or additional remote run was performed.

- Unified source-build prerequisites (2026-10-06, local only):
  - Started from clean `97ea95c`, confirmed equal to remote `main` with read-only
    `git ls-remote`. `global.json` and target frameworks remain unchanged.
  - Actual host inventory contains only SDK `8.0.424`; the new checkout probe reports
    stable SDK `>= 10.0.100` required, Selected `none`, Installed `8.0.424`, without
    dumping the resolver's multiline error into the selected version. Official
    release metadata was read successfully using Windows PowerShell 5.1.
  - Focused SDK, outer bootstrap and coordinator regressions passed in PowerShell 7
    and Windows PowerShell 5.1. Tests inject metadata, download, signature, process,
    discovery and interaction boundaries: no real prerequisite installer is launched.
    They cover stable/preview/incompatible/coexisting SDK selection, one approval,
    missing-only installation order, post-install reprobes, off-PATH handoff, failures,
    cancellation, policy/reboot outcomes, recursion and noninteractive suppression.
    CMD also checks the actual stable PowerShell version: a legacy/preview host on
    PATH routes through the Windows PowerShell bootstrap rather than the PS7-only gate.
    Existing BuildLocal and VS prerequisite regressions passed; approved VS repair
    can add missing components afterward without another prompt or duplicate instance.
  - Release dependency/source guards inspect native PE imports and delay imports,
    CLR/host exports, the app bundle's runtimeconfig/deps and runtime payloads, and
    packaged app SHA-256. The vendor Velopack engine is legitimately x86; only its
    embedded-engine check permits that, while the public wrapper and app stay x64.
    Existing release guards passed. These component checks preserve the existing
    managed-setup-install/disposable installed-update checks.
  - System SDKs and the existing CycleArc installation were left unchanged. The
    full build gate uses an isolated official SDK `10.0.401` ZIP under `.tmp/build-sdk`,
    with its official SHA-512 checked, via process-local `DOTNET_ROOT_X64`,
    `DOTNET_ROOT` and PATH. Initial full gate passed all 2,064 unit tests with zero
    skips in 7m25.4s. Final gate uses `-Fast` only to reuse those unchanged unit tests
    after the CMD version-routing correction. Evidence:
    `artifacts/build-prerequisites-full-gate-first.log` and
    `artifacts/build-prerequisites-full-gate.log`.
    Final `dev-run.ps1 -NoLaunch -Fast` passed in 4m32.9s, including all script
    regressions, WPF checks, test-flavour compile/publish and receiver/native dependency
    checks, fresh single-file production publish, Native AOT Setup packaging and
    isolated portable package/update recovery. This is component evidence, not a
    real per-user managed installation/update on a disposable Windows profile.
  - Not verified: actual developer-tool installation/UAC/company-policy/reboot behavior
    or installation/execution on a clean Windows user/VM without SDKs and VS. This is
    a working user profile, with no disposable VM/user supplied for destructive
    `Verify-InstalledUpdate.ps1`; no remote run or publication was requested.

- Observed quota history and window controls (2026-10-05):
  - Started from clean `684f20e` / `origin/main`. Window cleanup is `ff2ed7a`;
    actual-observation history and its tests are `31beeba`, with option-cache
    optimization and its regression checks in `65007be`. Existing provider
    snapshots feed isolated, bounded local history. Graphs retain actual source
    and receipt timestamps, separate units/windows and gaps, and add no forecasts,
    account switching, remote requests or polling timer.
  - All **2,064 unit tests passed**, with zero skips. Final executable verification
    completed `dev-run.ps1 -NoLaunch -Fast` in **3m49s**, reusing that unchanged unit
    suite. Full production WPF, desktop IPC, installer/script guards, test-flavour
    build/publish, native SQLite and built/published receiver checks, single-file
    production publish, Velopack packaging and portable recovery all passed.
    Evidence: `artifacts/observed-trends/full-gate.log` and `test-results-final`.
  - Verification corrected asynchronous fixture teardown and old widget-height
    assumptions: manager tests await their recorder before deleting isolated roots;
    original 192/150/112-DIP summary-body limits remain, with the added graph measured
    independently. The mixed-height fixture retains a short first row and reaches
    the taller selected last row. Focused and full checks cover 36 new graph
    combinations, 100 Cursor layouts, 151 layout cases, 771 zoom checks and 180 DPI
    cases, alongside the existing provider/state/theme/interaction suite. Another
    33 related unit tests and the four strict native popup scenarios passed after
    caching account and metric option sources; the compact graph skips unused
    picker work. Normal-desktop verification resolved the focused sandbox desktop's
    inability to activate windows without changing production activation behavior.
  - Captured actual production WPF with synthetic profiles before and after the
    change, inspected both languages/themes and populated/empty/remaining-amount
    views, and updated the 38 affected current guide images. Eight additional
    comparison/detail images are linked from [the evidence report](OBSERVED-TRENDS.md).
    Real accounts, installed-app data, credentials and user caches were not used.
  - The report also records repeated default-GC CPU/memory measurements using the
    same five-account isolated fixture and preserved baseline executable. All three
    final trials completed (10m14s); 15/18 phase pairs are comparable, with final-tray
    request-boundary mismatches excluded. Initial-tray medians are CPU 0.729→0.365%
    of one core and Private Bytes 28.371→29.160 MiB. UI-state Private Bytes still
    rises about 11–14 MiB; widget CPU paired delta remains +3.021 pp [−2.136,+3.177].
    Caching reduces avoidable picker work, but these runs do not establish zero
    overhead or universal UI/memory improvement. The final gate's cached NU1900
    warnings were followed by a warning-free forced restore with auditing enabled.
    These short runs do not establish real-account compatibility, long-session retention
    or installed-app update/recovery/removal; installed E2E requires a disposable
    Windows environment and was not run on the working user profile.
  - The first PR CI at `583ed4a` passed 2,063 unit tests but found one additional
    Claude fixture deleting its root before a history write finished. The follow-up
    owns/awaits managers in that fixture and the history-restart fixture, and drains
    the flyout fixture before deletion. Focused checks passed 9 Claude tests, 16
    observation-manager tests and 4 native popup scenarios. Only test lifetimes
    changed; production WPF/package and measurement evidence remain applicable.
    The freshly built complete unit suite then passed **2,064/2,064**, zero skipped,
    in **1m29s**; evidence is in `artifacts/observed-trends/test-results-ci-fix` and
    `ci-fix/full-unit.log`. The failed SHA was not retried unchanged.

- UI reuse residual questions (2026-10-06):
  - Fact: measured reopen latency improved and the 50-cycle handle counts plateaued;
    no sustained handle growth was observed in that window. Reopen after a hidden
    selection change now has a coalesced prebind at WPF Dispatcher `ApplicationIdle`;
    a hidden widget stops its activity rotation. Prebind shifts bind/layout work to
    before opening, so it does not establish reduced overall work or allocations.
  - Previous cycle measurements included start-side boundary inventory work. UI versus
    worker CPU attribution in the historical runs remains unverified. Three alternating
    corrected pairs are recorded above; their limited conclusion does not repair old data.
    Per-thread CPU snapshots include enumeration/query overhead and are auxiliary
    diagnostics; corrected `QueryThreadCycleTime` deltas are the primary UI CPU evidence.
  - Inference: transient worker/runtime activity may explain the extra handle types;
    their thread-pool ownership was not established. The two fixed-run bursts may
    involve environmental interaction, but their source is unresolved. Both runs remain
    in the results. Tooltip/UI Automation causation is a hypothesis, not a finding.
  - Earlier reuse mechanisms remain enabled. Residual after-churn Private WS was lower
    in all three pairs (-4.69 / -2.11 / -7.63 MiB), while Private Bytes changes were
    -11.98 / +18.22 / +14.49 MiB and whole-run allocations were 54.37→63.44,
    58.34→56.88, 56.13→58.92 MiB. Preservation of every memory metric is not established.
    [Results](IDLE-MEMORY.md#residual-performance-questions-2026-10-06).
  - Local checks on `e83c6e2`: `dev-run.ps1 -DevelopmentOnly` 2,077/2,077; full default
    UiSmoke exit 0 on the second run (the first failed once in widget recovery when the
    foreground window changed to another app; `--widget-recovery` then passed twice).
    New `--ui-reuse` checks: clock reuse/stop/resume, idle selection bind and a 40-cycle
    reopen/switch stress; mutations removing the visibility condition or the idle bind
    were each caught. 767/805 previews identical, the rest differ only in clock digits.
  - Not run: full `-NoLaunch` gate, packaging/install, `--desktop-instance`, installed-app
    or real-account measurement. Historical checks above belong to `e83c6e2`; corrected
    harness checks/results are recorded separately above. Installed footprint, long-session retention
    and real-account latency remain unresolved.

- UI reuse memory change (2026-10-06):
  - Hidden popup no longer rebuilt on snapshot changes (bound before `Show()`, and
    while hidden only for removed, other-email or newly protected accounts); account
    rows, avatars and the tray icon reused for identical output; Claude history read
    copy removed; finished spinner clocks stopped.
    [Results](IDLE-MEMORY.md#ui-reuse-change-2026-10-06).
  - Local checks on `2e04f57`: `dev-run.ps1 -DevelopmentOnly` 2,077/2,077 unit tests;
    full default UiSmoke exit 0 including the new `--ui-reuse` check (EN/KO x
    Dark/Light). Mutations that rebound hidden popups, dropped the withdrawn-account
    rule or detached clocks without stopping them were each caught. 499/501 previews
    pixel-identical before/after; two differed only in wall-clock digits.
  - Not run: full `-NoLaunch` gate, publish/package/install, `--desktop-instance`
    (startup and IPC untouched), installed-app or real-account measurement.

- Isolated Windows idle measurements (2026-10-05):
  - Started from clean `b318ca6c376e1b2ec2e8ffb3a9c81d3bbf9e9ab8`, matching
    `origin/main` in `frozenvoice/cyclearc`. Added a dedicated self-contained WPF
    harness, five synthetic accounts, per-process native/managed/CPU/UI sampling,
    rotated GC comparisons and saved-report analysis. No production source or GC
    setting changed. [Method, results, identities and limits](IDLE-MEMORY.md).
  - Kept the installed 0.6.1 / packaged .NET 8.0.30 executable separate from stale
    local 0.10.0 + `f908dd8` files and freshly measured 0.10.0 + `b75a289` assemblies.
    All measured children actually loaded .NET 10.0.12 x64 workstation GC. Before/after
    artifact fingerprints matched. No installed-app control, real account/history,
    credentials, external provider requests or memory dumps were used.
  - One 40m39.35s formal Windows batch completed all 12 processes: default GC,
    ConserveMemory 5 and 7, and concurrent GC off, three trials each. Each used
    20 seconds warmup and six 30-second phases. The fixture selected a supported
    one-minute automatic refresh cadence (production defaults to five minutes),
    with real two-second passive/visibility and one-minute display timers.
  - Default initial-tray medians were WS 91.99 MiB, private WS 22.23 MiB,
    Private Bytes 27.97 MiB and one-core CPU 0.417%. After displaying views and
    refreshing, final-tray Private Bytes was 172.14 MiB. These are source-harness
    observations including instrumentation, not installed-app footprint claims.
  - Conserve 5 saved 25.73 / 21.76 / 16.65 MiB (14.82% / 12.67% / 9.58%) in
    the three comparable post-refresh-widget pairs. Initial-idle changes were
    below 0.6 MiB for every setting. Conserve 5 increased cumulative GC pause in
    both comparable whole-run pairs by 2.023 / 4.866 ms; other settings and CPU/UI
    responses were inconsistent. The declared cross-state/repeat threshold was
    not met, so production defaults and background GC remain unchanged.
  - All 12 passed latest passive data/original timestamps, five-account isolation,
    provider refresh, visibility and timer assertions. Explicit refresh request
    deltas matched in all 12. Default trial 3 ended with two automatic ticks,
    versus three elsewhere, so final-tray and whole-run comparisons for that
    trial are ineligible. All raw observations remain: 60/63 eligible phase pairs
    including warmup, 6/9 eligible whole-run pairs. Timer scheduling differs;
    no CPU/allocation improvement or specific GC cause is inferred from it.
  - All 84 native inventories completed; native samples obtained private WS,
    handles and GUI counts without fallback/error. Mapping categories and
    private-minus-GC commit estimates do not establish native heap ownership.
    Startup, pauses, allocations, resources, UI proxies, counters and individual
    trials are preserved in the linked report's CSV/JSON evidence.
  - The integrated local gate passed once on executable commit
    `b75a289f9da7562d52504577b5651dad4806553d`, exit 0, in 7m03.4s, using
    `MSBUILDDISABLENODEREUSE=1` and `DOTNET_CLI_USE_MSBUILD_SERVER=0`:
    `pwsh -NoProfile -File ./dev-run.ps1 -NoLaunch
    -TestResultsDirectory artifacts/idle-memory/test-results
    -PreviewDirectory artifacts/idle-memory/validation-previews`.
    All 2,008 unit tests passed without skips, along with full WPF, desktop IPC,
    installer/build-local regressions, installed-update planning guards,
    test-flavour compile/publish, native SQLite synthetic probe, built/published
    receiver, single-file production publish, Velopack full-package verification
    and portable rollback/recovery component checks. Log:
    `artifacts/idle-memory/integrated-gate.log`.
  - Saved-report analysis correction `57379151a9cbb30fe8cc0d31810c338dfb434f17`
    passed parser/focused checks for exact unequal-work exclusions, eligible-only
    aggregate counts/means, CSV counters and 42 absent GC snapshots kept null.
    No broad rebuild was repeated for analysis/documentation changes. Ordinary
    installed startup, real-network latency, physical display presentation,
    native heap ownership and long-session retention remain unmeasured. Actual
    installed update/removal was not run on the user's working Windows profile.

- Zoom controls and measured Claude passive parsing (2026-10-05):
  - Started from clean `main` / `9e641a20c62cc376173942c9665b5ccd5b391e89`,
    matching `origin/main` in `frozenvoice/cyclearc`. Source remains 0.10.0 / .NET 10;
    the published stable release checked on this date remains 0.9.1.
  - The widget and detail header now draw vector magnifiers with minus/plus signs
    inside the lens. Button size, handlers, EN/KO tooltips and AutomationName, keyboard
    shortcuts, independent 80–150% zoom and persisted settings remain unchanged.
    `--widget-zoom` passed 771 checks, retaining the existing interaction/persistence
    cases and adding 240 icon cases across EN/KO, Dark/Light, 80/100/150% zoom and
    injected 100/125/150/175/200% DPI. Ink bounds and rendered lens/handle/signs are
    checked; representative header crops were visually inspected. Injected DPI does
    not establish physical multi-monitor behavior at every scale.
  - Re-exported production views with isolated synthetic profiles: usage-period
    details (18), base views (36), settings (127 checks and 24 tab/size captures),
    Cursor EN/KO Dark/Light, and ring bands (148 checks). Visually inspected and
    replaced exactly 38 affected guide PNGs; local image/link targets resolve.
    The new source version and published version are explicitly separated. Dated
    feature evidence, historical comparisons, native edge-placement captures and
    unrelated management/connection/update/tray previews were preserved.
    Missing credit cards remain visible; zero, unknown and failure presentation
    follows the existing rules. Export commands and the exact selection are in the
    [image guide](images/README.md).
  - Before optimization, the opt-in synthetic harness measured the reader and complete
    `ClaudeQuotaService.RefreshAsync` passive path with 1/5 accounts and 1/64/512
    samples per account. Each scenario used 12 warmup ticks and five trials; the
    retained baseline, optimized build and retained baseline repeat (A1/B/A2) each
    passed all 120 trial rows. Fixture writes/assertions are excluded; Stopwatch and
    process-wide allocated-byte counters measure serial calls with warm file caches.
    This measures neither a two-second timer schedule nor whole-app idle CPU.
  - The only parser optimization replaces per-object allowed-name/duplicate HashSets,
    params arrays and decoded property strings with `JsonProperty.NameEquals` and a
    small seen-bit mask. No file cache or refresh delay was added. The 2-second tick,
    `MaintainVisibility`, task and semaphore gates, binding rereads/leases/race checks,
    8 KiB/1 MiB limits, Changed equality, cancellation and shutdown are unchanged.
  - At 64 samples per account, complete passive allocated bytes per tick (combined
    ten baseline trials versus five optimized trials) were:

    | Scenario | 1 account, before → after | 5 accounts, before → after |
    | --- | ---: | ---: |
    | Unchanged | 122,594 → 49,688 (-59.5%) | 1,851,373 → 763,155 (-58.8%) |
    | Desktop receipt updated | 147,442 → 75,636 (-48.7%) | 2,000,487 → 912,251 (-54.4%) |
    | statusLine receipt updated | 122,750 → 49,826 (-59.4%) | 1,863,436 → 769,405 (-58.7%) |

    Unchanged elapsed-time medians were A1/B/A2 = 2.799/2.256/47.955 ms for one
    account and 26.398/12.351/93.069 ms for five. Some updated cases were slower;
    large drift prevents any latency/idle-CPU improvement claim. Per-run ranges,
    direct-reader results and reproduction details are in the
    [measurement report](../tests/CycleArc.PassiveMeasure/README.md).
  - Desktop history opens and Parse calls remain one per account/tick. These counters
    exclude connection/statusLine/cache file counts; full-passive time/allocation
    includes their production operations. Unchanged data caused zero Changed events
    or fake auth calls; Desktop updates caused one of each per account/tick, and
    statusLine updates caused one Changed event with zero fake auth calls. Every
    tick accepted the expected latest percentage, original timestamp and source.
    No real account, credential, CLI or usage history was used. Raw reports, exact
    baseline/after source and binary hashes remain under `artifacts/zoom-passive-refresh`.
  - Focused Claude reader/collector/statusLine/live/mixed-provider/binding-generation
    regressions passed 123/123 without skips, including ten new escaped-name,
    duplicate/unknown-property, same-metadata replacement, newly appearing candidate
    and actual oversized-file cases. Existing regressions were retained.
  - The first integrated gate passed Release build, desktop-instance IPC and local
    installation regressions, then stopped in the existing BuildLocal synthetic
    setup-state test because its child did not report `installing`. The exact failing
    case and then the exact preceding A/B/C sequence both passed when reproduced
    independently, with all original budgets and assertions unchanged. No test or
    production change was made for this failure; its cause remains unproven. The
    initial log and focused diagnostic logs are retained beside the final gate log.
  - The final integrated local gate passed, exit 0, in 9m03.9s on executable commit
    `f908dd8` with `MSBUILDDISABLENODEREUSE=1` and
    `DOTNET_CLI_USE_MSBUILD_SERVER=0`:
    `pwsh -NoProfile -File ./dev-run.ps1 -NoLaunch
    -TestResultsDirectory artifacts/zoom-passive-refresh/test-results
    -PreviewDirectory artifacts/zoom-passive-refresh/final-previews`.
    All 2,008 unit tests passed without skips; the full WPF suite includes 771 zoom,
    180 credit-card, 306 provider-state, 148 ring-band, 411 tray and 180 DPI/layout
    cases. Final wrapped/failure-state EN/KO Dark/Light widget captures were also
    visually inspected. Test-flavour compile/publish, bundled native SQLite probe,
    built/published Claude receiver, production single-file publish, full-package
    verification and isolated portable update/snapshot restoration all passed.
    Those portable checks are component evidence, not actual-user installation.
  - Local logs contain NU1900 because NuGet vulnerability metadata was unavailable;
    package restoration/builds completed. Existing unsigned-asset, delegated
    Velopack bootstrap and optional newer-tool warnings remain. No dependency,
    installer/update policy, legacy folder or SQLite component was removed, and no
    public release or actual-user installation was performed. Physical DPI/input
    coverage at every injected scale and real-account/device performance remain
    outside this synthetic verification.

- .NET 10 LTS migration (2026-10-05):
  - Started from clean `main` / `50c73b4f070ccb8e6192c0dbbfc1b6476aa89153`
    (0.9.1), matching origin; no existing open PR covered this work. Version 0.10.0
    migrates every current project, SDK selection, developer scripts and Windows CI.
    [Compatibility review, OS support and signing conditions](DOTNET10-MIGRATION.md).
  - Local toolchain: Windows 10.0.26300 x64, SDK 10.0.401 / runtime 10.0.12,
    VS2022 Build Tools MSVC 14.44.35207, native Windows SDK 10.0.26100.0.
    WPF's API target remains Windows 10.0.17763.0. Velopack/vpk stays 1.2.0;
    tool restore resolves its net10.0 asset. Microsoft.Data.Sqlite is 10.0.12
    with SQLitePCLRaw 2.1.13; WindowsDesktop supplies System.Drawing 10.
  - The first shared gate passed Release build and desktop IPC, then exposed an
    existing installer-test startup race: `Process.Path` was read before the owned
    PowerShell child finished loading (empty or transient `ntdll.dll` path).
    Five focused reproductions failed three times. The fixture now signals readiness
    and verifies its requested executable before taking the process snapshot; the
    production retained-handle/path checks are unchanged. Unknown paths still fail closed.
    A sandboxed Restart Manager probe returned Windows code 29; the identical permitted
    probe returned 0. Installer checks require the latter environment and were not weakened.
  - A subsequent build hit an atomic MSBuild temporary-file access denial after earlier
    sandboxed workers had been reused. Fresh-worker atomic-write probes passed. The final
    gate used `MSBUILDDISABLENODEREUSE=1` and `DOTNET_CLI_USE_MSBUILD_SERVER=0` in its
    process environment, without disabling atomic writes, coverage or security checks.
  - Final local command: `pwsh -NoProfile -File ./dev-run.ps1 -NoLaunch
    -TestResultsDirectory artifacts/dotnet10/test-results
    -PreviewDirectory artifacts/dotnet10/previews` passed, exit 0, in 5m53.6s.
    Evidence: `artifacts/dotnet10/dev-run.log` and the net10.0 TRX result.
    All 1,998 unit tests passed with no skips. SDK/workflow/release guards, installer
    and build-local regressions, bound installed-recovery evidence checks, full WPF
    UiSmoke, test-flavour build/publish, production publish and package verification passed.
  - The bundled executable loaded/extracted native SQLite, queried the engine and read
    only the exact synthetic Cursor token row; fixture database bytes remained unchanged.
    Production built and published Claude receiver process checks passed. WPF coverage
    includes 306 all-provider states, 148 ring bands, 108 usage-period states, 411 tray
    renders, 180 DPI/layout renders, 36 resource/layout renders and 151 widget-layout checks.
    Separately exported 36 production views; visually checked representative account,
    connection, settings, overview and widget views plus final EN/KO Dark/Light wrapped,
    mixed-height and failure-state widget previews. No layout regression was observed.
  - Package checks verified the real 0.10.0 Velopack feed, damaged-cache recovery,
    tamper-before-apply rejection, retry and data preservation. Isolated portable apply
    and external-snapshot restoration passed; these are component evidence, not a claim
    of managed installed-app verification. Both output file versions are 0.10.0.0.
    Local SHA-256: app `6330F61D11459E55CFAE3C6C26337489825153FD05A559C7FD0C7B16AB5B3619`;
    AOT Setup `6F1B35AEB115AED883FACE257C9A439A604DD31B611D2D78252341029281AFBA`.
    Existing Velopack warnings about the delegated early bootstrap, unsigned assets
    and a newer optional vpk version remain; the matched 1.2.0 dependency is retained.
  - The live 0.6.1.0 installation remained running as the same PID at its legacy root,
    with unchanged SHA-256 `639C9E707C882650F4F1C3B1DBF2F6C47DE0DD8718245908C33B1D5E1CB9FE1B`.
    No live provider login was read or renewed by these tests. No public release was made.
  - Clean [Windows PR verification](https://github.com/frozenvoice/cyclearc/actions/runs/37225018516)
    passed for executable commit `91de6c31de6264c61e17b196c9e5a8f6cb556396`:
    SDK 10.0.401, 1,998/1,998 tests and the full shared gate in 7m11.8s, plus both
    disposable installed-artifact jobs. Fresh Setup installed into
    `%LOCALAPPDATA%\Programs\CycleArc`, reported desktop readiness and matched packed
    app SHA-256 `3F296B36C8B55BECF86D3FF8034583AD3919F8EBDA19713A5A2A9E8F292ADD73`;
    same-version repair kept that hash. Setup UI verified cancel, Run unchecked,
    desktop-shortcut opt-in/opt-out repairs and the stable launcher target. Confirmation,
    progress and completion screenshots were downloaded and visually checked.
    Local evidence: `artifacts/dotnet10/ci-windows.log` and `ci-setup-ui/`.
  - [Disposable installed E2E](https://github.com/frozenvoice/cyclearc/actions/runs/37225030120)
    passed all 14 stages in 4m3s on that same executable commit. The pinned 0.9.1
    source baseline used SDK 8.0.425; the current source used SDK 10.0.401.
    Historical compatibility builds use synthetic E2E feed hooks and the current
    Setup wrapper; they are not the unmodified public 0.9.1 binary.
    It installed .NET 8 / 0.9.1, attempted a deliberately failing .NET 10 / 0.10.1
    update and restored the .NET 8 app, successfully updated to .NET 10 / 0.10.0,
    then repeated failed-start recovery back to 0.10.0 and removed the installation.
    Both failures actually exited before desktop readiness; both recovery markers
    reached `completed:restored`, with the exact prior executable hash, one installed
    desktop process, unchanged account/connection bytes and working callbacks.
    Removal restored the user's statusLine, removed only owned callbacks and preserved
    unrelated hooks, accounts, connections and usage. Evidence:
    `artifacts/dotnet10/ci-installed-e2e.log`; artifact `installed-e2e-37225030120-1`.
    Restored baseline SHA-256 `BDD8897FD6ECD45763901F5235923E845619A5CF04BDFBB783A72E9D9FB78FD6`;
    restored 0.10.0 SHA-256 `62ACD7F69D86735202DE9D0B57DCB12BBF440E58CA74ED3ECDB22D0CA6867D36`.
  - The final evidence-only documentation commit reuses the verified executable SHA
    above; it does not claim new executable validation or repeat the shared gate.
    Remaining platform scope: no Windows 10 LTSC physical/VM run or real-provider
    credential compatibility session was performed. Signing still requires an approved
    identity/procedure. Public release and actual-user installation require their
    existing authorization and delivery procedure.

- Widget header status icons (2026-10-03):
  - The replacement design removes the status footer and its reserved 35-DIP space.
    Status moves to a small account-header icon: a rotating arc during refresh, a warning
    triangle for attention states and pending/information icons for other states. Healthy
    server status hides the icon. Full summary, original checked/received age and detail
    remain in tooltips and accessible name/help, separate from provider badges and quotas.
    Existing failure or previous-data warnings retain priority during refresh and show
    the warning triangle instead of the rotating arc until recovery.
  - `--widget-status artifacts/widget-inline-status` passed in EN/KO, Dark/Light and
    80/100/150% zoom. At 100%, healthy Codex/Claude modules measure 109 DIP and a
    three-allowance Cursor module measures 137 DIP; their full `LastLayout` heights are
    165 and 193 DIP respectively, with the former 35-DIP footer space removed.
  - `--widget-layout artifacts/widget-inline-status/native-layout` passed 151 checks.
    Actual HWND checks verify the rotating animation plays, stops when status becomes
    a warning, and leaves height unchanged when the tooltip shows summary, original
    checked/received age and details. Recovery clears the icon, animation and tooltip.
  - The final `dev-run.ps1 -NoLaunch -Fast` gate passed with exit code 0 in 3m18.7s;
    evidence: `artifacts/widget-inline-status/dev-run.log`. Release build, desktop-instance
    checks, installer/build-local regressions, all production UiSmoke, test-flavour build,
    single-file publish, packaging and package verification passed. Unchanged Core/unit
    code reused the preceding 1,998/1,998 passing result.
  - Current-layout exports under `artifacts/widget-inline-status/current-previews` passed
    36 `--screenshots` views, EN/KO Dark/Light `--cursor-ui` and 148 `--ring-bands` cases.
    All 13 affected current widget previews were visually inspected and copied to
    `docs/images`: provider badges and quota do not overlap, healthy views have no footer
    space, and header warning icons are visible in EN/KO and Dark/Light. Historical
    comparison images remain unchanged.

- Earlier reserved-footer widget height implementation (2026-10-03):
  - Each account module reserves 30 DIP for two status lines plus the existing 5-DIP
    top margin. Healthy status hides only the content. Refresh, retry, ordinary failure
    and successful recovery keep the same height; account-count or quota-item changes
    can still change the layout. This supersedes the footer-height behavior documented
    in the 2026-09-21 healthy-status entry below.
  - Release build with .NET SDK 8.0.424 passed. `--widget-status
    artifacts/widget-status-stable` passed refresh/failure/recovery checks for all three
    providers in EN/KO, Dark/Light and 80/100/150% zoom. `--widget-layout
    artifacts/widget-height-layout` passed 151 checks, including unchanged actual HWND
    height, position and `Moved` events across status changes.
  - `--cursor-widget-summary-previews artifacts/widget-status-stable/cursor-summary`
    passed 76 checks. The mixed-height fixture now uses a Cursor account with three
    allowances instead of relying on a warning footer to make it taller. Cursor compact
    height bounds include the reserved 35-DIP status space.
  - The full unit suite passed 1,998/1,998. The final `dev-run.ps1 -NoLaunch -Fast` gate
    passed in 3m17s: all production WPF checks, test-flavour build, single-file publish,
    Native AOT setup packaging and package verification. It reused the passing unit result;
    no unit code changed afterward. The installed application and running instance were
    not changed.

- Desktop shortcut merge review (2026-10-03): the stable-launcher rewrite and its unit
  tests were included in the passing 1,998-test local gate above. Fresh-install shortcut
  UI verification now uses a separate disposable CI job instead of the already-installed
  repair runner. `tests/VerificationWorkflow.Tests.ps1` passed the new runner-isolation
  and packaged-artifact reuse contracts. No executable code changed after the full gate.

- Codex credit balance wording (2026-10-03): renamed the selected-detail card to
  **Credit balance** / **크레딧 잔액** because its summary and Balance row both show the
  remaining balance, not spent credits. `dev-run.ps1 -NoLaunch` passed, including 1,998
  unit tests, production WPF checks and package verification. Exported `--usage-credits
  artifacts/credit-balance-previews` passed 180 states; EN/KO Dark/Light expanded and
  collapsed views were visually checked, and the two Codex monetary-card previews updated.

- Common widget status and selected-account usage cards (unreleased, 2026-10-01):
  - Based on clean `786a32c8022c764e27d8c883f19d7f85c66e1eea`, branch
    `codex/widget-status-usage-credits`. Same semantic status drives all providers' warning
    color/icon and original checked/received time. Usage rings, numeric precision, account
    order, selected account, existing list/tray/widget monetary policies and alerts remain intact.
  - Codex usage credits are a separate optional decimal balance; Claude extra usage is
    normalized monthly spend/cap, with a calculated remainder; Cursor reuses the personal
    on-demand amounts and authoritative server remainder. Each source retains its own
    successful observation through failure/restart. Account mismatch hides money as well as quota.
    Cards start collapsed and save expansion per account with settings backup compatibility.
  - Focused Core run exercised 439 cases: 434 initially passed and five new Codex fixtures
    failed because the same JsonNode was attached twice. Cloning the fixture input fixed
    the cause; the focused Codex credit rerun passed 18/18. No timeout was raised, test removed
    or remote run started. The later review-fix run passed 52/52 relevant presentation,
    Cursor lifecycle and Claude live-integration cases.
  - Production WPF checks: `--usage-credits artifacts/usage-credits` passed 180 state cases
    in EN/KO, Dark/Light, 80/100/150% with 1/3/5 accounts, large values, selection/refresh/window
    recreation, accessible button invocation, small-work-area scroll and actual native window
    expansion/collapse at the 2-DIP snap margin. `--widget-status artifacts/widget-common-status`
    passed stale/failure/identity/retry/recovery and original local/server time checks, including
    synthetic 1/3/5-account warnings. `--cursor-ui artifacts/usage-credits-cursor` passed the
    affected Cursor production views. Captures contain only synthetic data; relevant PNGs were
    visually checked for missing glyphs, line breaking, overlaps and amount clipping.
  - Read-only real-account compatibility checks used existing bindings and production clients;
    they wrote no account/settings/quota cache and emitted only permitted field metadata:

    | Provider | Source verified | Implemented / synthetic checks | Real-account observation |
    | --- | --- | --- | --- |
    | Codex | Official App Server documentation, generated installed 0.154.0 protocol | Decimal/zero/negative/null/flags, selected bucket, cache and identity | Two existing accounts matched saved identities; credits objects and numeric string balances accepted. Workspace identifier is not exposed, so no independent workspace verification is claimed |
    | Claude | Official Help Center and shipped Claude Code 2.1.270 currency/null semantics | Optional parser, monthly cap remainder, cache/receipt/generation cases | Identity matched; extra usage explicitly Off, spend/cap/utilization explicitly null, normalized USD. Enabled spending and unlimited remain source/synthetic verification only |
    | Cursor | Existing observed first-party contract and current official usage guide | Normalize once, missing/zero/unlimited/excess, separate team scope and server remaining | Identity matched; personal object, used amount, USD and period end present; cap and remaining absent. Boundary states remain synthetic only |

  - Opt-in reproduction commands after Release build: UiSmoke `--codex-credits-live-read`,
    `--claude-extra-live-read`, `--cursor-live-read`. No provider model request, payment,
    additional-spend enablement or credential renewal was used for verification.
  - Separate CLI `codex review --uncommitted` was attempted but could not inspect files:
    `windows sandbox failed: helper_unknown_error: apply deny-read ACLs`. This is **not** a
    successful Code Review verdict. An independent agent review is recorded separately.
    Its first pass found four issues: active Claude identity mismatch retaining quota, missing
    Cursor optional money losing its original observation, stale on-demand percentage becoming
    current quota, and failed/no-money cards retaining a missing-data label. All received targeted
    fixes and regression coverage before the final pass. Unsupported on-demand percentage values
    were also isolated from valid monetary counters.
    The second pass found no remaining P0/P1/P2 issues. The third and final pass reviewed the
    three existing test corrections described below and found no weakened protection or other
    findings. These are independent agent reviews, not a successful CLI Code Review run.
  - The full `pwsh -NoProfile -File ./dev-run.ps1 -NoLaunch` gate was invoked once with
    `-TestResultsDirectory artifacts/usage-credits-final-tests`. Preflight/toolchain/workflow/release
    guards, restore, Release build (zero warnings/errors), desktop-instance checks, and isolated
    local-install/build-local regressions passed. The unit suite ran all **1,987** cases with
    **1,984 passed, three failed, zero skipped**. The failures were diagnosed as outdated test
    assertions: one expected old quota to remain visible after Claude identity mismatch, and two
    source guards expected the old `snapshot` argument name instead of `detailSnapshot`.
    The identity test now also proves original cache preservation, hidden values through passive
    refresh/restart, rejection of old callbacks and recovery through explicit reconnection and
    the current callback. No production code changed after this gate run. All three affected
    test classes then passed **55/55**, using the filter
    `FullyQualifiedName~ClaudeConnectionTests|FullyQualifiedName~GptProEstimatedPeriodPresentationTests|FullyQualifiedName~QuotaCountAuthorityTests`.
    Only the two existing xUnit1031 analyzer warnings were emitted on that test rebuild.
    Logs/TRX are in `artifacts/usage-credits-final-gate.log`,
    `artifacts/usage-credits-final-tests` and `artifacts/usage-credits-final-repair-tests`.
    The unchanged remaining gate blocks were then continued in order, without repeating the
    already-passed early stages or full unit suite. The first WPF continuation exposed an old
    ring-band assertion that treated attempted-but-unavailable quota as neutral solely because
    it was not `Stale`. That test now independently expects a warning for the failed attempt;
    its ring colors and numeric checks remain intact. Other widget-only legacy assertions were
    updated for the concise status/receipt lines and collapsed healthy metadata, while popup
    and account-list expectations remain unchanged. The next continuation passed the ring-band
    and period-selection checks, then found a remaining mixed-provider assertion equating the
    widget's concise sign-in action with the popup's full explanation. The corrected check
    requires the concise action plus full recovery guidance in the tooltip. A focused
    `--claude-ui artifacts/usage-credits-mixed-repair` run then passed **246** production WPF
    renders after a zero-warning/error UiSmoke build. Only the affected WPF stage was restarted
    after these diagnosed assertion failures; no application/runtime code changed and no timeout
    was raised. The initial WPF continuations are retained as
    `artifacts/usage-credits-final-gate-continuation.log` and
    `artifacts/usage-credits-final-gate-continuation-2.log`.
    Final continuation completed successfully (exit 0): full WPF smoke, test-flavour build,
    single-file `CycleArc.exe` publish, published Claude receiver checks, Velopack packaging,
    feed/cache/tamper/retry verification and isolated portable-root apply/rollback all passed.
    Evidence: `artifacts/usage-credits-final-gate-completion.log`. The complete required stage
    set is covered by the original gate, focused corrections and this continuation; this is
    not represented as a single uninterrupted green gate command. Passing stages were reused,
    and the gate script/toolchain/timeouts were not modified. The isolated build-local suite's
    direct-script-launch branch reported unavailable on this host; its other command/process
    checks passed. No CI CMD/end-to-end run was substituted without authorization.
    The final WPF run includes the 180 new card cases, 148 ring-band cases, 246 mixed-provider
    renders, 531 window-zoom checks, 151 widget layout checks and native snap/recovery checks.
    Current ring-band previews were subsequently exported with `--ring-bands
    artifacts/usage-credits-ring-bands` solely to refresh affected documentation images.
  - No push, CI dispatch/rerun, merge, version/tag/release, install or installed-app restart is
    authorized or performed. Disposable installed-update/removal testing is outside this UI/data
    change and was not run on the working Windows profile.

- Codex process-test failure reporting follow-up (unreleased, 2026-09-23):
  - The hang/cancellation test retains the original assertion and stack if cleanup also fails.
    Each failed cleanup step is recorded in xUnit output with its stage and exception; later
    steps still attempt descendant termination, handle disposal and fixture disposal.
    If the assertions succeeded, cleanup failures instead fail the test with an aggregate.
  - All six real Node process cases now require `node.exe` on PATH and their specific copied
    fixture (`fake-codex-app-server.js` or `hang-codex-app-server.js`). Missing prerequisites
    fail explicitly with the runtime requirement or fixture path, instead of returning success.
  - Six deterministic regressions cover a stalled join plus a second cleanup failure, with and
    without a prior assertion; empty/missing Node search paths; and both missing fixture paths.
    The cleanup cases verify the original exception identity, additional diagnostic messages,
    and completion of the remaining cleanup steps.
  - Focused Release verification:
    `dotnet test tests/CycleArc.Tests/CycleArc.Tests.csproj -c Release --filter "FullyQualifiedName~CodexAppServerClientTests|FullyQualifiedName~CodexProcessTestSupportTests"`
    passed **21/21, zero skipped**, including the six real process cases and six new regressions.
    Only the two existing xUnit1031 warnings in `ChildReportFileTests.cs` and
    `UpdateRecoverySnapshotTests.cs` were emitted.
  - A separate `--no-build` negative run used an isolated process PATH without Node.
    All six real process cases failed with `node.exe must be on PATH`; none passed or skipped.
    This checks the actual test entry points as well as the injected prerequisite regressions.
    Evidence: `TestResults/codex-process-followup/codex-process-followup.trx` and
    `TestResults/codex-process-followup/missing-node/missing-node.trx`.
  - Changes are limited to tests and this record. Product/UI code, build/restore configuration,
    process deadlines and installed app state are unchanged; no full packaging/install gate was
    required or run. This does not establish the cause of historical intermittent CI timeouts.

- CI process evidence and shared restore (unreleased, 2026-09-23):
  - Read-only investigation of [run 35605445527 / job 106351276865](https://github.com/frozenvoice/cyclearc/actions/runs/35605445527/job/106351276865)
    found four actual xUnit failures, not expected negative-test output: Codex real success,
    large stderr and CMD wrapper initialization timed out; Claude's cancellation fixture
    did not publish its child-ready PID. Two detailed Codex failures took 12.1 seconds with
    `initialize-failed`, `sent=[initialize]` and empty captured stderr.
    Process creation had returned and the initialize send had completed, but there was no
    child readiness/receipt signal to distinguish delayed startup from protocol/pipe failure.
    Empty stderr alone does not prove a blocked drain: capture is published when draining ends,
    and the product omits an unfinished capture. Cleanup booleans also did not prove descendant exit.
  - [Main run 35701674343](https://github.com/frozenvoice/cyclearc/actions/runs/35701674343)
    subsequently passed 1,800 tests and managed Setup install/repair. Read-only failure listing
    still identifies 35605445527 as the latest failed run. The preceding failure 35551400427
    was different: the build succeeded without uploading its hidden package directory, so the
    installer job could not find the artifact. Commit `1c3acee` added `include-hidden-files: true`
    and `if-no-files-found: error`; follow-up run 35552175682 uploaded six files and passed
    install/repair. Those existing guards are preserved. The two process test files and
    their primary Codex/Claude process implementations did not change between the failed SHA
    `5875b529` and current baseline `e70a88da`. This is intermittent behavior, not evidence
    of a fix. Runner load, cross-process interference and a product defect remain hypotheses.
    The test assembly already disables xUnit parallelization; this change adds no serialization.
  - The Codex hang fixture previously had no descendant and cancelled after 500 ms, before
    proving readiness. It now publishes atomic parent/child/initialize signals; cancellation
    follows readiness, while a separate case exercises the unchanged real initialize timeout.
    Both cases require their exact Cancelled/TimedOut result and retain parent/descendant handles
    to verify exit. Normal success, CMD launch, large Korean stderr draining and UTF-8 bounds
    remain covered. A synthetic exit-23 regression checks phase, exit-code and stderr diagnostics.
    No production timeout, retry, process implementation or authentication logging changed.
  - Real Codex tests now record creation time, bounded phase files, retained process exit code
    and bounded sanitized stderr. Claude's nested CMD fixture records batch/nested phases and
    synthetic command exit/error output. Its readiness poll stops on operation completion;
    assertion failure now cancels and joins the pending adapter before deleting its directory.
    These fix test ownership/readiness gaps; they do not establish the historical timeout cause.
  - `dev-run.ps1` restores `CycleArc.sln -p:Configuration=Release` and builds that same
    Release solution with `--no-restore`. Only that duplicate restore evaluation was removed.
    Test-flavour, win-x64 self-contained publish and Native AOT setup publishing retain their
    own property/RID-specific restore/build evaluation. `Package.ps1` already reuses the one
    local-tool restore; it does not perform another. Existing stage markers are reused.
    The workflow contract regression guards matching restore/build order and the distinct stages.
  - No `packages.lock.json` is tracked. .NET 8 supports NuGet caching, but
    [setup-dotnet v5's cache contract](https://github.com/actions/setup-dotnet/blob/v5/README.md#caching-nuget-packages)
    requires a lock file and errors when it is missing. Caching remains opt-in; no new cache
    action, lockfile policy, runner, CI-only script or retry was introduced.
  - Main push, PR, documentation filters, PR-only cancellation, windows-2022 source build,
    VS2022 toolchain, main artifact release flow and installer/hash/repair/rollback checks remain.
    Read-only GitHub queries returned unprotected main and empty branch/repository rulesets;
    no currently configured required check was found. If this workflow later becomes required,
    documentation path filtering must be reconsidered because skipped required workflows can
    remain Pending. No repository protection setting was changed.
  - Focused commands: `pwsh -NoProfile -File ./tests/VerificationWorkflow.Tests.ps1`,
    `pwsh -NoProfile -File ./tests/Release.Tests.ps1`, and
    `dotnet test tests/CycleArc.Tests/CycleArc.Tests.csproj -c Release --filter
    "FullyQualifiedName~CodexAppServerClientTests|FullyQualifiedName~ClaudeConnectionTests"`.
    Unchanged baseline: 47/47 in three bounded diagnostic runs (18, 10, 10 seconds reported by
    vstest); final focused code: 49/49 twice (27, 24 seconds), with `--no-build` only on the
    second run of identical Release output. An intermediate 48-case run also passed.
    These short runs are not proof that flakiness is eliminated.
  - Final shared gate passed once: `pwsh -NoProfile -File ./dev-run.ps1 -NoLaunch -TestResultsDirectory TestResults/ci-stability/full-gate -PreviewDirectory artifacts/ci-stability/widget-previews`.
    All **1,802 tests passed, zero skipped**; desktop-instance, full WPF/receivers, previews,
    test-flavour build, one-file development publish and package verification passed.
    Package checks include corrupted cache recovery, tamper-before-apply rejection and real
    Update.exe application/rollback in an isolated portable root; these are component checks,
    not an installed-app E2E. The pre-existing installed desktop remained PID 35556 at the
    same managed `current/CycleArc.exe` path after the gate.
  - Measurement environment: Windows 11 Pro 10.0.26200, Ryzen 7 8845HS (16 logical CPUs),
    .NET SDK 8.0.424, PowerShell 7.6.5, Node 22.12.0 and the existing VS2022 toolchain.
    Only for the gate's process tree, `NUGET_PACKAGES`, `NUGET_HTTP_CACHE_PATH` and
    `DOTNET_CLI_HOME` pointed to initially nonexistent `packages`, `http-cache` and
    `cli-home` directories under `TestResults/ci-stability/cold-cache`.
    The restored unit-test assets name only that package directory. This validates an empty
    package/HTTP/tool cache with the installed toolchain; it is not a pristine hosted VM.
    No same-condition before/after full-gate comparison was run, so no speedup percentage
    is claimed. Two existing xUnit1031 warnings remain in `ChildReportFileTests.cs:157`
    and `UpdateRecoverySnapshotTests.cs:56`; there were no build errors.
  - Existing `##dev-run##` markers measured **578.0 seconds total** (no extra timing framework):

    | Stage | Seconds |
    | --- | ---: |
    | Preflight / workflow / toolchain / release guards | 2.9 |
    | Solution restore | 32.3 |
    | Tool restore | 16.3 |
    | Release build | 9.0 |
    | Desktop-instance checks | 3.3 |
    | Local-install regression | 19.4 |
    | Build-local regression | 203.9 |
    | Unit tests | 118.7 |
    | Full WPF checks | 101.4 |
    | Widget previews | 8.1 |
    | Test-flavour build | 3.0 |
    | Single-file publish + published receivers | 30.1 |
    | Package | 16.9 |
    | Package verification | 12.7 |

  - Local evidence: `TestResults/ci-history/github-actions-35605445527-and-35701674343.md`,
    `TestResults/ci-stability/*.trx` and `TestResults/ci-stability/full-gate-cold.log`.
    The initial checkout was clean. No push, PR, remote dispatch/rerun, release or installation
    was performed. Installed-app E2E requires a disposable VM/user and was not run on this
    working profile.

- All-provider percentage precision (unreleased, 2026-09-22):
  - From clean main `91d82922f555bbbe1439822a2b55652f0e2cb71d` on
    `codex/percent-display-policy`. Codex, Claude and Cursor now share explicit
    widget/detail text policies. Widget boundaries use `<1%` / `>99%`; valid
    complementary pairs round usage directly and complement that displayed integer.
    Thus 76.5 / 23.5 displays 77% / 23%, and 12.5 / 87.5 displays 13% / 87%.
    Detail rings, account summaries and quota rows keep up to two trimmed decimal
    places, with `<0.01%` / `>99.99%` at the smallest boundaries.
  - Invalid source percentages stay unknown on these surfaces, including when the
    model's existing derived remainder is clamped. No source values, parsing, caches,
    geometry, thresholds, money, unlimited/off states or tray policy were changed.
    Healthy widget footer folding, local receipts and failure states are preserved.
    The detail ring only scales down unusually wide text inside its existing 92-DIP
    inner width; the widget geometry and original font sizes are unchanged.
  - Replaced the old 77% / 24%, 1% / 100%, 100% / 0% and fractional Claude widget
    expectations. Small helper checks passed 23 cases; existing Cursor widget checks
    passed 21 cases. Provider-path checks passed 28 cases across the three providers,
    and the corrected detail-call source contract passed 13 cases.
  - Actual production WPF checks passed 306 percentage cases in EN/KO,
    Dark/Light/System and 80/100/150% zoom, plus three simultaneously shown native
    widget/flyout pairs. They assert the visible widget, detail ring, account card
    and quota-row text, unrounded arc endpoints/colors, and measured text bounds.
    Existing Cursor UI checks also passed. Inspected paired captures are linked in
    `docs/images/README.md`; only four affected current Cursor widget previews
    were replaced. Historical screenshots and run evidence remain unchanged.
  - The first gate exposed one old source assertion for `From(...)`; it now requires
    the detail-specific `FromDetail(...)` call, preserving its other assertions.
    A subsequent desktop process check encountered an existing temporary report-file
    sharing violation. The focused desktop check then passed without any source or
    timeout change. Failed-attempt evidence: `artifacts/percent-display-first-gate.log`,
    `artifacts/percent-display-desktop-failure.log`; focused results:
    `artifacts/percent-display-ui.log`, `artifacts/percent-display-cursor.log`,
    `artifacts/percent-display-desktop-recheck.log`, and
    `artifacts/percent-display/TestResults`.
  - Final `pwsh -NoProfile -File ./dev-run.ps1 -NoLaunch -TestResultsDirectory
    artifacts/percent-display/TestResults` passed in 4m 56s (exit 0): Release build,
    all 1,772 unit tests, complete WPF/tray/DPI/layout checks, test-flavour compile,
    self-contained single-file publish, built/published Claude receiver checks,
    installer packaging and isolated package apply/restore. Log:
    `artifacts/percent-display-final-gate.log`.
  - No installed-app replacement or destructive `Verify-InstalledUpdate.ps1` run:
    this is a working Windows profile, not a disposable VM/user, and installation
    behavior is unchanged. No real-account/model request, push, CI execution,
    main merge, version change, tag or release was performed.


- Healthy widget status rows (unreleased, 2026-09-21):
  - Started from main `5875b52` on `codex/widget-hide-healthy-status`. Only the widget
    model's `ShowStatusRow` and its WPF visibility binding change production behavior.
    Available Claude server data (`claude-live`) and successful Cursor data (no failure
    detail or the explicit live marker) collapse the footer when a success timestamp and
    quota windows exist. Signing in, partial Grok failure, stale/error/identity/waiting
    states, missing metadata and all Claude Desktop/Code receipts keep their footer.
    Status text, accessibility, exact tooltip/popup details, original quota values,
    integer Cursor glyphs, geometry, querying and persistence are unchanged.
  - Focused tests passed 94 widget model cases and the new WPF status/source/recovery
    checks. Existing Cursor popup/widget checks, 76 summary layouts and 246 mixed
    Codex/Claude WPF renders passed. Actual state rebinds cover healthy → failure →
    healthy without leftover spacing, hidden errors or changed ring/name alignment.
  - Before/after captures use the same offline fixtures, with baseline production files
    from `5875b52`. All 36 standalone/mixed EN/KO, Dark/Light, 80/100/150% pairs retained
    width and reduced height. At 100% the actual PNG dimensions are: mixed 720 × 192 →
    720 × 174, Cursor 254 × 192 → 254 × 174, Claude 254 × 176 → 254 × 158. The removed
    footer includes its 5-DIP top margin. Inspected views include healthy states, retained
    stale errors and Claude local receipts. See `docs/images/widget-status-*`,
    `artifacts/widget-status-image-metrics.json` and `artifacts/widget-status-{before,after}`.
  - Final `dev-run.ps1 -NoLaunch` passed in 4m 23s: Release build, all 1,721 unit tests,
    full WPF/DPI/layout suite, test-flavour compile, single-file publish, published
    Claude receiver and isolated package apply/restore. Evidence:
    `artifacts/widget-status-final-gate.log` and `artifacts/widget-status/TestResults`.
    NuGet emitted NU1900 warnings because vulnerability metadata could not be reached;
    build and executable checks passed. No source timeout or verification guard changed.
    No main merge, release/tag or installed-app replacement was performed for this change.

- Cursor widget integer percentages (historical, 2026-09-21; superseded by the all-provider precision correction above):
  - This records the earlier implementation and its then-passing tests. Its Cursor-only
    policy and 99.6% → 100% expectation are not the current contract.
  - Only visible Cursor widget strings use whole-percent rounding, directly from the
    original numeric value with midpoint rounding away from zero. Examples: 76.91% used
    becomes 77%; 23.09% and 97.1% remaining become 23% and 97%. The existing precise ring
    and period strings remain available; tooltips, popup, numeric values, calculations,
    arcs and warning thresholds are unchanged. Unknown stays `?`; money, unlimited
    labels and Codex/Claude display formats are unchanged.
  - Focused verification passed 57 widget-model/ring unit cases, including 11 new cases
    for the requested examples, midpoint and double-rounding boundaries, unknown/NaN,
    money/unlimited, other providers, popup/tooltip precision, and 99.6% displayed as
    100% without changing its percentage or danger state. Production WPF tests verify
    the actual fractional arc endpoint and normal color at 99.6%, the integer ring/rows,
    and fractional ring/row/module tooltips and popup text in EN/KO and all themes.
  - All 76 production summary captures passed in EN/KO, Dark/Light and 80/100/150% zoom,
    including mixed/wrapped accounts, unknown/stale/auth states and monetary values.
    The normal mixed fixture stays 720 × 192 DIP with aligned names and rings.
    Current widget previews were visually inspected and updated; historical comparisons
    retain their original screenshots. See `artifacts/cursor-integer-ui` and
    `artifacts/cursor-integer-summary`; all views use synthetic accounts, no live queries.
  - Final `dev-run.ps1 -NoLaunch` passed in 4m 45s: Release build, all 1,668 unit tests,
    full production WPF checks (including 180 DPI/layout renders and native windows on
    three monitors), test-flavour compile, single-file publish, published Claude receiver,
    and isolated package apply/restore. Evidence: `artifacts/cursor-integer-final-gate.log`
    and `artifacts/cursor-integer/TestResults`. No installed app was replaced and no
    main merge, release or tag was created for this change.

- Cursor widget compact ring follow-up (unreleased, 2026-09-21):
  - Current-source baseline is `f0a9964`, which already contains the three-allowance
    summary and account alignment. The repeated two-line caption below the Cursor ring
    now sits inside it as Cursor / Other / Grok Bot. The full represented allowance row
    is emphasized, with complete names and Monthly / Weekly group headings retained.
    Module width stays 232 DIP, ring diameter 64 DIP, allowance/value text 12 DIP and
    ring caption 10.5 DIP. Normal standalone/mixed content falls from 206 to 192 DIP high;
    the mixed fixture stays 720 DIP wide and all name tops/ring centres remain aligned.
  - Widget ring candidates now keep Cursor Models → Other Models → Grok Bot priority
    regardless of provider response order, using the existing known-value fallback.
    The source snapshot, provider queries, quota arithmetic, storage, popup and tray
    selection logic are unchanged. Unknown values, authentication/identity failures,
    retained stale data, omitted budgets and exact reset/update tooltips stay explicit.
    Long monetary values may wrap their full label, and failure status may add a line;
    neither is clipped to force the normal summary height.
  - Focused checks passed 134 Cursor/widget unit tests and 76 actual WPF summary renders:
    standalone/mixed/wrapped accounts, EN/KO, Dark/Light, 80/100/150% zoom, long names,
    unknown values, Other/Grok ring fallback, enabled/disabled on-demand, omitted budgets,
    large monetary values, stale request/auth failures and cached identity mismatch.
    Cursor popup/account checks also passed across EN/KO and Dark/Light/System.
  - Final `dev-run.ps1 -NoLaunch` passed in 4m 31s: Release build, 1,657 unit tests,
    full production WPF suite, 180 DPI/layout renders at 100/125/150/175/200% and native
    windows on three monitors, single-file publish, published Claude receiver, and isolated
    package apply/restore. See `artifacts/cursor-compact-final-gate.log`. The sandbox-only
    preflight could not read running-process metadata; rerunning with process-inspection
    permission passed. No guard was bypassed and no installed process was replaced.
  - After push/merge approval, integrated main `9bed0e2` (0.6.2, shared verification
    and passive DPI recovery fixes) without changing the compact feature delta. The new
    shared `dev-run.ps1 -NoLaunch` passed on the integrated source in 4m 28s, including
    1,657 unit tests, all WPF/DPI checks, test-flavour compile and 0.6.2 package verification.
    Evidence: `artifacts/cursor-compact-integration-gate.log` and
    `artifacts/cursor-compact-integration/TestResults`. No installed-app replacement ran.
  - Before/after images use the same offline accounts and fixed timestamps. See
    `docs/images/cursor-widget-compact-{before,after}-{en,ko}-{dark,light}.png` and
    `artifacts/cursor-compact-{before,after}`. Current standalone widget previews were
    also updated. The changed views were visually inspected; no image generation,
    real account/credential access or installed-app replacement was used.

- Local prerequisite guidance and shared Windows verification (unreleased, 2026-09-21):
  - Started from clean main/origin/main f0a996442762b3d582054669b0478bd3fe33acb9
    on codex/build-local-prerequisites. Remote main was confirmed read-only.
    The initial implementation was kept local; push and merge were subsequently authorized.
    No tag, release or local application installation was requested.
  - Interactive build-local probes the VS 2022 toolchain before offering approved Microsoft
    installation, manual instructions or cancellation. A ready machine needs no download.
    The same resolver still requires vswhere, the VC x64/x86 component, the actual x64
    linker and the Windows SDK x64 kernel32.lib. Build-local rechecks them after installation.
    CI, silent installs, redirected input and the explicit prompt opt-out remain fail-fast.
  - The VS 2022 bootstrapper source is
    [Microsoft's versioned endpoint](https://aka.ms/vs/17/release/vs_buildtools.exe).
    The [official command-line contract](https://learn.microsoft.com/en-us/visualstudio/install/use-command-line-parameters-to-install-visual-studio?view=vs-2022)
    distinguishes bootstrapper --wait from installed setup.exe; --passive shows progress and
    --norestart leaves reboot approval to the person. Build Tools uses VCTools; existing
    IDEs use NativeDesktop. The installed app is untouched by all prerequisite outcomes.
  - Preflight now initializes failure logging before checking prerequisites. PowerShell prints
    the stage/cause once; CMD preserves its exit code without repeating the summary or claiming
    that an absent log proves no stage was reached. Old child build logs are excluded from a
    new preflight failure.
  - Windows CI now calls the same PowerShell gate as local verification. Feature branches use
    the pull_request event instead of also triggering a full push run; push remains main-only.
    Main direct-push history and Release.ps1's exact-SHA successful-push artifact requirement
    make keeping main validation necessary. PR merges can therefore still validate their new
    main SHA; there is no API or commit-message heuristic to suppress them.
  - The GitHub branch-protection endpoint reported unprotected main; branch rules and repository
    rulesets both returned empty lists at audit time. This does not establish external IT or
    organization policy. PR concurrency cancels an obsolete run only for the same PR; release
    workflows and main push runs do not inherit that cancellation policy.
  - Build uses the hosted windows-2022 image's preinstalled VS 2022 toolchain and fails before
    expensive work if its actual linker/SDK contract is absent. The artifact-only managed
    Setup install/repair job stays on windows-latest without SDK/VS installation or rebuilding.
    This separates the VS 2022 compiler requirement from current-Windows installation coverage.
  - Recent successful Windows runs 272-281 (for example [run 281](https://github.com/frozenvoice/cyclearc/actions/runs/35522987565)) measured build jobs at 446-554 seconds,
    setup-dotnet at 27-43 seconds, and restore at 21-28 seconds. Keep setup-dotnet 8.0.x;
    add no NuGet cache, binary cache, or global.json in this change. The duplicate feature
    push run is the avoided work; no end-to-end speedup percentage has been measured.
  - Local focused verification passed: BuildLocal.Tests.ps1 **60 PASS checkpoints**, including
    all prerequisite flow and real HTTP/signature/process-boundary tests with fake adapters.
    After the last review, exact discovered channelId/productId were also added to the
    existing-installation modify command; SetupUiPrerequisites.Tests.ps1 passed again on
    that final helper (artifacts/setup-prerequisites-focused.log).
    Also passed:
    LocalInstall.Tests.ps1 **15 isolated deployment/retry/rollback scenarios** plus its path,
    lease, mutex, discovery and process checks; Release.Tests.ps1 isolated release guards;
    VerificationWorkflow.Tests.ps1 both workflow/evidence-path sections; PowerShell parsing,
    one PyYAML BaseLoader syntax parse and diff checks. Logs are
    artifacts/build-local-prerequisites-focused.log, artifacts/local-first-local-install.log,
    and artifacts/local-first-release-guard.log. The existing Unix-only direct-script launch
    case remains skipped on Windows; the new actual CMD preflight fixture passed.
  - The shared gate was attempted locally before delivery, then checked once more after the
    executable correction below. The final pwsh -NoProfile -File ./dev-run.ps1 -NoLaunch
    passed preflight and workflow-contract, then **failed at setup-ui-toolchain** in 0.635
    seconds (artifacts/delivery-full-gate-final.log). This PC has only VS Build Tools 2026,
    version 18.10.12210.168, and no VS 2022 instance. The 17.x requirement was not relaxed;
    Native AOT package/package-verify need the hosted windows-2022 environment. No local
    successful full-gate or installer-package result is claimed.
  - All locally available stages were exercised separately before pushing. Release solution
    build, desktop-instance IPC checks, **1,655 unit tests**, the full production WPF suite,
    test-flavour compilation, self-contained single-file publish and the published receiver
    checks passed. Final WPF evidence is artifacts/delivery-uismoke-final.log; build/publish
    evidence is artifacts/delivery-local-20260921-103215/verification.log. The unit TRX is under
    artifacts/delivery-local-20260921-101150/TestResults. Existing script checks above were reused.
  - The first local unit run exposed four outdated DevRunScriptGuardTests assumptions about
    commands duplicated in YAML. The guards now assert the common publish contract, package
    upload path and shared stage order. Its 14 focused cases and the full unit suite passed.
  - Local WPF verification also exposed hidden-fixture DPI mismatches: the unshown Window
    was measured at 96 DPI while its separate Content visual root retained 144 DPI. Cursor
    summary and mixed-height fixtures now set both roots to 96 DPI before binding; viewport
    assertions are unchanged. Actual native monitor checks and the dedicated 100-200% DPI
    suite remain intact. EN/Dark 80% and KO/Light 150% captures were visually inspected.
  - An existing secondary-monitor position-reset focus failure was reproduced independently.
    An activation stack identified QueueRelayout -> Relayout -> RecoverTo -> WPF's nested
    DPI SetWindowPos. RecoverTo now uses the existing bounded PassiveUpdate guard around
    its Left/Top assignments. The original lifecycle regression then passed EN/KO and
    Dark/Light on both physical monitors, with the foreground, active window and activation
    count preserved. Diagnostic reproduction is artifacts/delivery-recovery-trace.log;
    passing evidence is artifacts/delivery-recovery-fixed.log. Temporary instrumentation
    was removed, and no timeout, retry or weakened assertion was introduced.
  - The final WPF suite also passed **151** layout checks, **531** zoom checks, **20** settings
    checks, **183** tray renders, **180** DPI/layout renders on two monitors, and **36**
    production resource/layout renders. Native AOT packaging, GitHub events/artifact transfers
    and disposable managed-install checks remain the approved remote validation boundary.
    No real VS install/remove or local CycleArc Setup/install/repair/update/removal ran;
    the existing desktop at publish/local/CycleArc.exe was kept running.
  - The first authorized [PR run 35551400427](https://github.com/frozenvoice/cyclearc/actions/runs/35551400427)
    passed the entire shared gate, including VS 2022 Native AOT packaging and package-verify
    for 0.6.1, but the managed-install job could not download its artifact. The build log
    showed that upload-artifact excluded publish/.dev-velopack because its default ignores
    files within dot-prefixed directories ([official behavior](https://github.com/actions/upload-artifact/blob/v6/README.md#uploading-hidden-files)).
    Only that package upload now sets include-hidden-files: true, and missing assets fail
    the upload step with if-no-files-found: error. Workflow guards and negative copies
    rejecting both old options passed locally. The exact @actions/glob 0.5.0 dependency
    reproduced the default exclusion locally (zero matches) and the corrected inclusion
    (one synthetic CycleArc-Setup.exe match); an isolated js-yaml parse confirmed the
    workflow values. Unchanged executable checks were reused.
    No blind rerun or timeout change was made.

- build-local fixture freshness (unreleased, 2026-09-21):
  - The reported `build-local-regression` failure on `1038363` came from the tests reusing
    the cancellation case's fake Setup.exe for the following exit-1 case. Once that file
    preceded the next run by more than the five-second grace, the production leftover-file
    guard correctly failed at `package` before the expected installer failure at `install`.
  - Normal package fixtures now create their files inside each run's `PackagedSetup` callback.
    The cancellation regression deliberately ages the previous Setup.exe by two days before
    rebuilding, without sleeping; it must reach Setup and report exit 1. The separate stale-file
    case verifies rejection before desktop shutdown, Setup or launch, including silent mode.
    Production build, packaging, freshness guards and application code are unchanged.
  - Reproduced the exact reported exception locally before the fix by aging the reused file
    (`artifacts/build-local-fixture-repro.log`). After the fix,
    `pwsh -NoProfile -File tests/BuildLocal.Tests.ps1` passed all **39 Windows checks**
    (`artifacts/build-local-fixture-fixed.log`). The Unix-only direct script launch is skipped
    on Windows. No real Setup.exe installation or full CMD install was performed; all install
    adapters used isolated synthetic files. Existing executable build/WPF/package evidence is
    reused because this change touches only the script tests and this validation record.

- Cursor widget summary and alignment (unreleased, 2026-09-21):
  - The widget shows at most the reported, enabled Cursor Models / Other Models / Grok Bot
    rows in that order. Monthly and Weekly headings replace repeated cadence/reset lines;
    the original allowance names and fractional remaining values stay readable at the existing
    12-DIP size. Modules remain 232 DIP wide. Names and 64-DIP rings align across providers,
    and a caption below the Cursor ring identifies its allowance. The widget ring's candidates
    are limited to those same three rows; omitted budgets cannot introduce a fourth visible limit.
  - All original allowances, including disabled on-demand and omitted budgets, remain in the
    widget tooltip with exact local reset/update timestamps. The detail popup is unchanged.
    Unknown values remain `?`; stale status retains the failure and age; identity mismatch
    and signed-out views expose neither cached rows nor cached ring values. Optional Grok
    failure stays in the tooltip without marking a fresh monthly response stale.
  - Query, calculation, credential, refresh, registry and cache code are unchanged. Codex and
    Claude retain their period/reset rows. This branch starts at `012d514`, preserving the
    earlier Cursor integer tray glyph change without merging it into main.
  - Actual production WPF before images were exported from `012d514` before production edits,
    using an offline harness with fixed synthetic accounts/times. The same 100% mixed-account
    fixture is 720 × 358 DIP before / 720 × 206 after in Korean (42% lower), and 720 × 374 /
    720 × 206 in English (45% lower). Checked-in comparisons are
    `docs/images/cursor-widget-summary-{before,after}-{en,ko}-{dark,light}.png`.
  - Focused verification passed **106 Cursor/widget unit tests**, **48 production WPF summary
    renders** (single/mixed accounts, EN/KO, Dark/Light, 80/100/150% zoom, unknown values,
    unavailable/stale/auth states, long names and budget-first responses), and **180 DPI/layout renders** at
    100/125/150/175/200%, including native windows on **3 monitors**. Cursor popup/account
    regressions passed in EN/KO and Dark/Light/System, with each named ring target. Bounds,
    value overlap, group headings, name/ring alignment and exact tooltips are asserted.
    The changed documentation previews and comparison images were visually inspected.
  - Logs and full preview matrices are in `artifacts/cursor-widget-summary-*`. The initial
    focused runs exposed outdated widget label/tooltip assertions and a margin included in a
    text measurement; these were corrected locally before the final gate. No remote retry was
    used to diagnose them.
  - The ring-candidate refinement adds two regressions: an omitted budget cannot become a
    fourth visible allowance or substitute its known percentage for unknown summary values.
    The tray precision fixture now uses the real `cursor-auto` ID instead of the generic
    `smoke` ID. Its **183 render cases** passed with the existing integer glyph/fractional arc.
  - One full run failed the existing position-reset focus invariant. HWND/PID/activation
    diagnostics were added without changing the assertion or production focus behavior.
    All 12 standalone recovery combinations and the following full-run recovery stage passed;
    the original failure's exact cause remains unconfirmed. See
    `artifacts/cursor-widget-summary-recovery.log` and `cursor-widget-summary-final-fast-gate.log`.
  - Final local delivery verification is complete: **1,655 unit tests** passed on the final
    production source (`cursor-widget-summary-final-gate.log`); after the test-only diagnostics
    and fixture correction, `dev-run.ps1 -NoLaunch -Fast` passed in **4m 02s**, reusing those
    unchanged unit results. The full WPF suite, script/desktop-instance checks, single-file
    publish, published Claude receiver and isolated package apply/restore all passed.
    Final log: `artifacts/cursor-widget-summary-delivery-gate.log`.
  - Real-account receipt and installed-app update behavior are not exercised by these synthetic
    presentation checks. No main merge, release or installed-app replacement is authorized here.

- Cursor integer tray digits (unreleased, 2026-09-21):
  - Only the Cursor notification-icon glyph rounds to a whole percentage, using the same
    midpoint-away-from-zero rule as Codex. Both number and ring styles display `76.9` as
    `77`, keeping the digits legible in the native 16-pixel slot. Unknown remains `?`.
  - The source percentage, ring arc, danger threshold, popup/widget/tooltip precision,
    provider queries and storage are unchanged. Existing Codex and Claude glyphs retain
    their previous behavior. No installed app is replaced by these checks.
  - Focused production rendering passed **183 icon cases** across 16/24/32 pixels,
    both styles and both taskbar tones. Pixel comparisons cover fractional/midpoint
    rounding, 0/100, 99.6 rounding to 100 without changing its danger color, and unknown.
    Separate checks retain the fractional arc and popup/widget/tooltip text. The initial
    new test incorrectly expected a blue arc at 0%; correcting that expectation passed.
    The native-size Cursor contact sheet was visually inspected and saved in
    `docs/images/cursor-tray-icons.png`; export: `artifacts/cursor-tray-integer`.
  - Final `dev-run.ps1 -NoLaunch` passed once (5m 30s): **1,647 unit tests**, the full
    WPF suite including all 183 icon cases, script/desktop-instance regressions,
    single-file publish, published receiver checks and isolated package apply/restore.
    Log: `artifacts/cursor-tray-integer-full-gate.log`. No real-account query was needed.

- Cursor Plan & Usage wording (unreleased, 2026-09-20):
  - Display-only mapping: `cursor-auto` is Cursor Models / Monthly, `cursor-api` is
    Other Models / Monthly, and `cursor-sand` is Grok Bot / Weekly. The official names
    remain English in both locales; cadence and usage wording are localized. The large
    ring names its represented allowance and whether the usage is monthly or weekly.
  - Account cards, popup, tray and widget share the same label mapping. Cursor popup and
    widget values sit below their labels, avoiding overlap with the longer official names.
    Native tray text keeps the actual update timestamp and prioritizes the three named
    allowances over optional spending budgets within its existing 127-character limit.
  - Internal identifiers, account registry/cache versions, credentials, requests, quota
    arithmetic, source reset times and ring selection are unchanged. Codex and Claude
    keep their existing labels and row layout. Unknown values remain unknown.
  - Focused production WPF checks cover EN/KO, Dark/Light/System and 80/100/150% zoom,
    including each of the three named allowances in the large ring, label/value bounds,
    and account-card wrapping. Reviewed previews use synthetic `example.invalid` accounts.
    Preview output: `artifacts/cursor-naming-ui`.
  - `dev-run.ps1 -NoLaunch` passed once on the final production code (4m 19s): all
    **1,647 unit tests**, the full WPF suite, desktop-instance/script checks, single-file
    publish, production Claude receiver checks and isolated package apply/restore.
    Log: `artifacts/cursor-naming-full-gate.log`. A subsequent test-only timezone fix
    passed all 13 naming tests; it checks the actual local timestamp rather than a fixed
    calendar date. All 12 affected EN/KO Dark/Light documentation previews were inspected.
  - No real-account request, main merge, release or installed-app replacement is part of
    this wording change. Synthetic rendering does not establish real-account compatibility
    or installed-update behavior; those are outside this presentation-only verification.

- Cursor review follow-up to `f84df8d` (unreleased, 2026-09-20):
  - Identity mismatch still hides every quota, but the provider now retains the last attempt
    through cache reconciliation and restart. An interrupted mismatch cache commit uses the
    marker's newer attempt time, so reopening the popup cannot bypass the automatic interval.
  - Sand/Grok failure and retry deadlines are separate from the monthly response. A fresh
    monthly sample remains Available; only Sand waits for its retry deadline, including after
    restart. Older Grok values are omitted rather than assigned a new monthly timestamp.
    The detailed popup explains optional failure; the monthly popup/tray/widget status stays
    Updated. Monthly failures still preserve last-good values and their original timestamp.
  - Usage-cache v2 reads legacy v1 and migrates its coupled Sand failure/backoff metadata
    without changing the receipt time. Rolling back to the original Cursor build can require
    a new usage query because that older reader cannot parse v2 usage caches. This does not
    migrate or delete account bindings or the account registry.
  - Registry component coverage checks v1/v2 upgrades, v3 markers on primary/backup,
    rejection of stale v2 saves, corrupt-primary/backup recovery and later save preservation.
    The initial v3 transition deliberately retains the previous-good profile set in the
    backup: primary damage before the next save may lose the just-added Cursor registry
    reference, while its profile files remain on disk. This is not a claim of seamless
    operation in a pre-Cursor executable; those older readers reject v3.
  - Local verification: `dev-run.ps1 -NoLaunch` passed once on the final production code
    (4m 35s): **1,634 unit tests**, Release build, desktop-instance and script regressions,
    the complete WPF suite, single-file publish, production Claude receivers, packaging and
    isolated package apply/restore with unchanged external data. The focused Cursor run
    before the last added cases passed 61 tests. Logs: `artifacts/cursor-review-full-gate.log`.
  - `tests/scripts/Verify-CursorRegistryCompatibility.ps1` compiles the unchanged account
    store from pre-Cursor commit `36dcf1fdee0cd05381b323886744d999c8f1f567` with minimal
    matching type fixtures. The actual historical reader accepted a valid v2 baseline,
    rejected v3 primary and backup fallback, and preserved the synthetic registry,
    settings, Codex cache and Claude/Cursor binding/cache files byte for byte. This is a
    storage-component check, not execution of the whole old app. Log:
    `artifacts/cursor-review-registry-compat.log`.
  - `--cursor-ui artifacts/cursor-review-previews` passed for synthetic production views
    in EN/KO and Dark/Light/System. Visual review confirmed the optional Grok explanation,
    fresh monthly values and original update time in English dark and Korean light popup
    and widget previews. No real credentials or account responses were used in this follow-up.
  - Actual existing-install v2-to-v3 update and pre-Cursor binary rollback are not verified
    end to end. `Verify-InstalledUpdate.ps1` cannot isolate this working user's data root,
    registry, mutex or shortcuts, so it was not run here. Isolated store/package checks are
    component evidence only. No main merge, release or installed-app replacement was made.

- Cursor integration (unreleased, 2026-09-20):
  - The existing provider/account-service boundary now connects the signed-in Windows
    Cursor account without token copying. It verifies the server identity before usage,
    persists only a binding hash and projected quotas, and neither renews credentials nor
    reads history/browser cookies. Registry version 3 retains Codex/Claude profiles and
    upgrades the backup version before the primary to protect against older builds.
  - Auto/API percentages remain separate from legacy dollar accounting. On-demand/team
    budgets and Grok keep their own rows. Missing values stay unknown; disabled allowances
    show Off. Popup, native tray tooltip and widget show the original successful response
    time. The native tooltip respects its 127-character limit.
  - Deterministic tests cover exact-key SQLite reads, bounded/authenticated HTTP,
    optional-source failure, unknown/zero/disabled values, account mismatch, retry delay,
    cancellation, restart, corrupted cache recovery, interrupted connection writes and
    disconnect during an in-flight query. Mismatch cannot recover an old quota through a
    newer cache, a backup or a cache write failure.
  - The initial unit/WPF runs caught a shared-widget/account-card regression: filtering
    out windows without known values also removed an existing Codex unknown-period row.
    Restoring every supplied period and the original Codex/Claude card policy fixed it.
    A new restart test also needed sequence comparison after JSON restored an array as
    a list. The focused Cursor/widget check passed all 67 cases, and the affected Codex
    WPF check passed 144 renders.
    The period-control suite now targets Codex/Claude explicitly (108 renders); Cursor
    has named allowances rather than five-hour/weekly controls, covered by its own suite.
  - Final local evidence: all **1,616 unit tests passed** in `dev-run.ps1 -NoLaunch`.
    After the WPF-only fixes, `dev-run.ps1 -NoLaunch -Fast` reused that unchanged unit
    suite and passed Release compile, desktop-instance checks, script regressions,
    the entire WPF suite, single-file publish, published Claude receiver checks,
    Velopack packaging and isolated package/update/rollback verification (2m 51.7s).
    No installed app was replaced or launched. Local logs are
    `artifacts/cursor-full-gate-final.log` and `artifacts/cursor-verified-gate.log`.
  - Production WPF checks and visual review cover EN/KO, Dark/Light and the local System
    theme. Checked-in Cursor images use synthetic profiles, including explicit unknown
    and monetary assertions; they are not evidence of a real account.
  - Real read-only compatibility was verified separately with Cursor 3.21.13 on Windows.
    Native and web account/usage routes returned HTTP 200. The compiled production .NET
    probe at 12:35 UTC verified identity and returned four separate quota rows, three known
    percentages and four reset timestamps, including a successful optional Grok request.
    It wrote no account, binding or cache and emitted no credentials or raw account data.
    See [Cursor research](CURSOR.md) for endpoints, semantics and CodexBar references.
  - Not verified with real accounts: team/enterprise, trial-only and legacy request plans.
    Team/trial parsing uses synthetic upstream-shaped fixtures; the legacy request route
    is not implemented. Custom Cursor user-data directories are not searched.
  - Installed-app setup/update/removal E2E is not run on this working Windows profile:
    it requires a disposable VM/user and modifies real installation/registry state.
    Local packaging/receiver checks do not establish installed-update compatibility.

- Setup installer log retention, Restart Manager query outcomes, and a withdrawn timing claim
  (unreleased):
  - **Log fallback was inside the directory the run deletes.** When the default log location
    could not be used, `PrepareLogPath` fell back to a file under the per-run work directory,
    and `Install`'s `finally` deletes that directory whole. A failure caused by the install
    target therefore still lost the log explaining it — the case the fallback existed for. The
    path choice now lives in `SetupLogPaths`, every candidate is outside both the install
    target and the work directory, and the chosen path is proven writable before the engine
    starts. An explicit `--log` is still the only candidate when one is given, and when nothing
    is writable the engine runs without `--log` and the result reports that no log exists
    rather than naming one that does not. `SetupLogPathTests` drives the production code with
    the write probe injected; restoring the old in-work fallback fails
    `NoCandidateIsInsideAPerRunWorkDirectory` with the offending path.
  - **"Could not ask" read as "nobody holds it".** Every Restart Manager failure — interop
    unavailable, `RmStartSession`, `RmRegisterResources`, `RmGetList`, and a second
    `ERROR_MORE_DATA` — returned the same empty array as a clean "none", and
    `Wait-InstallDesktopReleased` used an empty result as its success condition. A caller that
    asked for the install-root check could therefore walk past a directory whose state was
    never confirmed. The query now returns one of three outcomes: queried with no holder,
    queried with holders, or unknown with the API and its error code. The wait treats unknown
    as not-yet-released and reports why; `ERROR_MORE_DATA` is retried with the reported size a
    bounded number of times and then returns unknown rather than looping or claiming none.
    Sessions are ended on both paths, and nothing asks any process to close or restart.
    Restoring the old "empty means free" condition fails the injected-failure cases.
  - A queried result with no holders means Restart Manager reported none. It is not a
    guarantee that the directory can be renamed: this API reports the holders it knows about,
    not every possible handle.
  - **Withdrawn: the 5.1 s reading.** Run
    [35395590182](https://github.com/frozenvoice/cyclearc/actions/runs/35395590182) logged
    `Desktop released its installation after 5.1s`, and the same-version repair then succeeded.
    That was previously written up as proof that the installation stays locked for about five
    seconds after the desktop exits, that this is what caused the earlier rename error 5, and
    that the fix is therefore confirmed. None of that follows. `ElapsedSeconds` is the whole
    runtime of `Wait-InstallDesktopReleased`, which in that run included, for the first time,
    listing the installation's files and querying Restart Manager. That run recorded no holder
    observations, so whether the 5.1 s was spent waiting for a holder or performing the query
    itself cannot be told apart from what was logged. The opposite claim — that the query is
    simply slow — is equally unsupported. What can be said: the wait took 5.1 s in that run and
    the repair that followed succeeded. The cause of the earlier rename failure, and the
    identity of any holder, remain undetermined. The diagnostics are in place, so a future run
    that does observe a holder will say so.

- Desktop-instance shutdown-report race, release asset lists and live build-local progress (unreleased):
  - **Correction to the previous entry.** The earlier note said the reported failure was a
    child that did not write `first.jsonl` within 10 seconds. The user's stack does not
    show that. It was `WaitForReport(...)` at `DesktopInstanceProcessChecks.cs:399` called
    from `Run()` at line 74, and at that commit (`beea096`) line 74 was
    `WaitForReport(first.ReportPath, report => report.State == "shutdown", first.Process)`.
    So the child had already reported ready, answered status and activate, and returned a
    successful shutdown response; the wait that expired was the one for the *shutdown*
    report. Startup delay, Defender and machine load are not established as the cause by
    that log, and are not claimed here. Widening the process budget to 30 seconds remains a
    reasonable budget change, but it is not a fix for what the stack shows.
  - **Reproduced defect (report file read/write race).** The parent read reports with
    `File.ReadLines`, which holds `FileShare.Read` for the life of the enumeration and
    therefore refuses the child's `FileAccess.Write` open. The child's shutdown callback ran
    `Report(...)` before `stop.TrySetResult()`, and `DesktopInstanceServer` flushes the
    acknowledgement *before* invoking the callback and then swallows callback exceptions
    (`InvokeCallbackAsync`). A denied append therefore produced: successful shutdown
    response → lost report → no stop signal → child alive → parent waits out its budget.
    `ChildReportFileTests.LegacyReadLinesEnumeration_RefusesTheChildsAppendOpen` reproduces
    the denial against a live `File.ReadLines` enumerator rather than asserting on source text.
  - **Fix.** Report reads and appends go through one `ChildReportFile` helper:
    `FileShare.ReadWrite | Delete` both ways, records exposed only once their newline has
    landed (decoding stops at the last newline, so a torn UTF-8 sequence never reaches a
    record), and a bounded retry for a transient sharing denial that still throws rather
    than reporting success. The child now wraps each report: a failure is written to stderr
    with the exception, recorded, and the stop signal is released so the child exits with a
    distinct code 6 instead of hanging. The shutdown report is still required — a successful
    shutdown response alone never passes the check, and no `finally` converts a failure to
    success. The production IPC ack/shutdown contract is unchanged.
  - **Before/after.** With the child guard removed, the new `RunLostShutdownReportCheck`
    scenario reproduces the original symptom exactly: `--desktop-instance` fails after
    31.5 s with "A child that could not write its shutdown report kept waiting for a stop
    signal instead of exiting." With the guard, the whole `--desktop-instance` suite passes
    in 1.7 s. Seven `ChildReportFileTests` cases cover the shared-mode overlap, a withheld
    partial record, a truncated multi-byte sequence, a surfaced write failure and a
    200-record interleave driven by a synchronisation point rather than by repetition.
  - **Release asset lists.** `Get-ExpectedReleaseAssetNames` returned four names and was
    also used as the *allow* list for an existing release, while packaging accepts
    `assets.<channel>.json` and `RELEASES` as ordinary outputs. A real 0.6.0 package
    contains all six. Required and allowed are now separate
    (`Get-OptionalReleaseAssetNames`, `Get-AllowedReleaseAssetNames`); the remote name gate
    uses the allow list, and the CI-artifact check applies the same required-plus-optional
    rule `Package.ps1` applies to its own output, so an unexpected file is still refused.
    Checksum, size and GitHub digest verification, the public-release edit refusal and the
    draft-continuation behaviour are unchanged. Before the fix, a six-file draft failed
    preflight with "Release contains unexpected assets; refusing to delete them:
    assets.win.json, RELEASES"; after it, the same fixture returns `Preflight`, and the
    matching public release returns `AlreadyComplete`.
  - `Release.Tests.ps1` now drives `Invoke-Release -Preflight` end to end with only
    `Invoke-NativeCommand` replaced, using a representative release response and a real
    staged artifact: six-file draft, six-file public (AlreadyComplete), four-file package,
    stray artifact file, stray release asset, public release missing a required file, build
    output missing a required file, wrong digest and wrong size. Every case asserts that no
    tag, draft, upload or publish command was issued. `Assert-FullPackageFileVersion` is the
    one stub, because a fixture cannot carry real PE version metadata; that check has its
    own coverage. No GitHub release was created or modified.
  - **Live build-local progress.** `Invoke-ExternalProcess` captured dev-run's stdout to a
    file and only read it back after `WaitForExit`, so the console was silent for the whole
    run. It now streams the stage lines out of the capture file while the child runs: the
    capture handle shares reads and is unbuffered, a 250 ms poll interval blocks in
    `WaitForExit` rather than spinning, a stateful UTF-8 decoder and a retained partial line
    keep a split character or line from being mangled or repeated, and each completed stage
    prints once. dev-run's cumulative stamp and the stage's own cost are printed as separate
    labelled numbers (`dev-run 00:02.5 elapsed | restore passed (stage took 00:02.4)`). The
    overall timeout, both-stream draining and the failure log tails are unchanged; a
    progress-read failure is reported as its own warning and falls back to the captured
    dump rather than being hidden or blamed on the build.
  - Regression: a synthetic child announces two stages and then blocks until a watcher
    confirms the in-flight stage is already on the parent console; the child is released
    only after that, so an end-of-run dump cannot pass. Without `-StreamProgress` the same
    test fails with "the parent console never showed the running stage". Split-UTF-8 and
    progress-fault cases are covered separately, alongside the existing 1 MB stderr flood
    and hanging-child timeout checks.
  - **Two further defects, found by Windows CI on `e39892d` and fixed.**
    - *Exit checked against a stale read.* Both report waits read the report file and only
      then check `HasExited`, so a child that writes its record and exits in that gap was
      reported as having exited without one. The push run failed exactly that way while the
      pull_request run on the same SHA passed — the failure message itself printed the race
      loser's `{"state":"busy","pid":8656}` from the file it had just called empty. An
      observed exit is now decisive only after a fresh look still finds nothing, in both
      `RunFirstLaunchRace` and `ChildProcessReportWait.WaitFor`.
      `WaitFor_ReturnsARecordThatLandedBetweenTheMatchAndTheExitCheck` makes the record
      appear in exactly that gap rather than waiting for a real child to hit it; without the
      fix it fails with the same "exited before" message CI produced.
      `WaitFor_StillFailsWhenAnExitedChildLeftNoRecord` keeps a genuinely empty exit a failure.
    - *Nested stage lines streamed as this run's progress.* The live-progress filter matched
      any `[mm:ss.d] name` line, but dev-run's `release-guard` and `build-local-regression`
      stages run nested scripts that print stage lines of that same shape from their own
      synthetic runs. The real `build-local.cmd` run showed nested stages interleaved with
      dev-run's own and reported `package-verify` passed eight times. dev-run now emits a
      `##dev-run##` marker alongside its unchanged human-readable line, and only that marker
      is streamed. The regression fixture emits both shapes and asserts the nested one is
      not reported. This was caught by the new entry-point assertion, not by a person
      reading the log.
  - **Timing claims.** The earlier "build 27 s + 4 s check, so a failure is known within
    30 s" framing is withdrawn: 4 s was a *passing* check, and tooling/restore time and a
    failing check's own timeout budget are not in it. The verifiable improvement is only
    that `--desktop-instance` now runs before the full unit suite and the rest of UiSmoke.
  - Verification: `dotnet test --filter ChildReportFileTests` (7 passed), `--desktop-instance`
    UiSmoke (passes; fails in 31.5 s with the guard removed), `tests/Release.Tests.ps1`,
    `tests/BuildLocal.Tests.ps1` (30 PASS), and the full `dev-run.ps1 -NoLaunch` gate through
    package-verify on this machine. The real `build-local.cmd` entry point runs only on the
    disposable Windows runner in the build-local entry point workflow; this developer machine
    is a working profile, so it was not run here.
  - Real entry point, run
    [35357386422](https://github.com/frozenvoice/cyclearc/actions/runs/35357386422) on
    `719d9a183aee9bce1e4f424c6f1131bb65ca3b2a`: passed. It drove `cmd /c build-local.cmd`
    with nothing injected — real `dev-run.ps1`, real `CycleArc-Setup.exe`, real managed
    install under `%LOCALAPPDATA%\CycleArc`. Build A installed and answered as the managed
    build (`3A0F588B…`, PID 9192); build B installed over it at the same version with
    different content (`817D58D6…`, PID 8076) and A's process was gone. A deliberately broken
    build then exited 1 through CMD at `Stage: build`, carried the failing sub-stage, the real
    compiler error and the captured log path to the CMD window, and left B still running and
    unchanged. The stages shown live in that CMD console were exactly dev-run's own thirteen —
    preflight, release-guard, restore, tool-restore, build, ui-smoke-desktop-instance,
    local-install-regression, build-local-regression, unit-test, ui-smoke-full, publish,
    package, package-verify — with no nested run's stages and none reported passed twice.
    The two earlier runs of this workflow, `35355737192` and `35355980076`, are what surfaced
    the nested-stage defect; they are not evidence for the fixed code.
- Desktop instance UiSmoke wait budget and fail-fast local gate (unreleased):
  `DesktopInstanceProcessChecks` allowed 10 seconds for a child report under
  `build-local.cmd` / `dev-run.ps1 -NoLaunch`, while the same `--desktop-instance` check
  passed immediately afterwards on its own. **Corrected:** this entry originally attributed
  the reported failure to a slow child that could not write `first.jsonl` in time. The
  user's stack does not support that — see the shutdown-report entry below for what the
  line numbers actually show. The budget change stands on its own as a budget change, not
  as the diagnosis. The process wait is now 30 seconds and stays separate from the
  3-second IPC request timeout. Redirected child stdout/stderr are drained asynchronously with a
  32 KiB snapshot; a wait timeout includes pid, HasExited, exit code when
  known, command line, both streams and the current report file, and the test still
  stops only the children it started. `DesktopInstanceProcessWaitTests` covers a
  synthetic child that becomes ready after the old 10-second budget, a real
  timeout whose message keeps stdout/stderr/pid/command, and a 64 KiB stderr flood
  that must not stall the wait. There is no retry-to-green.
  The local/CI gate is now fail-fast: after Release compile it runs
  `--desktop-instance` before LocalInstall/BuildLocal regressions, the unit suite
  and the rest of UiSmoke. Empty-args UiSmoke no longer repeats that process
  check. Each `dev-run` step prints `[mm:ss.f]` elapsed time and `Failed at:`.
  `Invoke-ExternalProcess` copies `dev-run` stdout/stderr to
  `artifacts/build-local/dev-run.out.log` and `dev-run.err.log` with a bounded
  drain; the child sub-stage is stored in `dev-run.stage` so a UiSmoke timeout is
  reported as `ui-smoke-desktop-instance` rather than `Stage: build`. A failed
  gate prints a tail and `last-failure.txt` includes `Failed at`, `Child log` and
  the captured stderr, ending with a short Stage/Check/Cause/Child exit/Details
  summary read only from that run's child logs. Successful runs print the timing lines instead of dumping
  those logs. `scripts/Release.ps1 -Preflight` runs local, package and remote
  verification without creating tags, drafts or uploads; publish does not start a
  new build, test or packaging run. Linux can run
  `DesktopInstanceProcessWaitTests`, `tests/BuildLocal.Tests.ps1` and
  `tests/Release.Tests.ps1`. Windows CI is the executable/UiSmoke proof; this
  environment cannot build the WPF smoke project. `build-local.cmd` end-to-end
  and `Verify-InstalledUpdate.ps1` were not run here.
- Widget bind applies the arranged HWND size (unreleased): `FloatingWidget.BindAccounts` now
  calls the existing Relayout path when the arranged DIP size changed, so
  `FloatingWidgetController.Update()` grows or shrinks the same native window when accounts,
  period lines or status text change. Unchanged numbers skip a native resize. A drag defers
  that apply until pointer release. UiSmoke `BindingResizesTheShownWindow` drives 3→5→1→3
  through `Window.Show()` and `Update()` without calling Relayout/ApplyNativeSize after Update.
- One-click managed install (unreleased): root `build-local.cmd` runs `scripts/Build-Local.ps1`,
  which invokes `dev-run.ps1 -NoLaunch` in a separate `pwsh` process, then installs the
  produced `CycleArc-Setup.exe` with Velopack `--silent` (and `--installto` only for a
  non-default existing InstallLocation). Success requires `current\CycleArc.exe` SHA-256 to
  match this publish. `tests/BuildLocal.Tests.ps1` covers failed build (no Setup), leftover
  Setup refusal, same-version hash mismatch, Setup failure, lock overlap and paths with
  spaces. Real Setup.exe replacement against a developer profile was not run here.
- build-local.cmd double-click failures (unreleased): three defects that stopped the run before
  the build began or hid a stall.
  - `Invoke-BuildLocal` assigned the `dev-run.ps1` path to `$devRun`, which is the
    `[scriptblock]$DevRun` parameter under PowerShell's case-insensitive variable names, so the
    default branch failed with "Cannot convert ... System.String ... to ...ScriptBlock" before
    any build step ran. The path now uses `$devRunPath`; the type constraint is unchanged and no
    `Invoke-Expression` or coercion was added. Every earlier test injected `-DevRun`, so
    `tests/BuildLocal.Tests.ps1` now drives the default branch against a real `dev-run.ps1` for
    both success and a nonzero exit, and an AST check fails any local that shadows a parameter
    by spelling in `Build-Local.ps1`, `LocalInstall.ps1`, `Package.ps1` and `dev-run.ps1`.
  - `Invoke-WindowedProcess` always passed `-WorkingDirectory`, which `Start-Process` rejects
    when it is empty, and the ordinary Setup call named no directory. The parameter is now
    omitted when unset, a named directory must exist, the installer runs in its own directory,
    and the process object is still disposed and its exit code returned. Covered with real
    external processes, including a working directory containing spaces and Hangul.
  - `Invoke-DesktopStatus` / `Invoke-DesktopShutdown` called `ReadToEnd()` before
    `WaitForExit(timeout)`, so a stalled probe or a full stderr pipe never reached the timeout
    check. Both streams are now read concurrently, the wait comes first, output collection has
    its own budget, and only the probe process this script started is stopped; the cause, step
    and streams are appended to `artifacts/build-local/desktop-ipc.log`. Verified that the old
    ordering hangs indefinitely on a 1 MB stderr writer, and that the new code reports a
    timeout, kills only the probe, returns the status past 1 MB of stderr, and bounds output
    collection when a leftover child holds the pipe open.
  - Failure guidance now follows the stage the run reached (`preflight`, `build`, `package`,
    `stop-desktop`, `install`, `verify-install`, `start`). `build-local.cmd` prints
    `artifacts\build-local\last-failure.txt` instead of claiming the previous installation
    survived, and a failure after Setup.exe started says so.
  - `scripts/Verify-BuildLocalEntryPoint.ps1 -ConfirmDisposableEnvironment` and the
    `Windows build-local entry point` workflow run the real CMD entry point on a discarded
    GitHub-hosted runner. Run 35299780569 on a clean windows-latest runner (no pre-existing
    installation, data root, uninstall entry or CycleArc process) passed:
    - Build A: `cmd /c build-local.cmd` with no arguments and no injected scriptblocks ran
      `pwsh -NoProfile -File dev-run.ps1 -NoLaunch`, published `0.6.0.0` at SHA-256
      `569D223A7721C2ADE2A54D70876D935FC956BDD87EA87E3623CCA9E82E6B5B22`, started the packaged
      `CycleArc-Setup.exe --silent`, and left `%LOCALAPPDATA%\CycleArc\current\CycleArc.exe`
      at that same hash with the desktop ready as PID 7932.
    - Build B: the same entry point with one source file changed, so the version number stayed
      `0.6.0.0` while the executable became
      `F565F21405CEACAE2294066CB4792026950B28F5BFF91BADD0C9BC2CBDC4B34E`. It stopped PID 7932
      over desktop IPC before starting Setup.exe, and the installed `current\CycleArc.exe`
      then matched build B with a new desktop at PID 1444, verified to be under the managed
      install root rather than the development location. Running one Setup.exe twice would not
      have shown this; the two packages differed at the same version number.
    - Failure: a deliberately broken source file made `dev-run.ps1 -NoLaunch` exit 1. CMD
      received exit 1 and printed `Stage: build` with the real cause, the running installation
      was neither stopped nor replaced, and PID 1444 was still serving build B afterwards.
    Not run: this was never executed on a developer profile, and no failure injection or
    install/remove cycling was done there. `-Fast` was used for build B, so its unit suite came
    from build A's run. The workflow is `workflow_dispatch` only, which GitHub offers once the
    file is on the default branch; until then it has to be dispatched from a branch that
    triggers it.
  - `managed-setup-install` same-version repair (unreleased): the job ran `--desktop-shutdown`
    and started `Setup.exe` again immediately, checking only the shutdown command's exit code.
    It failed twice on `c5212bc` (run 35300856288, attempts 2 and 3) and passed on `3d64f19`,
    whose sources are identical, so it is a race rather than a code regression -- an earlier
    note in this session calling it intermittent was withdrawn once it reproduced.
    - Root cause, from the two captured `setup-repair.log` files: Velopack failed renaming the
      existing CycleArc directory with Windows error 5 (access denied). Something still held
      that directory. An earlier claim in this session that the single-instance mutex was the
      cause was not supported by those logs and is withdrawn.
    - The job now calls `Wait-InstallDesktopReleased` before repairing, which waits for the
      recorded desktop PID to exit and the single-instance mutex to be released. Both are
      necessary preconditions for replacing a live installation, and neither proves the
      directory can actually be renamed -- a handle this check cannot see can still deny it.
      The wait narrows the window; it does not establish or remove the cause.
    - A wait that times out throws and the job fails without starting `Setup.exe`, rather than
      running the installer over an installation that has not been released. It observes only
      and never terminates the desktop. `tests/LocalInstall.Tests.ps1` covers the released
      case, a still-held mutex (message names the mutex and says the installer was not
      started), and a still-running PID (message names the PID, and the process is verified to
      be left alive).
    - `setup.log` and `setup-repair.log` are printed to the job output on failure, because the
      artifact download was not reachable from the environment that diagnosed this and the
      cause was invisible without them. The job stays enabled; nothing here disables a check to
      hide the failure.

- Removal cleanup and installed-app update verification (unreleased, 2026-09-17):
  - Claude callbacks are now removed with the installation. `InstalledApp` registers Velopack's
    `OnBeforeUninstallFastCallback`, which runs `ClaudeUninstallCleanup` from the installed
    `current\CycleArc.exe`. Verified against Velopack 1.2.0: the uninstall command stops the app,
    runs `--veloapp-uninstall <version>` with a 60-second timeout, discards the result and then
    deletes the installation root, so the cleanup is time-boxed (20 seconds), never throws and
    never tries to cancel or retry removal.
  - Ownership for removal is stricter than for disconnection: `RestoreOwnedAsync` restores a
    statusLine wrapper or StopFailure hook only when the decoded wrapper matches byte for byte,
    names the profile, names the same configuration directory **and** names an executable inside
    the installation being removed. Disconnection keeps its existing profile-scoped behavior.
  - Accounts, settings, quota caches, connection bindings and Claude/Codex credentials are read
    but never rewritten or deleted, and the data root is not created when it does not exist.
    A receipt at `%LOCALAPPDATA%\ProMeter\claude-uninstall-cleanup.json` records per-profile
    outcomes; an incomplete or failed run is never recorded as completed, and it stores no
    command text, payload or address.
  - `ClaudeUninstallCleanupTests` covers an absent and a present previous statusLine, a statusLine
    the person replaced after connecting, another tool's hooks and unrelated properties, several
    profiles with a second installation's connection, a wrapper already migrated to a newer
    installation, damaged settings, a settings file held by another process, an unreadable
    connection record, repeated cleanup, installation-root ownership including a similarly named
    neighbour, and receipt privacy.
  - `scripts/Verify-InstalledUpdate.ps1` adds the missing installed-app end-to-end verification:
    three test builds with different versions and executable hashes (not an `sq.version` rewrite),
    a real `Setup.exe` installation, an update driven through the production update window,
    coordinator, Velopack client, supervisor and `Update.exe`, readiness confirmed over the
    desktop IPC status, a deliberate build that quits before readiness to exercise supervisor
    recovery, the installed Claude callback executed with synthetic input after each phase, and a
    real removal followed by the restoration and preservation checks. The failure injection and
    the isolated local feed exist only in the `CYCLEARC_TEST_E2E` / `CYCLEARC_TEST_FAIL_STARTUP`
    build flavours and are never compiled into a shipped build; HTTPS enforcement and package
    verification are unchanged.
  - Nothing was built or run in the environment that produced this change: a Linux container with
    no .NET SDK, whose egress policy blocks the SDK download host. Windows CI ran it instead.
    Run 162 on `76a5a24` passed every step: Release guard tests, `dotnet build CycleArc.sln -c
    Release`, the full `dotnet test` suite including the new `ClaudeUninstallCleanupTests`,
    production WPF checks, installer recovery tests, the single-file publish and its artifact
    assertion, the published Claude statusLine receiver, Velopack packaging and the packaged
    update validation. The first attempt (run 160) failed to compile, which is how the UiSmoke
    name collision and the blocking test call were found and fixed.
  - Review follow-up, two defects found by reading the added branches rather than by running
    Windows removal. First, the new profile projection returned an empty list both when a data
    root held no Claude profiles and when the account registry and its backup could not be read,
    so an unreadable registry was cleaned as "nothing to do", left the dead callback in place and
    wrote no receipt at all. `CodexAccountStore.ReadClaudeProfiles` now reports whether the
    registry could be read — absent files mean no accounts, unreadable files mean unknown — and
    the report carries an `IncompleteReason` (`InstallationRootUnusable`, `AccountsUnavailable`,
    `Interrupted`), so an unconfirmed list is recorded as incomplete with its cause. Receipt
    schema version 2. Regression tests cover a damaged registry and backup, a registry held open
    by another process, and an absent registry as a genuine empty list.
  - Second, the test-only update driver was read from an environment variable that the recovery
    helper and the desktop it restarts inherit, so a restored desktop would immediately apply the
    same failing update again and the recovery assertions would race that retry. The instruction
    is now consumed once, before anything can inherit it. Test-only build flavour; no shipped
    build contains that code, and no production update happens without a person approving it.
  - CI now compiles `CYCLEARC_TEST_E2E` and `CYCLEARC_TEST_FAIL_STARTUP` into a throwaway output,
    so the test-only code is type-checked on every push instead of first failing when someone runs
    the installed-app verification. It paid for itself immediately: both the new step and
    `Verify-InstalledUpdate.ps1` passed the two constants separated by a bare semicolon, which
    MSBuild reads as the end of the property (`MSB1006: Property is not valid`), so the failure
    build could never have been produced. Both now use the escaped `%3B`. Compilation is still not
    execution: it proves those branches build, not that the installed update, recovery or removal
    works.
  - Executed end to end on a GitHub-hosted `windows-latest` runner by the `Windows installed E2E`
    workflow, first passing on 2026-09-17 at 06:47 UTC (`8a37d22`, run 14). It runs on request
    only, from the Actions tab against a chosen branch, because it installs and removes a real
    installation, and passed again that way on the merged tree (`4208e6e`, run 16). The check that
    runs the installed callback now waits two minutes rather than twenty seconds: that callback is
    the first launch of a freshly installed self-contained single-file build, which unpacks its
    native libraries before reading input, and on a cold runner that outran the old budget. What that run actually
    did, in order: packaged three genuinely different builds (9.9.1 / 9.9.2 / 9.9.3, distinct file
    versions and distinct executable hashes, not an `sq.version` rewrite); installed 9.9.1 with its
    real `Setup.exe --silent`, which registered the `CycleArc` uninstall entry and both shortcuts;
    seeded a synthetic Claude connection through the production stores and ran the installed
    callback; drove the in-app update to 9.9.2 through the production coordinator, client and
    supervisor (pid 6852 → pid 2936, installed hash matching build B); applied 9.9.3, a build that
    quits before readiness, and watched the supervisor detect it and restore 9.9.2 (marker
    `completed: restored`, one desktop running the installed executable afterwards); then removed
    the installation with `Update.exe --uninstall --silent` and confirmed the Claude cleanup
    receipt `Completed: true, Inspected 1, Restored 1, Failed 0`, the accounts registry and Claude
    connection record unchanged, the data root still present and the shortcuts gone.
  - The failed-start scenario found a real defect before it passed: recovery abandoned the restore
    on Windows' first refusal to rename `current`, leaving an applied update with no working
    installation. `UpdateRecoverySnapshot` now retries those renames and the root-file copies for
    up to thirty seconds, and the supervisor records why a recovery failed beside the retained copy.
  - What this does not establish: installer packages remain unsigned; the update feed is a local
    directory, so no production release or GitHub feed was exercised; the Claude account is
    synthetic, so nothing here is evidence of live subscription usage; and the runner is a fresh
    throwaway user, so it says nothing about an installation that shares a machine with someone's
    real profile. For that, run
    `pwsh -NoProfile -File ./scripts/Verify-InstalledUpdate.ps1 -ConfirmDisposableEnvironment`
    on a disposable Windows VM or throwaway user.
  - Known limits of the new script: it cannot isolate the data root, the single-instance mutex,
    the desktop IPC pipe, the recovery root, the uninstall registry entry or shortcuts, so it
    refuses to run without `-ConfirmDisposableEnvironment` and when it finds an existing
    installation, data root or running CycleArc. Shortcut checks report what the current packaging
    configuration actually created rather than assuming one exists.

- Windows installer and in-app updates (0.6.0, 2026-09-17):
  - The final `dev-run.ps1 -NoLaunch` passed: 1,436 unit tests, all production WPF
    checks, 15 legacy installer scenarios, process/lease/shutdown checks, built and
    published Claude receivers, self-contained publish and Velopack packaging.
    Release build warnings/errors: zero. The actual running 0.5.9 installation was
    preserved; no real account or credential was used for these checks.
  - The production adapter discovered the generated stable feed, repaired a damaged
    cached full package, verified SHA-256 and size, rejected a same-size modification
    made after download, and recovered through explicit retry. Separate synthetic
    ProMeter settings/account sentinels remained unchanged.
  - Real Velopack `Update.exe` applied the full package in a disposable `.portable`
    installation. The prior manifest version was synthetic 0.5.9 with the current
    production binary; this is a filesystem upgrade fixture, not an installed 0.5.9
    to 0.6.0 end-to-end desktop session. The resulting manifest and executable hash
    matched the package. The external recovery snapshot restored the prior tree,
    marker, updater and launcher while its executable was held open for reading.
  - Recovery regressions cover missing/partial current, tampered/extra snapshot files,
    path redirects, size/count/depth limits, activation failure, root-file rollback,
    initial readiness failure, inability to stop the failed desktop, and failure to
    restart the previous desktop. Failed recovery retains the external snapshot.
  - Update views passed EN/KO and Dark/Light layout checks; four production previews
    were visually inspected. Opening/checking never downloads or applies implicitly;
    download requires a separate restart action. Cancellation waits for cleanup even
    after the window closes, and the app includes that operation in shutdown waiting.
  - Exact owned Claude wrappers migrate only after matching authenticated bindings,
    including missing old binaries; unrelated settings, prior statusLine output,
    binding generation and profile data are preserved. Malformed recovery-helper
    invocations exit before normal desktop or account initialization.
  - `Setup.exe` was packaged, not executed against the real Windows profile. Its
    registry/shortcut installation needs a disposable Windows profile for independent
    end-to-end install testing. Packages are unsigned; Velopack also emits an expected
    entry-point heuristic warning because its startup is delegated after the bounded
    headless routes. Actual Velopack before/after-update hooks passed the isolated apply.

- README and Claude preview refresh (2026-09-16):
  - Aligned both READMEs and the production connection/waiting/recovery guidance with
    Desktop-authenticated server refresh. Initial official CLI connection and Desktop
    quota authentication are separate steps; identity mismatch hides all profile quota.
    Removed the obsolete claim that the connection never reads Desktop credentials.
  - Replaced and visually inspected 20 affected PNGs in English/Korean and dark/light:
    server quota, Desktop history, waiting, connection and account management. All use
    production WPF views with synthetic profiles at 2x resolution. Server examples show
    Research at 46% / 11% with known resets; history examples show 91% / 47% with unknown
    resets and original observation time. No real account screenshot or request was used.
  - Moved the server previews into the documentation exporter. The full command produced
    36 images; the new `--claude-live-screenshots` command produced four. Full and focused
    exports now use the same Desktop-history source and unknown reset metadata.
  - Release build passed with zero warnings/errors, 88 related Claude tests passed,
    and all 246 mixed-provider WPF checks passed after updating existing copy assertions.
    This follow-up changes guidance and preview generation, not quota collection logic;
    no local publish, installation or credential access was performed.

- Claude Desktop live quota refresh (0.5.9, 2026-09-16):
  - Reproduced why the previous Desktop history fix was incomplete: the installed
    Desktop 2.110.0.0 normally polled at 15-minute intervals (5 minutes after recent
    usage-tray interaction), and its history writer also enforces a 4.5-minute minimum
    append spacing. CycleArc's local reread could not make manual or 5-minute refresh
    retrieve a newer server sample. The user's 27% / 9% versus cached 23% / 8% was a
    collection delay, not a model filter or percentage conversion error.
  - With explicit user approval, verified a read-only Desktop OAuth access credential
    in memory through the first-party profile endpoint, matched its email/organization
    fingerprint to the existing binding, then fetched quota. The profile response uses
    `account.email` and `organization.uuid`. The live endpoints are observed internal
    interfaces, not an Anthropic public compatibility contract. No Desktop credential
    was changed or refreshed, no cookies were read, and no model request was created.
  - The production C# reader/client independently returned 50% / 12% at
    `2026-09-16T22:09:22.310+09:00`, with reset timestamps, without writing the app's
    usage cache. This tests the real transport used by manual synchronization;
    deterministic manager/WPF tests verify manual button routing and single-flight behavior.
  - The final executable passed 1,388 unit tests, 246 mixed-provider WPF renders,
    all other WPF checks, 15 installer scenarios and the remaining installer/process
    checks, built/published Claude receiver checks, and a single-file publish. Build
    warnings/errors: zero. The first gate found and fixed malformed-response exception
    handling and binding-rotation stale data; the corrected unit suite passed in full.
    UI-only harness fixes were then verified with the affected WPF checks, and delivery
    resumed with `dev-run.ps1 -Fast` because production/unit code was unchanged.
  - Installed 0.5.9.0 through the transactional installer at
    `%LOCALAPPDATA%\Programs\CycleArc\CycleArc.exe`, SHA-256
    `21A0FAEA260B1FF323926FD65C9EE155BA7ECFF9252E709F554AB5396C146AD3`.
    The actual installed process fetched 50% / 12% at
    `2026-09-16T22:06:20.797+09:00`, with resets at 22:30 September 16 and
    02:00 September 18. Computer Use observed the live Claude usage page and the
    installed CycleArc card together, both showing 50% / 12%, with CycleArc marked
    Updated and last checked 22:06.
  - Without restarting or externally writing its quota cache, the same installed
    process automatically fetched again at `2026-09-16T22:11:23.824+09:00`:
    five-hour usage increased to 52%, weekly stayed 12%, and failure was null. The
    saved automatic interval was 5 minutes. This establishes real unattended automatic
    server refresh, not a repeated read of Desktop's older history timestamp.
  - The UI tool still cannot target CycleArc's taskbar-hidden tray window for a direct
    installed-button click; that exact UI gesture is not claimed as tested. Real source
    requests, installed startup/automatic refresh, and the production WPF button/manager
    dispatch are separately verified. Four new live UI documentation previews use
    synthetic accounts, never real account screenshots or authentication information.

- Claude Desktop quota receipt (2026-09-16):
  - Reproduced the delivery gap: the connected profile's statusLine inbox still held
    5-hour 4% / weekly 3% from September 12, while the actual Claude Desktop Code usage
    popup showed 15% / 7% with Opus 5 selected. Refresh previously only reread that inbox.
    Historical terminal tests did not establish Desktop Code receipt.
  - Claude Desktop 1.52386.3.0 wrote those actual percentages into its app-owned
    `plan-usage-history.json` version 2. Its organization matched the connected Pro
    identity through official `auth status --json`. No credential, cookie, conversation
    or transcript file was read. No CLI or Desktop model request was created for this test.
  - Added bounded Desktop history parsing, verified personal-subscription identity,
    generation-bound atomic caching and source selection by original observation time.
    Desktop history contains no reset timestamps; they remain unknown, including when
    the older CLI record has resets. Missing or invalid source data retains last-good values.
  - The final `dev-run.ps1 -NoLaunch` passed with zero build warnings/errors, 1,352 unit
    tests, 15 installer scenarios and the remaining installation/process checks,
    222 mixed-provider WPF renders, all other WPF checks, built/published Claude receiver
    checks and one self-contained executable. Replaced and visually inspected only the
    12 affected Claude overview/waiting/connection documentation images in EN/KO and
    light/dark. Those images deliberately use synthetic accounts and values.
  - Installed that validated executable through the existing transactional installer.
    The installed SHA-256 matched staging:
    `C5EA8CE4EF2CFE1DBFC7CECCDD4530F239E1548C379555AF059FDE3B84BA4D8C`.
    The actual running app created its own `claude-desktop-usage.json` with 15% / 7%
    and the exact Desktop observation timestamp `2026-09-16T11:18:44.627Z`;
    the old statusLine inbox remained untouched. Subsequent reads preserved that timestamp.
    This establishes receipt of real Desktop data by the installed app. Computer Use
    could read Claude's Code usage popup, but did not expose a targetable CycleArc tray
    window even after activation. Therefore an actual installed-flyout refresh click
    and a new Desktop conversation followed by UI refresh were not verified here;
    production WPF presentation and refresh transitions were checked with isolated fixtures.
  - This source is an observed Desktop-owned file schema, not a public quota API.
    CycleArc cannot force Desktop to fetch/write a new sample; manual refresh may wait
    for that write. Pro/Max identity is required because an organization-only history
    sample cannot safely identify an arbitrary Team member.

- Unified desktop installation and first-instance policy (0.5.8, 2026-09-16):
  - `dev-run.ps1 -NoLaunch` passed: zero build warnings/errors, 1,318 unit tests,
    installer recovery checks, production WPF checks, one self-contained executable,
    and built/published Claude statusLine/StopFailure receiver checks.
  - Added real child-process races with isolated mutex/pipe names. One owner remains;
    status, concurrent clients, activation, identity-bound shutdown and replacement pass.
    No production account data or tray registration is used by these fixtures.
  - Installer fixtures cover first install, missing directories, pre-stop hash validation,
    rollback, failed cleanup, exclusive leases, reparse rejection and interrupted journals.
    A failed cleanup preserves the pending journal and both executables. File retries span
    the bounded headless receiver lifetime; callbacks are never terminated for replacement.
  - Cross-process testing exposed Windows pipe authorization failures. The implementation
    now explicitly grants the current user's SID and checks that same SID on the client;
    it avoids the token-owner mismatch in [.NET CurrentUserOnly](https://github.com/dotnet/runtime/issues/123903).
    Unhandled diagnostic exceptions initially caused Windows error dialogs. The smoke
    harness now reports these failures through stderr/exit codes; temporary probes were removed.
  - Rendered and inspected the version-install action in Korean/English and light/dark,
    including complete button bounds and the running version in the flyout.
  - Actual authorized migration replaced desktop PID 51664 at the former primary worktree
    path with PID 25648 at `%LOCALAPPDATA%\Programs\CycleArc\CycleArc.exe`.
    Three later ordinary/autorun launches preserved its PID and instance nonce. Confirmed
    one desktop process, one CycleArc tray row and canonical `--autorun` registration.
    The obsolete tray row was backed up before removal. Installed SHA-256 matched staging:
    `354B7D0FC326165CEFA88955062577FB12E0EED748E2F1561F35AC3F81E4C886`.
    The old external executable remains available for existing absolute Claude callbacks.

- Existing desktop instance during installation (2026-09-15):
  - Reproduced a second launch of the installed executable while the first desktop process
    was running: the second process exited with code 0 and the original remained alive.
    `App.OnStartup` rejected the existing named mutex before application logging initialized;
    the installer's two-second startup check reported this as a generic startup failure.
  - The earlier installer stopped only the current and primary `publish/local` executable
    paths. An existing CycleArc desktop launched from another location could therefore
    survive replacement and reject the new executable. Passing the synthetic process tests
    did not establish that this installation scenario was covered.
  - Preflight now reports the existing desktop PID/path, and final installation rediscovers
    current-session desktops after validation. Verified CycleArc PE metadata covers other
    installation paths; exact legacy paths remain supported. The first argument separates
    headless receivers from desktops. Termination requires the captured process object and
    a matching executable path, then waits for exit and the disappearance of the named mutex
    before installation-directory changes. `-NoLaunch` still does not stop an app.
  - Regression checks cover outside-install identification, unrelated products, other sessions,
    all three quoted/unquoted callback arguments, misleading path/later-argument text, an
    unowned existing mutex, and actual test-owned process exit. PID-only and mismatched-path
    termination requests are rejected. Existing rollback and installation-layout checks passed.
  - Ran the full `dev-run.ps1` with the existing primary desktop already running. Preflight
    identified PID 26708; all 1,286 unit tests, WPF/receiver checks and single-file publish
    passed. The installer then stopped PID 26708 and launched PID 51664 from the same primary
    path. Confirmed one desktop process and one tray registration. The installed SHA-256
    `E9DEC5A366BB5EFFEC8AA480E3D27399F084ED8CE841A25C6FF8117E7C77F910` matched validated staging.

- Single development tray installation (2026-09-15):
  - The duplicate Windows tray-settings rows came from the primary checkout and a linked
    worktree's separate `publish/local/CycleArc.exe` paths. Only one desktop process was
    running; the existing mutex and NotifyIcon lifetime were working as intended.
  - `dev-run.ps1` now resolves the primary Git worktree and shares its existing installation.
    Build staging stays in the current checkout. After validation, a hash-checked copy to
    primary staging keeps replacement and rollback on the same volume. A shared lease
    prevents concurrent installs; only exact current/primary installation paths are stopped.
    Existing linked-worktree executable files remain available for headless callbacks.
  - Added isolated primary/linked Git, source-export fallback, malformed metadata, path-boundary,
    copy, nonempty staging, and lease checks alongside the 15 existing rollback scenarios.
    The full development run passed with zero build warnings/errors, 1,286 unit tests, all
    WPF/receiver checks and single-file publish, then launched the primary installation.
  - Backed up and removed only the obsolete linked-worktree tray registry entry. Confirmed
    one CycleArc registration and one running primary executable, preserved the primary
    visibility preference, and compared all unrelated tray entries before/after cleanup.
  - At `6e01466`, main CI passed but branch run
    [34970808842](https://github.com/frozenvoice/cyclearc/actions/runs/34970808842) failed
    the cancellation fixture's immediate directory deletion. Disposal masked the original
    assertion, so the log does not establish whether a child survived or filesystem teardown
    was still finishing. The fixture now captures a synthetic descendant's process handle
    before cancellation and requires exit within two seconds, followed by directory release
    within two seconds. Its normal lifetime is 30 seconds, so a leaked child still fails.
    Failure cleanup preserves the original assertion. Application process-launch code is unchanged.
    The corrected cancellation test passed 20 consecutive runs, followed by all 1,286 unit tests.
  - At `6883b7d`, main CI passed all stages and the branch's cancellation test passed, but
    [34972951115](https://github.com/frozenvoice/cyclearc/actions/runs/34972951115) exposed
    the same immediate-disposal assumption in `SuccessfulCommandAdapterLeavesDetachedChildRunning`.
    Its done-marker preceded actual process exit and its timed wait result was ignored.
    Teardown now retains the child's process handle, signals stop, awaits exit with a bounded
    kill fallback, and uses the same bounded directory release check. Its synthetic loop also
    expires after 60 seconds if setup fails before cleanup can take ownership.
    Both process fixtures then passed 20 consecutive runs each, followed by all 1,286 unit tests.

- CycleArc 0.5.7 release recovery (2026-09-15):
  - Compared all three failed Windows runs before retrying. Runs `34949182820` and
    `34949944075` reached the existing-statusLine output assertion; the second captured
    PowerShell's first-use module preparation. The Console-only fixture correction in
    `80e34d0` preserves the production four-second forwarding limit.
  - Run `34950974899` failed earlier, in
    `OfficialCommandAdapterHandlesWindowsBatchStatusAndCancellation`: the cancelled
    batch command's descendant still held the temporary working directory during disposal.
    `Process.Kill(entireProcessTree: true)` followed by the parent's `WaitForExit` does
    not establish descendant exit, as documented by
    [Microsoft](https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.process.kill?view=net-8.0).
  - Added bounded Windows job accounting for cancellation/error cleanup, preserving the
    existing process-tree kill fallback. Failed native cleanup is reported rather than
    silently accepted. Normal successful completion does not terminate detached children
    such as a login browser. Synthetic regressions cover a ready nested command's
    directory cleanup and a successful command's surviving detached child; the latter is
    explicitly stopped and reaped by the test.
  - Release publication now has a dedicated `scripts/Release.ps1` entry point. It requires
    successful results across every Windows push CI run at the intended commit, consumes a run's single-file
    artifact, and validates executable version, tag target and uploaded digests before
    publishing a draft. Release guards run locally and in CI; failed unit-test results
    are retained as a CI artifact.
  - Follow-up run `34965154816` passed all 1,284 unit tests, including the process cleanup
    regressions, but failed the generated manual PowerShell receiver assertion. A parallel
    run of the same commit passed; that success was not used to bypass the failed run.
    The assertion previously omitted exit/stdout/stderr, so this run alone does not prove
    the underlying cause. A local check with module auto-loading disabled then exposed
    PowerShell's internal Out-String dependency when piping stdin to a native process.
    Generated wrappers explicitly prepare Microsoft.PowerShell.Utility before starting
    the receiver, keeping module preparation outside its stdin deadline. They write UTF-8
    through Console directly, avoiding implicit output formatting while retaining the
    pipeline that waits for the GUI executable. Frozen old manual/v2 commands remain recognizable,
    including an old v2 command near the installation length limit. Process smoke checks
    cover disabled module auto-loading, Korean forwarded output, bounded stream draining
    and diagnostic output on failure. Production receiver deadlines are unchanged.
  - The final `pwsh -NoProfile -File ./dev-run.ps1 -NoLaunch` passed with zero build
    warnings/errors, 1,286 unit tests, 15 installer scenarios, all production WPF/widget/DPI
    checks, single-file publish, and built/published Claude receivers in PowerShell and
    Git Bash. All receiver fixtures used isolated synthetic data.

- CycleArc 0.5.7 release preparation (2026-09-15):
  - Updated application/assembly/file versions, EN/KO period-selection controls and the
    91% five-hour / 47% weekly screenshot example. The 14 current detail previews from the
    shared-period change remain valid. Verified 39 local README document/image targets and
    corrected the full screenshot export count to 32.
  - Final versioned `pwsh -NoProfile -File ./dev-run.ps1 -NoLaunch` passed: zero build warnings
    or errors, 1,283 unit tests, 15 installer recovery scenarios, 108 period-selection renders,
    existing WPF/widget/DPI checks, 99 tray renders, win-x64 single-file publish and
    built/published Claude receivers. This release preparation did not replace the running app.
  - The first release CI (34949182820, commit 60522ba) passed unit tests but failed the
    synthetic existing-statusLine output check. Its old assertion omitted the child exit
    code/output/error, so the cause was not established. Added those synthetic diagnostics
    and the projected failure kind; the affected local production-receiver check passed.
    Receiver deadlines and runtime behavior were not changed to bypass the failed check.
  - The diagnostic CI (34949944075) reproduced exit 0 with empty stdout, no projected auth
    failure and PowerShell's first-use module preparation message. The synthetic previous
    command used Out-String/ConvertFrom-Json/Write-Output inside the four-second forwarding
    budget. Replaced those cmdlets with Console stdin/stdout methods and an exact fixture
    five-hour marker check, retaining EOF/input/output and quota assertions without module
    initialization. Production receiver behavior and its limits remain unchanged.

- Shared usage-period selection (2026-09-15):
  - Added persisted Auto / 5 hours / Weekly selection shared by the detail ring, native
    tray and widget. Auto prefers a finite five-hour value, including zero, then weekly.
    Explicit selection falls back to a known window with its actual label and a visible
    explanation. Unknown values stay unknown; account data and receipt times are untouched.
  - Detail radio controls and the ring shortcut support native keyboard/accessibility
    actions. Selection only saves settings and rebinds the three surfaces. A failed save
    restores the previous selection; isolated tests cover this failure and backup recovery.
  - Final `pwsh -NoProfile -File ./dev-run.ps1 -NoLaunch` passed: zero build warnings/errors,
    1,283 unit tests, 15 installer scenarios, 108 period-selection WPF renders, existing
    account/Claude/widget recovery/DPI checks, 99 tray renders, single-file win-x64 publish
    and built/published Claude receivers. Synthetic tests did not access live accounts.
  - Inspected EN/KO dark/light detail layouts and replaced the 14 affected documentation
    previews. Installed using the guarded rollback path; SHA-256:
    `33B2D71DECFA500165203E4FCF793B6701E7F5D793154A4C8F919FC01086E07F`.
    Read-only native captures confirmed that the currently selected weekly-only Codex
    account displayed 78% consistently in details, tray digits and widget. The saved widget
    position (8, 1321), topmost visibility and zero ordinary windows above it were preserved.
    Period switching was verified with synthetic Codex/Claude accounts, not by changing the
    user's selected account. Live captures remain ignored local artifacts.

- Maximum-size digits-only tray follow-up (2026-09-15):
  - Removed the percent suffix and its layout path. Number-style icons now fit the
    original Segoe UI Bold glyph proportions to size minus one pixel in both axes,
    leaving a half-pixel antialiasing inset. Background and taskbar-aware monochrome
    contrast remain unchanged, as does the optional ring rendering.
  - Updated settings and EN/KO guidance: 67 means 67% used. Unknown usage remains ?.
    Raster regressions cover maximum occupied extent and natural proportions for
    0/9/70/99/100, and reject solid strokes clipped by an icon edge.
  - Final `pwsh -NoProfile -File ./dev-run.ps1 -NoLaunch` passed: zero build warnings/errors,
    1,272 unit tests, 15 installer scenarios, 99 tray renders, production WPF/widget/DPI
    checks, single-file win-x64 publish and built/published Claude receivers.
    Synthetic checks did not access live accounts or make model requests.
  - Visually inspected 16/24/32px dark/light icons and the affected EN/KO settings at
    normal/compact sizes. Installed through the guarded rollback path; SHA-256:
    `BAECDC63A37BA765F854E8E973F8ED14ED97D0D7A8F10F85DBA7D8E446DE0766`.
    Read-only native capture confirmed large white 73 digits with no suffix on the
    reporting PC's 24px taskbar. The widget stayed visible at (8, 1321), with no ordinary
    windows above it. Captures remain ignored local artifacts.

- Natural tray font proportions follow-up (2026-09-15):
  - Removed independent horizontal/vertical scaling from the percentage renderer.
    Segoe UI Bold digits and the smaller baseline-aligned % now keep their original
    proportions; the number is no longer stretched vertically to fill the icon slot.
  - Added raster aspect checks for 70% and 100% to catch a return to squeezed text.
    The existing 99 icon renders still cover both taskbar themes, 16/24/32px, unknown
    values, transparent monochrome text and the optional ring.
  - Visually compared the compressed, natural inline and lower-right-unit layouts,
    then confirmed the selected inline output in production renders. At 100%, the fixed
    native slot requires smaller text; preserving font shape takes priority over height.
  - Final `pwsh -NoProfile -File ./dev-run.ps1 -NoLaunch` passed: zero build warnings/errors,
    1,272 unit tests, 15 installer scenarios, production WPF/widget/DPI checks, single-file
    win-x64 publish and built/published Claude receivers, using isolated synthetic data.
  - Installed through the guarded rollback path; SHA-256:
    `C4CBA8122E4CD1B82E2F271AFAEF2203E0BF1038E0347F0C18BA8C14610D1837`.
    Read-only capture of the reporting PC's 24px taskbar confirmed natural-proportioned
    71% text. The widget stayed visible at its saved (8, 1321) position with no ordinary
    windows above it. Screenshots remain ignored local artifacts.

- Monochrome percentage tray follow-up (2026-09-15):
  - Replaced the default number icon's colored backing with transparent, monochrome
    digits and a smaller baseline-aligned percent sign. Percentage glyphs preserve their
    height while fitting horizontally, including 100%, within the native notification slot.
    Unknown usage remains ?. The optional progress ring retains its existing rendering.
  - Text follows Windows SystemUsesLightTheme independently of the app's theme.
    System preference changes rerender the tray even when the app theme is fixed.
    The existing Dispatcher routing and icon disposal behavior remain unchanged.
  - Visually reviewed 16/24/32px number and ring renders on dark/light backgrounds.
    The initial uniform fit made 100% too small; height-preserving horizontal fitting
    corrected it. The native 16px slot still limits four-character spacing.
  - Final `pwsh -NoProfile -File ./dev-run.ps1 -NoLaunch` passed: zero build warnings/errors,
    1,272 unit tests, 15 installer scenarios, production WPF/shutdown and widget/DPI checks,
    99 tray renders, single-file win-x64 publish, and built/published Claude receivers.
    EN/KO settings were visually checked in light/dark, normal/compact layouts. Tests used
    isolated synthetic accounts without model calls, live login or reset-credit consumption.
  - Installed with the guarded rollback path at `publish/local/CycleArc.exe`; SHA-256:
    `15A74610C426021DCD3F1EC47C6921BB4FAAE6DAA9B01424B7E3C20BB55DC613`.
    A read-only native screen capture confirmed white 70% text with no colored backing
    on the reporting PC's dark 24px taskbar. The widget remained visible at its user-saved
    physical position (8, 1321), with zero ordinary windows above it. Local diagnostic
    images remain ignored artifacts.

- Widget visibility and tray readability follow-up (2026-09-15):
  - On the reporting PC, the widget was enabled at 92% opacity, at physical position
    (60, 60), with native visible/topmost flags set, no minimization and no DWM cloaking.
    A read-only capture of its screen rectangle showed the underlying application instead.
    Walking the actual native window order found nine visible ordinary windows above it.
    The previous check trusted the topmost style bit and missed this disagreement.
  - Visibility recovery now also checks native stacking order. Explicit position reset
    replaces the widget window on save, preserving visibility preferences and account selection.
    This incident establishes a stacking-order failure; it does not establish a GPU defect.
  - The native regression moves a synthetic widget below an ordinary window, checks the
    stacking-order detector independently of the topmost bit, then verifies repair without
    activation. A healthy topmost sibling remains above on later checks. Windows rejected
    directly forcing the stale style bit with SetWindowLongPtr, so the test does not claim
    to recreate that OS corruption; the combined state was observed in the live diagnosis.
    Explicit reset checks verify HWND replacement, display preferences and input subscriptions.
  - Number-style tray icons fit bold glyph ink into an opaque rounded square at the Windows
    small-icon size. Normal refreshes with retained values keep the normal color; stale/error
    states stay amber, valid 100% is red, and connected Claude awaiting usage is neutral gray.
    The existing dark-centered ring option remains available. Settings and both guides explain
    the numeric basis and colors without describing Claude samples as live.
  - Final `pwsh -NoProfile -File ./dev-run.ps1 -NoLaunch` passed: Release build with zero
    warnings/errors, 1,272 unit tests, 15 installer scenarios, production WPF/shutdown checks,
    native widget lifecycle/DPI checks on two monitors, 66 tray icon renders, win-x64 single-file
    publish, and built/published Claude receivers. The checks use isolated synthetic accounts;
    no model turn, live login or reset-credit consumption was used for verification.
  - Visually reviewed number/ring icons at 16/24/32px on light/dark backgrounds and the
    affected settings in English/Korean at normal/compact sizes, including the scrolled legend.
    On the reporting PC, the 144-DPI taskbar uses the expected 24px icon metric.
  - Installed through the guarded rollback path at `publish/local/CycleArc.exe`; the installed
    SHA-256 matches the validated artifact (`BDB0394B16C5D2CC9145D2E9C0CD385822333D06685DF94E3AFE27575DFCB0EC`).
    Read-only screen captures confirmed the installed widget and larger tray digits. Native
    diagnostics found zero ordinary visible windows above the widget; enabled/opacity/topmost/
    click-through preferences remained intact. Diagnostic images stay in ignored local artifacts.

- Follow-up review against `a87309c` (2026-09-15):
  - The original [Windows #123 attempt 1](https://github.com/frozenvoice/cyclearc/actions/runs/34856508275/attempts/1)
    failed `RealStderrContinuesDrainingAfterUtf8DiagnosticBudget` (Available vs TimedOut)
    and `ImportedRecoveryCancellationPreservesRegistryProfileSelectionAndCache` (Cancelled vs
    TimedOut): 1,256 passed and two failed. Its later green attempt did not itself fix either issue.
  - Shutdown now always reaches tray disposal and WPF shutdown after bounded work waits,
    even when work, cancellation callbacks, cleanup or logging throws. Isolated WPF child
    checks exercise the production exit path and verify mutex release before process exit.
  - Claude disconnection commits revocation before settings/inbox cleanup. Incomplete cleanup
    has a distinct warning; a failed binding save remains an unsuccessful disconnect.
    Overlong generated statusLine commands have a separate error with script-file guidance.
  - Codex JSONL reads buffer bytes and preserve read-ahead across lines. Positive whole-minute
    duration validation rejects fractional and overflowing values before conversion. Existing
    percentage clamping and unknown/optional-window behavior remain unchanged.
  - Codex login now maps cancellation/timeout results using the original caller token at each
    response stage. Cancellation just before a response wait cannot become a timeout, while
    the login deadline still reports TimedOut. The imported-profile regression preserves
    registry, selection, identity binding and last-good cache.
  - The large-stderr fixture exits after its final response is flushed, so production draining
    observes EOF before diagnostics are read. It still blocks protocol progress on writing
    more stderr than the pipe/diagnostic budget, exercising continued drainage. This is
    synthetic subprocess coverage, not a measurement of live account latency.
  - Final `pwsh -NoProfile -File ./dev-run.ps1 -NoLaunch` passed on .NET SDK 8.0.424:
    Release build (zero warnings/errors), all 1,272 unit tests, 15 isolated installer scenarios,
    the five shutdown child scenarios, production WPF checks in both languages/all themes,
    native widget lifecycle/DPI checks on two monitors, single-file win-x64 publish, and
    built/published Claude statusLine/StopFailure receivers in PowerShell and Git Bash.
    The artifact contains only `CycleArc.exe`; the installed application was not replaced.
  - New connection errors were rendered and visually reviewed in English/Korean, Dark/Light/System,
    at 470x400 and 610x580. The footer remains readable; cleanup warning does not trigger auth,
    and failed binding persistence never appears as a successful disconnect. Checks use synthetic
    accounts and isolated data; no live login, model request or credit consumption was performed.
  - Connection-file backup recovery and legacy dependency separation remain separate design
    work. A stale identity backup must not revive a revoked binding. Per-callback identity
    verification and explicit recovery after authentication failure retain their existing policy.

- Release 0.5.6 audit corrections against `756d946` (2026-09-14):
  - CA-01: present malformed Codex windows fail as protocol mismatches, preserving the last
    verified sample and success time. Null/absent optional windows and unknown percentages
    retain their existing behavior.
  - CA-02: Claude v2 identity excludes plan metadata. Tests cover Pro-to-Max changes,
    deployed v1 files without a Plan field, verified migration, different email/organization
    rejection, and exact legacy rollback when duplicate-profile setup fails.
  - CA-03: obsolete automatic/manual callbacks cannot change the current quota receipt.
    Quota/failure commits share the connection mutation lease; tests cover lock waits,
    generation rotation, byte-identical quota/failure preservation and previous-command output.
  - Executable checks exposed an additional Git Bash limit: the old wrapper duplicated its
    encoded options and could lose the command tail above roughly 8 KiB. The compact wrapper
    carries options once, bounds generated command length, and still recognizes exact older
    wrappers for upgrade/restoration. Tests cover the generated command with connection generation
    and an existing statusLine command in PowerShell and Git Bash.
  - CA-04: Codex snapshot writes flush a same-directory temporary file before atomic replacement,
    retaining a valid backup. Tests exercise corruption, bounded/schema-checked loading,
    injected flush/replace failures and temporary-file cleanup with isolated data.
  - CA-05: account projection reads only in-memory identity state. File-lock contention does
    not delay projection; refresh still detects changed bindings. Durable conflict writes run
    outside the shared projection lock and remain separate from rendering.
  - The NuGet audit initially found `SQLitePCLRaw.lib.e_sqlite3 2.1.6` affected by
    [GHSA-2m69-gcr7-jv3q](https://github.com/advisories/GHSA-2m69-gcr7-jv3q).
    Pinning the compatible native bundle to `2.1.13` removes that resolution. A repeated
    `dotnet list CycleArc.sln package --vulnerable --include-transitive` reports no known
    vulnerable packages in all five projects using the configured NuGet source.
  - Windows CI now uses Node 24 actions: [checkout v5](https://github.com/actions/checkout/tree/v5),
    [setup-dotnet v5](https://github.com/actions/setup-dotnet/tree/v5), and
    [upload-artifact v6](https://github.com/actions/upload-artifact/tree/v6).
    The repository description now reflects Codex/Claude support and reported windows.
  - Release build passed with 0 warnings/errors; all 1,258 unit tests and 15 isolated installer
    scenarios passed. These regressions use synthetic identities, callbacks and filesystem
    failures; no live login, quota request or reset-credit consumption was performed.
  - The final `pwsh -NoProfile -File ./dev-run.ps1 -NoLaunch` gate also passed production WPF
    checks in Korean/English across all themes, native widget/popup interaction and lifecycle/DPI
    checks on three monitors, and built/published Claude statusLine and StopFailure receiver
    checks in PowerShell and Git Bash. The self-contained win-x64 artifact contains only
    `CycleArc.exe`.

- Release 0.5.5 Codex account identity isolation (2026-09-14):
  - On the reporting PC, separate official App Server reads for the imported default home and
    the managed second profile returned the same projected identity, weekly usage and zero
    reset credits. Removing inherited Codex host environment variables did not change that result.
    The prior service accepted a changed login while retaining the old nickname.
  - A separate hash-only binding now rejects passive account changes, validates cached identity
    after restart, preserves last-good data on cancellation/sign-out, and prevents cross-account
    stale fallback after an explicit login. Binding transactions are locked; verified login repairs
    damaged binding metadata without reading credentials. Startup failures before account/read retain
    already verified data as stale; missing or malformed account identity still hides quota.
  - Imported/managed identity conflicts remain visible with unknown quota and blocked reset-credit
    actions. Reconnection verifies official login and quota in an isolated home before replacing
    the registered link; failed, cancelled and duplicate-login attempts preserve it.
  - Full local gate passed: 1,210 unit tests, 15 installer scenarios, production WPF checks across
    Korean/English and all themes, native widget/popup checks, self-contained win-x64 single EXE,
    and built/published Claude receiver checks. New coverage includes 22 unit cases and 18 WPF
    identity/reconnection scenarios. Inspected the affected account-management and popup renders.
  - Live recovery through the production account manager and official browser login succeeded:
    the main profile reported 39% used / 61% remaining and three reset credits; the two Codex
    profiles had distinct projected identities. Nickname, list position, logical selection and all
    other profiles were preserved. No authentication file, token, prompt or conversation was inspected.

- Release 0.5.4 Claude authentication recovery (2026-09-14):
  - On the reporting PC, official local authentication status reported signed in with the
    connected identity, while actual requests from the installed npm 2.1.105 and Desktop-bundled
    native 2.1.270 CLI failed with OAuth expiry. The user completed official browser login;
    a subsequent native CLI response delivered real five-hour 1% and weekly 4% quota.
    This verifies that runtime in an interactive terminal, not Desktop's embedded Code transport.
  - Added the official StopFailure receiver in the same executable. It records only a
    bounded error category and binding metadata in a separate health file. The existing quota
    cache, last-good values and receipt timestamps are preserved. Signed-in local metadata
    cannot override an actual authentication failure.
  - Authentication and identity errors require explicit recovery; a later statusLine callback
    can repeat cached percentages and is not proof of repaired authentication. Generic request
    failures have separate retry guidance. No quota is inferred from an error or missing input.
  - Same-profile reauthentication uses the existing CLI/configuration mode, rejects a different
    identity, preserves profile metadata and rotates a binding generation. Existing owned
    settings are upgraded without replacing another tool's hooks or user-edited statusLine.
  - Final `pwsh -NoProfile -File ./dev-run.ps1 -NoLaunch` passed restore, Release build
    (**0 warnings/errors**), **1,188 unit tests** (including **120 Claude tests**), **15 installer
    scenarios**, **786 WPF renders**, **4 widget/popup interaction scenarios**, native widget
    lifecycle/DPI checks on **2 monitors**, and built/published statusLine and StopFailure
    receiver checks. The win-x64 self-contained artifact contains only `CycleArc.exe`.
  - Synthetic regressions cover signed-in metadata plus actual authentication failure,
    cached callback persistence, generation/lock races, old-account quota isolation, corrupt
    failure-cache recovery, exact command ownership, frozen v0.5.3 setup migration, same-profile
    login/cancellation/rollback, and preservation of user-edited statusLine and original empty hooks.
  - Visually inspected authentication-failure main and connection views in English/Korean and
    Dark/Light themes. The login action and preserved/unknown usage are readable without clipping.

- Release 0.5.3 popup activation (2026-09-14):
  - Widget clicks now explicitly open/activate the popup. An unpinned window covered by
    another app remains visible to WPF, so the former toggle hid it on the first click.
    Minimized popups restore before activation. Explicit close and tray toggle still close.
  - Four production-event scenarios cover English/Korean and Dark/Light, including the
    active native HWND, minimized restoration, repeated/pinned clicks, close/reopen and
    tray toggling. Fixtures use synthetic accounts and verify no quota request or selection
    change. The old binding failed the covered-popup assertion; all corrected cases pass.
  - The linked Windows run failed its first attempt in the large-stderr test and passed
    a retry. Thirty isolated old-code runs also passed locally, so the exact CI timeout
    cause was not reproduced. Replaced per-chunk character decoding/recounting with bounded
    byte capture while continuing to drain the pipe. Startup/request deadlines are unchanged.
  - Added deterministic completion-order and delayed-drain regressions: the old code returned
    before capture finished; the new client waits within a fixed bound and omits diagnostics
    if capture is still pending, avoiding a mutable-buffer race. The existing real-process
    Korean flood test now checks that its bounded text contains no split UTF-8 replacement.
    All **13 App Server client tests** passed, including the **2-second** delayed-drain case.
  - Final `pwsh -NoProfile -File ./dev-run.ps1 -NoLaunch` passed restore, Release build
    (**0 warnings/errors**), **1,160 unit tests**, **15 installer scenarios**, **762 WPF
    renders**, the **4 popup interaction scenarios**, native widget/DPI checks on **2 monitors**,
    and built/published Claude bridge/receiver checks. Win-x64 self-contained publish contains
    only `CycleArc.exe`.
  - Visually inspected four reopened-popup previews. Existing documentation images remain
    representative because the layout is unchanged.

- Release 0.5.2 tooltip and Claude connection guidance (2026-09-14):
  - Reproduced the account tooltip failure in an open WPF popup: the system light background
    (`#F1F2F7`) and app dark-theme text (`#EEF1F6`) had insufficient contrast.
    Tooltips now use the app's foreground/background/border resources, wrap plain strings,
    cap dimensions at 360 × 300 DIPs, and scroll exceptionally long content. Existing rich
    content and click-open reset-credit help retain their behavior.
  - Added **36 open-popup checks** across English/Korean and Dark/Light/System, covering
    real account/avatar tooltip text, long email/message wrapping, visible rich content,
    contrast and resource changes while open. The pre-fix Codex tooltip failed the
    contrast assertion; the corrected template passes.
  - Claude waiting/setup text and the launch button explicitly identify the connected
    terminal CLI. Desktop Code is outside CycleArc's supported receipt path. Corrected
    the old setup-only five-minute stale claim to match existing idle receipt persistence;
    existing provider behavior and tests remain intact.
  - The reporting PC had a connected binding and statusLine command but no projected receipt.
    Only binding/setup and receipt-presence metadata were inspected. No credential files,
    conversations or model requests were used, and no live Claude quota receipt is claimed.
  - `pwsh -NoProfile -File ./dev-run.ps1 -NoLaunch` passed restore, Release build with
    **0 warnings/errors**, **1,158 unit tests**, **15 installer scenarios**, **762 WPF renders**,
    native widget lifecycle/DPI checks on **2 monitors**, and built/published Claude bridge
    and headless receiver checks. Self-contained win-x64 publish contains only `CycleArc.exe`.
  - Inspected English/Korean dark/light Claude waiting/connection views and tooltip previews.
    Updated the eight affected documentation images only; other previews remain unchanged.

- Release 0.5.1 integration and widget fixes (2026-09-14): the Claude-enabled 0.5.0
  source and the two fixes previously delivered on the Codex-only main line are merged.
  Main and the new release now share the Codex/Claude account-management implementation.
  The widget always displays the selected account's nickname, reported email or existing
  provider/profile fallback, including when only one profile exists.
  - Added **60 identity renders** across both languages/all themes, including Claude email
    and profile fallbacks, blank names, quota states, long-email ellipsis/tooltips and removal.
    The retained history fixtures share a deterministic clock across parsing, scans and restart.
  - Mixed-DPI native testing exposed WPF activating a widget during its nested DPI resize.
    A synchronous, current-UI-thread activation guard covers settings/position updates,
    minimized restoration and controller-owned closure. Native regression checks use a
    separate active-window fixture, reproduce the nested resize on single-monitor desktops,
    and verify foreground/thread activation, zero transient widget activations and guard
    cleanup after successful and exceptional updates.
  - `pwsh -NoProfile -File ./dev-run.ps1 -NoLaunch` passed restore, Release build with
    **0 warnings/errors**, **1,158 unit tests**, **15 installer scenarios**, **726 WPF renders**,
    native widget lifecycle/DPI checks on **2 monitors**, and built/published Claude bridge
    and headless receiver checks. The win-x64 self-contained output contains only
    `CycleArc.exe`.
  - Six widget previews and English/Korean dark/light account-management/guide previews
    were visually inspected using synthetic accounts. Existing documentation images still
    represent the layout. No real login, quota query or model request was performed.
    Installation/connection on the reporting PC remains a live-environment check.

- Release 0.5.0 fixture clock correction (2026-09-13): 23 retained history tests failed
  when their fixed September 6 samples aged out of a scan using the real system clock.
  The affected schema-health, primary-index and isolated-failure harnesses now inject
  the existing `MutableClock` at their snapshot reference time, including restarts.
  All 56 tests in those three classes passed with the original assertions preserved.
  This changes synthetic test setup only; runtime collection and real data are untouched.

- Widget visibility recovery (2026-09-13): `FloatingWidgetController` keeps the enabled
  widget's native window synchronized with its saved preferences and selected account.
  Native hide/minimize/topmost loss is checked by the existing two-second timer. Closed
  windows recover with fresh event subscriptions; coalesced resume/unlock/display callbacks
  replace the transparent window without losing position, opacity or interaction settings.
  - `./dev-run.ps1 -NoLaunch` passed restore, Release build (0 warnings/errors), **1,158 unit
    tests**, 15 installer scenarios, **666 WPF renders**, built/published Claude receiver
    checks and the new widget lifecycle checks in both languages/dark/light on **3 monitors**.
    The single-file win-x64 executable SHA-256 is
    `6BAE3471E5CC2C874D506985FAD5184403890661B9E4FBE2230ED631878153C3`.
  - Native checks cover hidden and minimized HWNDs, topmost loss, unexpected closure,
    repeated recovery, per-window click handlers, account disappearance/reappearance,
    disable during queued recovery, disposal and keyboard focus preservation. Minimized
    rectangles do not replace saved coordinates. Desktop callbacks are dispatched and
    disposed safely. Four recovery previews were visually inspected; existing documentation
    images still represent the unchanged layout.
  - The reported widget retained on-screen bounds and native visible/topmost flags at
    inspection; its original disappearance trigger was not captured. Tests use synthetic
    windows and simulated callbacks, without changing the user's power/session state.

- Claude elapsed-reset receipts (2026-09-13): a passed reset no longer marks a received
  sample stale or raises attention. This supersedes the elapsed-reset warning retained in
  the 2026-09-12 idle-receipt change below. Original percentages, reset times and receipt
  timestamps remain visible; real input/cache/identity failures and invalid receipt times
  still warn.
  - `./dev-run.ps1 -NoLaunch` passed restore, Release build (0 warnings/errors), **1,158 unit
    tests**, 15 installer scenarios, all **666 WPF renders**, and built/published headless
    receiver checks. The single-file win-x64 executable SHA-256 is
    `A19C9E28D9F1D3D3665972070F99E40332F2F64EE8536DC4C186F44964D088C5`.
  - Regression checks cover five-hour/weekly reset boundaries, 400-day receipts, unchanged
    polling/cache/restart state, weekly-only samples, tooltip limits and real input-failure
    recovery. The 186 mixed-provider renders include neutral elapsed-reset cards/widgets,
    zero attention for time alone, and retained warnings for actual malformed input.
  - English/Korean dark/light popup previews and two widget previews were visually inspected.
    Read-only projection of the existing Claude receipt returned Available after its reset,
    preserving both quotas and the original receipt with an unchanged cache hash. No model
    response was requested, and existing documentation images remain representative.

- Claude idle receipts (2026-09-12): elapsed idle time no longer marks a valid sample stale
  or raises attention. This supersedes the five-minute cutoff in the earlier checks below.
  Last-good percentages and original receipt timestamps remain unchanged; elapsed resets,
  malformed/missing input and invalid receipt/cache/identity data retain their warning paths.
  - Regression checks cover 4:59, 5:00, 12 minutes, one/four hours and a weekly-only sample
    after six days, repeated polls, manual reads and restart. Actual receipt failures still
    retain saved values as stale until valid input arrives; reset and clock rollback boundaries
    remain covered, including stable account visibility and original timestamps.
  - `./dev-run.ps1 -NoLaunch` passed restore, Release build (0 warnings/errors), **1,151 unit
    tests**, 15 installer scenarios, all **654 WPF renders**, and built/published headless
    receiver checks. The single-file win-x64 executable SHA-256 is
    `7F782F1BA5CB127611F6A586CB6BAFE2126BC7428C4C0CB3956BFA814DF553B8`.
  - The 174 mixed-provider renders include neutral idle receipts without attention, retained
    receipt times on cards/widgets, explicit elapsed-reset reasons, and recovery after a new
    sample in both languages/all themes. Normal and elapsed-reset previews were visually
    inspected; only the four affected Claude documentation PNGs were replaced, with matching
    hashes. All fixtures are synthetic; these checks did not request model responses.

- Conditional Codex five-hour display (2026-09-12): the seven added unit cases cover
  unknown weekly values with known five-hour values in available/stale/refreshing states,
  unknown/non-finite percentages and windows arriving/disappearing. **144 Codex-window WPF
  renders** cover five-hour-only, both windows, reversed slots, weekly-only and partial
  percentages across English/Korean, all themes and 80/100/150% popup zoom. These use
  synthetic [official App Server](https://learn.chatgpt.com/docs/app-server) response shapes
  with Plus, Pro and absent plan metadata; **no live Plus account was available**.
  - Eight popup/widget preview images were visually inspected. Run the focused exporter with
    `dotnet run --project tests/CycleArc.UiSmoke/CycleArc.UiSmoke.csproj -c Release -- --codex-windows artifacts/codex-windows`.
  - `./dev-run.ps1 -NoLaunch` passed restore, Release build (0 warnings/errors),
    **1,150 unit tests**, 15 installer scenarios, all 630 WPF renders and built/published
    headless receiver checks. The single-file win-x64 executable SHA-256 is
    `E6BA517313530E28D73DE6E7DCB45B43EF80E5718E3F014B92B413D108CE1204`.
  - The existing Claude five-minute stale threshold and original receipt timestamps remain
    unchanged. These checks did not request model responses or modify real account data.

- Explicit Claude stale display (2026-09-12): `./dev-run.ps1 -NoLaunch` passed restore,
  Release build (0 warnings/errors), **1,143 unit tests**, 15 installer scenarios,
  120 account, 150 mixed-provider, 180 widget and 36 resource WPF renders, plus built
  and published headless receiver checks. The single-file win-x64 executable SHA-256 is
  `8C2BA8F6A5A446970194F0D973ED5722A58A4EA26D4CFA26C1C15A86261DB84F`.
  - Regression checks cover the 4:59/5:00 stale boundary, unchanged values/timestamps
    during repeated reads, restart and new-sample recovery. Two new language cases
    retain an old receipt's full date/time and shared scope inside the 127-character
    native tooltip even with a very long nickname. Codex labels remain unchanged.
  - WPF checks verify explicit stale text, warning colors with at least 4.5:1 contrast
    against actual card/hover backgrounds, dated receipts, ring color and removal of
    emphasis after a new sample. Four changed documentation previews and six widget
    renders were visually inspected; only the four affected documentation PNGs were
    replaced, with matching hashes. The guides passed 41 local link/anchor checks.
  - The validated executable was installed locally and restarted; the running process
    was responsive and its hash matched. Read-only connection verification still found
    3 visible profiles, 1 connected Claude account awaiting its first actual quota,
    and 0 attention items. UI fixtures were synthetic. No new query, model request,
    scraping, login change or receipt-renewing refresh was introduced.

- Claude shared subscription meaning (2026-09-12): reviewed official help, statusLine,
  CLI, Agent SDK and organization API documentation; the installed CLI was 2.1.233.
  No supported independent personal-subscription quota query was identified. The
  [research record](CLAUDE-USAGE-RESEARCH.md) separates shared quota from its Code
  delivery source. The app retains the passive receiver and adds manual usage-page access.
  - `./dev-run.ps1 -NoLaunch` passed restore, Release build (0 warnings/errors),
    **1,141 unit tests**, 15 installer scenarios, 120 account, 138 mixed-provider,
    180 widget and 36 resource WPF renders, plus both built and published headless
    receiver checks. The single-file win-x64 executable SHA-256 is
    `E9389D5D8CCAF19BC9925CD3F57789202F24FEF8DAFE3B5CC54B1A73D4EF9B32`.
  - Two added language cases verify that recent Claude samples say Received and
    describe shared subscription scope without changing Codex semantics. WPF checks
    exercise source guidance for recent/stale/waiting values, provider-scoped buttons,
    browser-account guidance, and a usage-page click that leaves displayed usage intact
    and invokes neither refresh nor Claude login. Existing tests cover unchanged
    receipt timestamps during polling, resets, waiting connections and disconnection.
  - All 24 production documentation previews were generated with synthetic data,
    visually inspected and copied with matching hashes. The five user/research/image
    guides passed 41 local link/anchor checks and balanced table/details checks.
  - The validated executable was installed locally and restarted with a matching hash
    and responsive process. Read-only official login inspection confirmed 3 profiles,
    1 connected Claude account, 3 visible accounts and 0 attention items. Claude still
    has no real received quota sample and correctly remains Awaiting usage. No model
    request, browser scraping, credential extraction or account-setting change was used
    to obtain a value. The usage-page action was exercised through an offline opener;
    no authenticated browser quota reading is claimed.

- Claude connected visibility and duplicate drafts (2026-09-12): `./dev-run.ps1 -NoLaunch`
  passed restore, Release build (0 warnings/errors), **1,139 unit tests** (9 added cases),
  15 installer scenarios, 120 account, 138 mixed-provider, 180 widget and 36 resource WPF
  renders. Built and published automatic/legacy headless process checks passed with
  isolated synthetic input. The win-x64 self-contained single-file SHA-256 is
  `BE3AC06EE60E2AAB66B75E9B37F7D40A0D7C0FC88A5BD17FE0A00BEB81F933DC`.
  - Connected Claude profiles now remain visible before the first sample, with unknown
    limits and Awaiting usage, excluded from attention totals. Tests cover restart,
    disconnection, duplicate current-login reuse, distinct configuration folders, draft
    cancellation/failure and preservation of existing or unreadable connection/usage data.
    WPF checks also cover reentrant Add and actions redirected to a reused profile.
  - English/Korean documentation and **24 production WPF previews** were updated and
    visually checked, including the connected-waiting state and the web/desktop limitation.
    All preview data is synthetic; generating previews does not access a real account.
  - Local installation matched the validated hash and the restarted process was responsive.
    Two verified empty draft references were removed after a registry-only backup, preserving
    the existing Claude connection and both Codex profiles. Read-only official CLI inspection
    confirmed one matching connected Claude profile, three visible accounts, zero empty draft
    references and zero attention items. No authentication settings or quota files were changed
    during cleanup. Actual Claude usage remains absent because web-only chats do not feed this
    statusLine integration; no model turn was launched or live quota sample fabricated.

- README and screenshot refresh (2026-09-12): English/Korean guides now describe automatic
  Claude login/connection, hidden pending profiles, first-sample appearance, stale usage,
  disconnection and Release single-file installation. Obsolete manual-JSON steps and old
  account-menu labels were removed. The documentation exporter generated **20 production
  WPF PNGs**, all visually checked, including the two-ready/three-registered comparison,
  mixed Claude usage and automatic connection in both languages and Dark/Light themes.
  Synthetic identities and an in-memory connection adapter were used; no live account,
  browser login, Claude settings or credentials were accessed for the previews.
  - All 36 local links/anchors in the two READMEs, Claude guide and image guide resolved;
    HTML table/details tags were balanced and all 20 PNGs matched the reviewed exports.
  - `./dev-run.ps1 -NoLaunch` passed restore, Release build (0 warnings/errors), 1,130 unit
    tests, 15 installer scenarios, 120 account, 132 mixed-provider, 180 widget and 36 resource
    WPF renders, plus built/published automatic and legacy headless process checks.
    Single-file publish SHA-256:
    `CD3F21DE042D0D0C3DB717A03E4D2425E414609AE3A51AD742AC5257851ACDD4`.
    This change affects documentation and its preview exporter; production behavior is unchanged.

- Connected-account visibility (2026-09-12): `./dev-run.ps1 -NoLaunch` passed restore,
  Release build (0 warnings/errors), **1,130 unit tests** (11 added regression cases),
  15 installer scenarios, 120 account WPF renders, 132 mixed-provider WPF renders,
  180 widget DPI/layout renders and 36 resource/layout renders. Both built and published
  automatic/legacy headless entry points passed the isolated process checks.
  The single-file win-x64 `CycleArc.exe` SHA-256 is
  `19B23C169183BD0611C34C37ACC2648D041CC78FE8337FE9E7C3EEDD48797C64`.
  - Tests cover hidden pending profiles, valid zero and stale usage, selection fallback,
    first-sample appearance, disconnected Codex retries and Claude disconnection across
    restart/reconnection while retaining the last good cache. Account management retains
    pending profiles and their connection actions. Empty popup and tray state is generic,
    with the widget hidden until a usable account becomes available.
  - All WPF/process checks passed again after correcting the screenshot helper's pending
    layout measurement. Korean-dark connected and English-light empty previews were
    visually checked with synthetic data.
  - A local projection of existing registry/quota caches found 3 registered profiles and
    2 visible Codex accounts, with the pending Claude profile excluded and no attention
    items. This check did not invoke authentication or launch a model turn.

- Claude automatic login/connection (2026-09-12): `./dev-run.ps1 -NoLaunch` passed restore,
  Release build (0 warnings/errors), **1,119 unit tests** (25 connection regression cases),
  15 installer scenarios, 120 account WPF renders, 108 mixed-provider WPF renders,
  180 widget DPI/layout renders and 36 resource/layout renders. Built and published
  automatic/legacy headless entry points passed their isolated process checks.
  The single-file win-x64 `CycleArc.exe` SHA-256 is
  `C956359DBBD2DBE6B21B5B441D8DCE84DCFB2031AF232D3209F369915CEA98F8`.
  - Tests cover official auth metadata parsing, Windows npm CLI invocation/cancellation,
    single-flight login/inspection, isolated login folders, setting preservation/rollback,
    idempotent installation, existing output/stdin forwarding, owned-command restoration,
    concurrent settings edits, legacy-command upgrade and identity/configuration changes.
    UI checks exercise current-login connection, verified email, progress/cancellation,
    duplicate-login suppression and 470x400 layouts in both languages and all themes.
  - Live existing-login connection succeeded through the installed official Claude CLI:
    signed-in Pro status, matching local binding and automatic statusLine installation
    were verified. Unrelated Claude settings matched the preserved backup. The installed
    executable hash matched the validated artifact and the restarted app was responsive.
  - The live check caught an official CLI distinction between an unset `CLAUDE_CONFIG_DIR`
    and explicitly assigning the usual `.claude` folder. The connection now preserves that
    mode in metadata; a regression checks the child environment for both cases.
  - No credentials were inspected, browser reauthentication forced or model turn launched.
    Actual quota receipt remains pending the next normal Claude response. New browser-login
    completion was exercised with synthetic adapters, not a second live OAuth sign-in.
    The six connection previews were visually checked with synthetic identity data.

- CycleArc source/project naming (2026-09-12): `./dev-run.ps1 -NoLaunch` passed restore
  of all five renamed projects, Release build (0 warnings/errors), **1,094 unit tests**,
  15 installer recovery scenarios, 120 account WPF renders, 108 mixed-provider WPF renders,
  180 widget DPI/layout renders and 36 production resource/layout renders. Both the built
  and published Claude statusLine entry points passed the isolated process checks.
  The win-x64 self-contained publish contains exactly `CycleArc.exe`, SHA-256:
  `980B96796D45BA0075B46F75F508D40993A6128E52C693B7A501E0B8C3F6C6A5`.
  - The solution, five project directories/files, C#/XAML namespaces, core/test assemblies,
    retained host, development launcher, Windows CI paths and documentation use CycleArc.
    Existing identity assertions now check `CycleArc.Core`; legacy startup/rollback cases
    continue checking the exact previous executable and registry names.
  - A case-insensitive source audit found no old-name filenames or documentation references.
    Remaining old-name literals are limited to five compatibility/installer/test files.
    Existing settings, profile/cache paths, mutex and previous executable recognition remain.
  - All 24 local Markdown/HTML documentation links resolve. The 12 documentation PNGs were
    regenerated from the renamed production views using synthetic accounts and visually checked.
    No interactive sign-in, credit redemption or live Claude session was performed for this rename.

- Claude statusLine provider (2026-09-12): `./dev-run.ps1 -NoLaunch` passed restore,
  Release build (0 warnings/errors), **1,094 unit tests** (47 added cases), 15 installer
  scenarios, 120 existing account WPF renders, **108 mixed-provider WPF renders**,
  180 widget DPI/layout renders and 36 existing production renders. Single-file,
  self-contained win-x64 publish contains exactly `CycleArc.exe`. Validated SHA-256:
  `6AA22206E90816B7C01E00D06EEF83075AFE22D11C805315986D51751B66CC3F`.
  - Provider adapters preserve the Codex client/service and caches. Regression cases cover
    mixed values, aliases, order/selection/restart, passive refresh without Codex calls,
    Claude rejection of Codex login/credit actions and removal disabling its collector.
  - Official synthetic stdin fixtures cover fractional/zero/full usage, independently
    absent windows, malformed/duplicate fields, integer Unix seconds, bounded input,
    retained last-good data, fresh/stale recovery, elapsed resets and clock rollback.
    Storage checks cover privacy projection, atomic backup recovery and out-of-order
    concurrent callbacks. Version-2 migration updates the previous-good backup as well
    as the primary, preventing older builds from falling back to a v1 registry.
  - The actual production entry point was tested in both the built executable and the
    published single file, with a held desktop mutex and an isolated synthetic registry.
    Direct stdin and the generated PowerShell/Git Bash command passed, including paths
    with spaces and shell metacharacters, malformed input and a five-second stdin deadline.
    The collector did not initialize desktop settings or persist unrelated JSON fields.
  - Mixed WPF checks exercise both languages, all themes, 80/100/150% popup zoom, Claude
    badges/aliases on cards and widgets, receipt/stale messaging, hidden Codex credit
    controls and 470x400 connection/management layouts. Final Korean-dark and English-light
    mixed views, the setup guide and widget renders were visually checked with synthetic data.
  - No real Claude session, account authentication or reset-credit redemption was performed.
    A user must connect each profile's generated statusLine command in the corresponding
    Claude Code settings and use Claude Code to receive live data. Official statusLine has
    no verified account identity; profile attribution is explicitly local and user-configured.

- Earlier Codex-only main: single-account widget identity (2026-09-14): the widget used to hide the account name
  whenever only one profile existed, regardless of its nickname. `FloatingWidget.BindAccount`
  now shows any selected account's existing `DisplayName`; `App.xaml.cs` no longer passes an
  account-count visibility flag. The shared nickname/email/localized fallback rule is reused.
  `AccountUiChecks` reproduces the missing single-account email before the fix and adds
  48 offline WPF renders across English/Korean and Dark/Light/System. Cases cover empty and
  whitespace nicknames, configured nicknames, refreshing/stale/signed-out states, long-email
  ellipsis/full tooltips and clearing the identity after account removal. Existing 0/1/3/8
  account and long-name checks remain. Synthetic dark/light previews were visually inspected.
  Full `./dev-run.ps1` passed restore, Release build (0 warnings/errors), all 1,047 unit
  tests, 15 installer scenarios, 48 new identity renders, 120 existing account renders,
  180 widget DPI/layout renders and 36 production renders. Self-contained win-x64 publish
  contains exactly `CycleArc.exe`; local replacement/startup succeeded. Verification of the
  updated executable on the other PC remains a user-side check; no live-account quota read
  or authentication change was needed to reproduce this presentation issue.

- Earlier Codex-only main: development launcher date regression (2026-09-14): reproduced the reported 23 failures
  in `PrimaryIndexSchemaSignalTests`, `ConversationSchemaHealthTests` and
  `IsolatedConversationFailureTests`. Their fixed September 6 fixtures were filtered out
  when the system clock moved into a later quota period. The retained legacy tests now use
  a fixture-aligned `MutableClock` in both `SyncEngine` and `ConversationParser`, including
  restarted engines and presentation snapshots. Existing cases remain; added assertions
  verify body fetches, completion timestamps and deferred failures after restart. Fatal-auth
  and paused-run checks explicitly advance the clock to keep timestamp-preservation checks meaningful.
  All 56 affected-class cases passed. The complete `./dev-run.ps1` run passed restore,
  Release build (0 warnings/errors), all 1,047 unit tests, 15 installer scenarios,
  120 account WPF renders, 180 widget DPI/layout renders and 36 production WPF renders.
  Self-contained win-x64 publish produced exactly `CycleArc.exe`; local replacement and
  startup succeeded. This changes test setup only; live-account quota behavior was not
  separately revalidated.

- Repository rename and default-branch screenshots (2026-09-12): repository, badge,
  download/issue links, clone instructions and the app's About link use `frozenvoice/cyclearc`.
  The default-branch update includes all 12 previously verified CycleArc production-view
  PNGs with synthetic data. Historical releases retain their original executable names;
  current source builds produce `CycleArc.exe`.
  `./dev-run.ps1 -NoLaunch` passed restore, Release build (0 warnings/errors), 1,047 unit
  tests, 15 installer scenarios, 120 account WPF renders, 180 widget DPI/layout renders,
  36 production WPF renders and one-file self-contained win-x64 publish. Local replacement
  and startup passed; the installed SHA-256 matches the validated artifact:
  `8FD53A931C652402A2709C2C51A198C0BF85493476E70048B8DF333956A09E2E`.
  This link/documentation update adds no behavior or regression-test cases and needs no
  additional live-account verification.

- CycleArc branding and provider labels (2026-09-12): `./dev-run.ps1 -NoLaunch` passed
  restore, Release build (0 warnings/errors), all 1,047 unit tests, 15 installer scenarios,
  120 account WPF renders, 180 widget DPI/layout renders and 36 existing production renders.
  The self-contained win-x64 publish contains exactly `CycleArc.exe` (product metadata: CycleArc).
  Local replacement/startup passed; installed SHA-256 matches the tested artifact:
  `808044C391F889F7B78B8F6021D4FDA43F5BCEDB23A6F8530A6D088A9289B6BA`.
  - Changed presentation files: `UiText`, `AccountSummary`, shared `CodexProviderBadge`,
    Flyout, FloatingWidget, About, Accounts/Settings and TrayController; application theme
    resources provide explicit provider-badge colors. Project/manifest metadata, App Server
    client identity, the launcher/installer and Windows artifact names use CycleArc.
  - Product-identity tests cover both languages, retained storage/mutex identifiers and the
    renamed handshake. Two new startup cases cover owned commands from both earlier product names and
    reject unrelated installations or commands. Installer tests cover all five deployment/
    retry/rollback outcomes for CycleArc and both earlier executable names.
  - WPF checks verify visible Codex badges in 0/1/3/8-account views, selected details and
    widgets, including long Korean/English names, every quota status, 80/100/150% zoom,
    all three themes and a minimum text contrast of 4.5:1. Widget alignment now checks the
    complete title/provider/usage stack; baseline and pixel-formatting checks remain.
  - All 12 documentation PNGs were regenerated from production views with synthetic data
    and visually inspected. Codex remains the only supported provider; no Claude/Gemini
    integration or data-format migration was added. No new browser login or reset-credit
    redemption was exercised, and live-account quota refresh was not independently verified.

- Multi-account README examples (2026-09-11): eight new 2x PNGs show the production
  popup and account manager in English/Korean and Dark/Light themes. All use fictional
  Personal/Work/Research profiles, `example.invalid` addresses and sample 18/64/91% usage;
  Work is selected and Research is stale. The manager is scrolled to show every order button.
  `--screenshots artifacts/readme-multi-account` exported 12 views; only the eight new
  account images were copied to the docs, and all eight were visually inspected. The
  exporter uses `OfflineApp` and `RenderTargetBitmap`, with no user account/settings access,
  Codex home inspection, live requests or desktop capture. README explanations match the
  displayed used/remaining values, selected-account scope, saved-data label and controls.
  All 21 local documentation links resolve. `./dev-run.ps1 -NoLaunch` passed restore,
  Release build (0 warnings/errors), 1,045 unit tests, five installer scenarios, 120 account
  WPF renders, 180 widget renders, 36 existing WPF renders and single-file win-x64 publish.
  This documentation/exporter change required no new live-account verification.

- Connection guidance, local nickname icons and account order (2026-09-11):
  `./dev-run.ps1 -NoLaunch` passed restore, Release build (0 warnings/errors),
  1,045 unit tests, five installer scenarios, 120 account WPF renders, 180 widget
  DPI/layout renders, 36 existing WPF renders and one-file self-contained win-x64 publish.
  Two new core tests verify saved account order after restart, unchanged selected snapshot
  and cache files, no refresh request, and boundary/invalid moves. The WPF checks additionally
  verify popup ordering, movement-button targets/boundaries, visible first-use instructions,
  all expanded guidance in a 470x400 window with the last account reachable, local initials
  (Latin, Korean and combined emoji), stable icon color/contrast and retained editing state.
  Korean dark and English light account management, expanded guidance, usage overview and
  Connection settings were rendered and visually checked with synthetic data.
  Official account documentation and the installed 0.147.0 generated schema expose email/plan,
  not a ChatGPT web nickname or avatar; no web profile scraping was added. Authentication and
  quota request paths are unchanged. This change did not require another live login or a real
  reset-credit use; order/persistence checks used isolated synthetic profiles.
  Local replacement/startup passed with the account-management entry point, and the
  installed executable's SHA-256 matched the verified staging artifact.

- Multi-account support (2026-09-11): `./dev-run.ps1 -NoLaunch` passed restore,
  Release build (0 warnings/errors), 1,043 unit tests (50 added cases), five installer
  recovery scenarios, 120 multi-account WPF renders, 180 widget DPI/layout renders and
  36 existing production WPF renders. win-x64 self-contained publish contained one executable
  under the then-current product name. Local replacement/startup passed and its SHA-256
  matches the validated staging artifact. An earlier restore reported NU1900 feed warnings;
  the final complete run had no warnings.
  - Core cases cover generated account/login shapes, child-only home isolation, legacy
    settings/cache compatibility, 13-profile registry round-trip/backup recovery, malformed
    registries, known-home discovery/deduplication, removal without data deletion, identity
    changes, stale cache isolation, selection persistence and account-bound credit actions.
  - Deterministic gated-process tests cover six-account refresh with two concurrent reads,
    shared-refresh ownership, cancelled waiters, independent account failures and one
    interactive login alongside another account's read. Login tests cover early notifications,
    wrong login IDs, invalid URLs/handshakes, success followed by signed-out verification,
    cancellation, timeout and cleanup after a late process start. A real Node fixture verifies
    that a large UTF-8 stderr stream continues draining beyond the diagnostic budget.
  - WPF cases cover 0/1/3/8 accounts, both languages, all three themes and 80/100/150% popup
    zoom. Account selection does not initiate refresh, busy/cancel progress remains visible
    until cleanup, and a credit action retains its confirmed account through a nested UI
    selection change. A display-timer update interrupting account-name editing was reproduced;
    the new regression passes after the fix. Korean dark overview and English light management
    renders were visually inspected using synthetic metadata.
  - Live verification used installed Codex 0.147.0 and the production login/manager/client
    paths. The user completed official browser login with a second distinct email account.
    Both homes returned available quota metadata (2% and 99% used at the login check), and a
    fresh verifier process loaded both persisted profiles and returned 3% and 99%. The original
    Codex identity remained unchanged, home paths were separate and the checks reported process
    cleanup. An initial same-account login also exercised the matching-identity indication.
    No model turn, real reset-credit consumption or direct credential-file access was performed.
  - Live scope: one linked default home plus one app-owned home. Additional custom-home
    discovery, more than two accounts, cancellation/offline failures and first-use selection
    were covered with synthetic tests. Same-email workspace separation cannot be established
    from this protocol's email/plan projection; no such claim is made.
  - Opt-in diagnostic commands: `dotnet run --project tests/CycleArc.UiSmoke -c Release
    --no-build -- --live-accounts read` checks existing profiles; use `login` to explicitly
    add a managed profile or `relogin` to sign into the last managed profile again. These
    diagnostics are excluded from ordinary tests/CI and print only projected status and
    percentages. Browser login requires the user.

- Selectable automatic refresh: defaults to five minutes and persists 1/2/5/10/30/60-minute
  choices independently of retired history-sync settings. Restore, Release build (0 warnings/errors),
  993 unit tests (21 new schedule cases), 36 production WPF renders, 180 widget DPI renders,
  five installer scenarios and win-x64 single-file publish passed. WPF checks cover all choices,
  Save/Cancel, live timer updates and compact-window scroll access in both languages/all themes.
  Korean dark and English light connection-tab renders were visually checked. Successful refresh
  completion restarts the timer; failed automatic attempts retain a two-minute minimum cooldown.
  Live-account polling over real minute intervals was not exercised for this change.

- Widget native-height alignment: reproduced on the home PC's three 4K monitors at 100% DPI:
  the shown window/content was 39 DIP high despite a 33 DIP content request, leaving 9 DIP
  above the status row and 15 below. Centering the status stack fixes the allocated-height
  case. The new regression failed before the fix and passed after it. 180 offline renders
  cover 100/125/150/175/200% layout DPI, both languages, all three themes, extra allocated
  height and available/stale/recovered states; native window checks pass on all three monitors.
  Korean dark previews at 100% and 150% were visually checked. This is layout validation
  with synthetic metadata; no real reset credit was consumed. Restore, Release build
  (0 warnings/errors), 972 unit tests, 36 existing WPF renders, five installer scenarios,
  single-file win-x64 publish and local replacement/startup also passed.

- Widget restart/credit actions: restore and Release build passed (0 warnings/errors), 972 unit
  tests passed, 36 WPF renders plus offline confirmation/cancellation/single-flight checks passed,
  five installer scenarios passed, and publish produced one self-contained win-x64 executable.
  The WPF harness suppresses production startup and uses the production DPI manifest.
  An actual secondary-monitor edge-position regression was reproduced; after correction the
  installed widget retained its original physical position across replacement and another process
  restart. Reset redemption was tested only with synthetic processes/delegates: selected ID,
  idempotency, malformed outcomes, failed handshake, cancellation, refresh/use serialization,
  stale blocking and exclusion of credit IDs from cache. No real reset credit was consumed.

- Widget alignment/DPI: removed the first row's asymmetric 6 DIP top margin and reused
  AppWindow pixel rounding, device snapping and Display text formatting. WPF startup now
  declares PerMonitorV2 in the executable manifest. Regression checks cover centered text
  and inherited rendering options in both languages/three themes, plus manifest wiring.
  Restore, Release build (0 warnings/errors), 956 tests, 36 WPF renders and win-x64
  self-contained single-file publish passed. Synthetic widget preview was visually checked.
  Physical mixed-DPI monitor transitions and transparent-window text clarity remain manual checks;
  no live-account access was needed.

- Public documentation: English README, Korean companion guide and four production WPF
  previews were prepared with synthetic quota data. The PNGs were visually inspected in
  dark/light themes; README relative links resolve. The exporter does not start the app
  or access accounts/settings. Restore, Release build (0 warnings/errors), 955 tests,
  36 WPF renders, five installer scenarios and the single-file publish passed.
  A targeted scan of 1,424 Git-history blobs found no matches for the checked private-key,
  GitHub/OpenAI/AWS-key or JWT patterns and no tracked sensitive data-file paths.
  This is a targeted check, not a guarantee that arbitrary secrets cannot exist.

- Reliability improvements: restore, Release build (0 warnings/errors), 955 tests,
  36 WPF renders and five isolated PowerShell installer scenarios passed. Completion timestamps,
  recent-failure cooldown boundaries, invalid/off-screen widget positions, atomic settings writes,
  corrupt/missing primary recovery and locked replacement are covered. WPF checks also cover
  dispatcher ownership/disposal, fixed versus System themes, widget recovery persistence and
  reset-on-save intent without mutating settings on Cancel. Installer tests cover transient/permanent
  locks, staging failure and failed startup with previous-version restart. Single-file publish and
  actual local replacement/startup passed in one launcher invocation.
  Physical monitor removal/DPI changes and live Windows theme toggles remain manual checks;
  account access uses the existing protocol and was not separately revalidated for these changes.

- Popup zoom: restore, Release build (0 warnings/errors), 934 tests and 36 WPF renders
  passed. Shortcut logic covers Ctrl +/-/0, shifted plus and keypad keys; normal keys
  and Ctrl+Alt are ignored. Settings default/round-trip/bounds and refresh preservation
  are checked. Popup rows render without overlap at 80/100/150% in both languages and
  three themes. Single-file publish and local replacement/startup passed after retrying
  the known transient directory lock. Physical keyboard input was not automated.

- Widget normal-state notice is collapsed, including its margin. All quota statuses
  and recovery to normal are checked in the WPF smoke suite across both languages and
  three themes. Restore, Release build (0 warnings/errors), 925 unit tests and 24 renders passed.

- Combined used/remaining row: restore, Release build (0 warnings/errors), 925 tests,
  24 WPF renders with row-overlap checks, single-file publish and local app startup passed.
  Korean/English weekly and five-hour labels, 0/100% and unknown percentages are covered.

- Last-checked elapsed time: Release build (0 warnings/errors), 918 tests and 24 WPF
  renders passed. Unit tests cover minute/hour/day boundaries, Korean/English, future
  timestamps and last-success vs failed-attempt timing. WPF checks use the real card
  width and reject overlapping last-checked text. Single-file publish and local app
  replacement/startup passed (the first replacement hit a transient folder lock; retry succeeded).

- Extension cleanup: restore, Release build (0 warnings/errors), all 903 remaining tests, and win-x64 self-contained single-file publish passed. Two obsolete extension-file consistency tests were removed; retained .NET regression tests remain.

- Product rename: clean restore and Release build passed with 0 warnings/errors;
  907 tests passed. New checks cover App Server client identity, both localized product
  labels and unchanged legacy settings/cache/registry/mutex identifiers.
- `CycleArc.UiSmoke` loads production App/XAML without starting the app or accessing
  an account. All 24 window renders passed across Korean/English and Dark/Light/System.
  This smoke check also runs in Windows CI and the development launcher.
- The earlier project rename produced one win-x64 self-contained executable under its then-current name.
  No live-account refresh was performed for this source/project rename.
- Release build: 0 warnings/errors; 907 tests passed, including shared-refresh ownership,
  waiter cancellation, retry after failure, unknown-vs-zero and cached identity-state tests.
- CI artifact-path parsing covers LF, CRLF, tab and space delimiters.
- Single-file Windows x64 self-contained publish verified: one executable under its then-current name,
  with no browser extension, native host, WebView2 or external .NET runtime files.
- Header logo scales a 24 DIP vector canvas into 20 DIP; WPF stroke bounds fit completely inside the canvas.
- WPF flyout/settings rendered in dark and light themes using stored Codex quota metadata.
- Live standalone executable: refreshed successfully at 14:48:28 KST on 2026-09-07; server weekly usage 8%, remaining 92%. Chrome/Edge/Whale old native registrations absent; only the desktop app process remained.
- Notification-icon replacement: production source/project guards pass and assembly reflection
  confirms retired taskbar strip/Win32 types are absent. No overlay is instantiated.
- Settings General/Widget/Connection pages rendered in Korean/English, dark/light, and compact
  sizing. Save/Cancel and disabled widget options checked through the WPF probe.
- Reset countdown boundaries, unknown/partial expiries, duplicate credit IDs, malformed
  counts, root-container precedence and old-cache loading covered by regression tests.
- Read-only live App Server check returned three available credit expiry timestamps;
  the bounded client reported child-process cleanup. Only projected quota metadata was used.
- Flyout renders the supplied two-card layout in dark/light and Korean/English. Quota labels
  and values pass overlap checks; eight expiry groups scroll without truncation. Multiple
  windows, stale, signed-out and unavailable states were rendered.
- Widget pure tests cover click jitter, successive screen deltas, negative coordinates and
  returning to the start after a drag. WPF gesture-handler tests with injected coordinates
  verify 80x40 DIP movement, one save, no accidental open, click opening and capture-loss handling.
  Physical mouse automation was unavailable: its kernel failed at sandbox ACL initialization.
- Compact flyout renders at 440x436 DIP for the three-credit snapshot. Widget-menu callback
  test confirms close fires once without exit; persistence/hide wiring has a regression test.
- Accordion WPF checks pass: 440x436 expanded, 440x317.33 collapsed, refresh preserves collapse,
  and 1/3/8 credit date groups keep the same expanded height. Dark/light and Korean/English render.
- Credit help WPF button-event regression: open, refresh while open, second-click close,
  third-click reopen, and parent-hide close all pass.
- Sliding refresh bar removed. WPF probe confirms identical 436 DIP height before, during
  and after refresh for the same snapshot in dark/light and Korean/English; busy button stays disabled.
- Runtime checks: verify actual Codex refresh, no ChatGPT HTTP/SQLite collector startup,
  no native host registration, saved window position and tray/refresh behavior.
- A fresh PC requires installed Codex CLI; official browser sign-in can be started from
  **Manage accounts**. No browser-extension pairing is part of setup.

## Historical ChatGPT checks (retired; do not use as CycleArc setup)

The extension source and its CI checks have been removed. Commands and extension setup
below document historical validation only and require an old checkout from Git history.

# Manual validation

ProMeter reconstructs usage from ChatGPT account history. These checks require a real signed-in Pro account. Live ChatGPT compatibility is not claimed until they pass.

## Companion pairing

1. Load the unpacked `extension/` in Chrome or Edge.
2. Register the Chrome/Edge native host from Settings with that extension ID.
3. Sign in to ChatGPT in that normal browser. Do not use WebView2 for Google/Microsoft/Apple.
4. Click **Connect to ProMeter** in the extension popup.
5. Run the first manual sync. Sign-in alone must not scan history.

## Multi-device

1. On this PC, open the tray flyout and note the GPT Pro count.
2. On the Android ChatGPT app, send one GPT-5.6 Sol Pro or GPT-6 Pro message.
3. On this PC, choose **Sync now**.
4. Confirm the Pro counter increases by 1.

## Another PC

1. Use ChatGPT on a second Windows PC with the same account.
2. Sync on the machine running ProMeter.
3. Confirm the remote usage appears.

## Reasoning

1. In ChatGPT, send one GPT-5.6 Sol message with Extra High (`매우 높음`).
2. Sync.
3. Confirm **SOL REASONING → Extra High** increases by 1.
4. Confirm the Pro meter does **not** increase for non-Pro Sol reasoning.

## Regenerate

1. Send one Pro message.
2. Regenerate the response.
3. Sync.
4. If the conversation endpoint returns every branch `request_id`, the Pro count should increase by 1 for the regenerate.
5. If only the current branch is returned, Coverage should stay Estimated/Good and this limitation should remain visible.

## Archive

1. Use Pro in a chat, then archive that chat.
2. Sync.
3. Confirm the current-period Pro count still includes that usage.

## Project

1. Send a Pro message inside a ChatGPT Project.
2. Sync.
3. Confirm the event appears and Coverage lists Projects as available.

## Temporary / deleted

1. Use Temporary Chat or delete a conversation.
2. Confirm those turns do **not** appear after sync.
3. Coverage should continue to list Temporary and Deleted as unavailable.

## Official export

1. From ChatGPT Settings → Data Controls, download `conversations.json` if available.
2. Import it from ProMeter Settings.
3. Import the same file again.
4. Confirm usage counts do not double.

## Theme readability (Dark and Light)

Check each screen in Dark, then repeat in Light (Settings → Theme):

- Main
- Settings
- Flyout
- Coverage
- Welcome
- About

Confirm labels, text boxes, combo boxes and dropdown items, checkboxes, tab headers, DataGrid text/headers, and flyout values stay readable. No black/default text on a dark background, and no washed-out light text on a light background.

## Browser companion with VPN left on

Do not disable the browser VPN or proxy, switch browsers, or weaken browser security.

1. Keep the VPN/proxy enabled in Edge or Chrome.
2. Confirm chatgpt.com itself loads and is signed in in a normal tab.
3. Confirm the companion popup shows connected to ProMeter.
4. Leave that ChatGPT tab open (or let ProMeter open https://chatgpt.com/ and sign in there, then retry).
5. Run a manual sync.
6. Confirm ProMeter does **not** tell you to disable VPN.
7. If ChatGPT returns 403, the UI/log should say `ChatGPT rejected the page request (403)`, not `ChatGPT session expired`, unless the ChatGPT tab is independently signed out.
8. If no ChatGPT tab exists, the status should be `Open/sign in to ChatGPT, then retry`.
9. If MAIN-world page execution is blocked, the status should be `ChatGPT page bridge unavailable` rather than a silent service-worker fetch.


## Browser page timeout recovery

`node extension/test-companion.js` includes synthetic regressions for a hung session fetch,
response body, backend body, and 401 refresh; shared authentication recovery; late session
completion; injection before document idle; frozen/discarded tab preference; and late Chrome callbacks.
No real account content or credentials are used in these tests.

Live check after reloading the unpacked Edge extension:

1. Activate an already signed-in ChatGPT tab, then run ProMeter's full manual history sync.
2. Confirm account/index requests resume and the completed reconstruction is displayed.
3. Repeat with a background ChatGPT tab and, separately, an Edge sleeping tab. The companion
   should activate the same sleeping tab once and resume. It must not focus the browser window,
   reload the user's conversation, disable VPN, or reset stored usage.
4. Confirm stalled requests fail within the documented deadline and a later retry is not held by
   the previous session promise. `Connection required` can also reflect a previous BridgeTimeout;
   inspect the safe sync failure category rather than treating that label as proof of logout.

Live result on 2026-09-07: after the user reloaded/reconnected the fixed-ID Edge companion,
manual history sync completed at 13:28:36 +09:00 with `UpToDate`, `coverage=Estimated`,
and zero failed conversations. This verifies history transport recovery, not an authoritative
remaining-quota count. Subsequent 13:37–13:38 retries failed at page preparation, so this earlier success alone did not establish a complete fix. Version 5 adds bounded same-tab wake-up recovery; verify this with the deployed version.


## Unknown-reset Monday regression

- With no configured/confirmed reset, weekend Pro observations must remain in **Last 7 days reconstructed**
  after Monday midnight. Never turn the default Monday preference into a quota reset.
- No next-reset date is displayed until there is an applicable anchor. Server counts and configured
  reset periods still follow their original rules; local-calendar Sol analytics are unchanged.
- `RollingProHistoryTests` uses synthetic weekend, too-old, and future requests to verify the boundary.

- Reset lookup fallback regression: empty init followed by model-limit metadata must recover reset timing; an ordinary model catalog must never manufacture a reset. Bridge version 6 requires extension Reload; live reset retrieval remains unverified.

## Cross-PC verification, 2026-09-07

- After extension Reload, live sync completed at 14:17:43 KST: UpToDate / Estimated,
  34 loaded conversations, 0 failed; archived and 9 project indexes were checked.
- Current local server-status metadata still has no model limits or retained reset.
  Provider fallback did not recover a reset from this live response.
- The user-referenced home conversation records a prior reset around
  2026-09-06 14:20:14 KST and a reconstructed count of 12. The attached log examined
  here did not independently establish that reset timestamp.
- A read-only production QuotaEngine calculation over the freshly synchronized local
  metadata produces 12 with that historical-chat anchor, versus 72 in the rolling
  seven-day window. No server-status/settings values were overwritten from chat text.
- Account-history collection supports cross-device reconstruction; identical current-cycle
  displays on fresh PCs remain unverified until the same evidenced reset boundary is
  available on each PC. A successful scan does not establish authoritative billed usage.

## Multi-account floating widget, 2026-09-17

- The widget now projects `UsageAccountOverview.Accounts` through `WidgetAccountModel`, which
  reuses `CodexRingPresentation`, `CodexDisplayFormatting` and `ClaudeUsagePresentation`. It adds
  no collector, request or timer: the existing one-minute display timer and the two-second passive
  read already rebind it, so a countdown tick costs no network call.
- `WidgetGridLayoutTests` covers wrapping in DIP against the work area of the monitor the widget
  sits on: 1/3/5 accounts on one row when it fits, 3+2 at 760 DIP, 2+2+1 at 520 DIP, a whole module
  on a work area narrower than one module, and bounded vertical scrolling for 24 accounts on a
  300 DIP-tall work area. Column count is never capped at five.
- `WidgetAccountModelTests` covers every reported period being shown with its own remaining
  percentage and its own reset, the Auto/5-hour/Weekly preference choosing only the ring, unknown
  percentages staying `?`, a missing reset staying **Reset not provided**, a passed reset staying
  **Awaiting refresh** rather than restarting a cycle locally, and identity mismatch, sign-out and
  awaiting-usage showing no cached numbers.
- WPF evidence is produced by `CycleArc.UiSmoke --widget-accounts`: 1/3/5 accounts, the wrapped
  5-account row, mixed one-period and two-period accounts, and long names, missing resets, stale
  data and authentication failure, each in EN/KO and Dark/Light. `WidgetDpiChecks` runs the same
  three-account content at 100–200% in both languages and all themes.
- Not verified here: this change was authored on Linux, where the WPF projects cannot build, so
  the build, the unit tests and every UiSmoke render listed above were left to the Windows CI job
  rather than run locally. Multi-monitor recovery is exercised only through the synthetic
  `ScreenRect` work areas and whatever monitors the CI runner reports; it is not evidence of a real
  multi-monitor desktop. `docs/images/widget.png` is produced from the production widget with three
  synthetic accounts (`DocumentationScreenshots`); it is not a live-account capture.

## Widget relayout display and recovery, 2026-09-18

- Relayout now applies the arranged DIP size to the HWND (`SizeToContent` can keep a previous
  wrapped width, and WPF Width can follow `SM_CXMAXTRACK`) before clamping into the same target
  work area. Tests inject monitor rectangles only; `RecoverTo` uses `RecoverInto` on that path
  whether the list is injected or live.
- `WidgetLayoutChecks.RelayoutOrder` records injected vs host work areas, LastLayout, DesiredSize,
  RenderSize, ActualWidth/Height and `GetWindowRect`, requires a `Moved` event when the origin
  must change, and round-trips DIP plus `WidgetPixelLeft/Top` through an isolated `SettingsStore`.
  It does not read or write `%LOCALAPPDATA%\ProMeter`.
- Capture of a shown widget uses the live `RenderSize`. A five-column primary render that uses the
  injected 1920×1040 DIP work area is not a claim that the CI host monitor is that wide.
- Not run: installed-app update/removal, real-account quota requests, or changing this PC's
  monitor layout. Dual-monitor wrap/recovery is the injected `ScreenRect` path plus whatever
  monitors the host already has.

## Independent widget and detail-card size, 2026-09-19

- The reported symptom, "`Ctrl` +/- at the widget resizes the detail card", had two causes and
  neither was a shared zoom value. `FinishDrag` raised `FlyoutRequested` for every click,
  including the header and empty chrome, so `App.ShowMain` activated the detail card and the
  keyboard went with it; and the widget had no zoom of its own, so the only handler that existed
  belonged to `FlyoutWindow`. A press on an account still opens and activates the card; a press
  on the header or empty chrome now only focuses the widget.
- `AppSettings.WidgetZoomPercent` is stored and normalised separately from `FlyoutZoomPercent`.
  `FlyoutZoom` is shared arithmetic only: neither window reads or writes the other's value, and
  restoring a saved value is silent, so a clamped value is not written back over what was chosen.
- `WidgetZoomChecks` (`CycleArc.UiSmoke --widget-zoom`) is 531 checks against real shown windows
  and the real click gesture, not the zoom helpers alone. Focus separation is asserted through
  `GetActiveWindow` and `Keyboard.FocusedElement`: with the detail card active, a widget header
  click returns the keyboard to the widget and does not re-activate the card. It also covers
  account click vs header click, drag vs button click, button/keyboard parity, one step per
  keystroke, the 80% and 150% limits with `Ctrl` `0` escaping either end, `Ctrl`-less and
  `Ctrl+Alt`/`Ctrl+Win` combinations being declined by both windows, header fit and order at
  1/3/5 accounts and 80/100/150% in EN/KO and Dark/Light, and a saved size surviving reload and
  recreation through a real `SettingsStore`.
- `FlyoutActivationChecks` gained the complementary case: a header click changes neither whether
  the popup is shown nor which window is active. Its existing click helper now presses an account
  module, which is the gesture that opens the popup.
- `ArrangedSize` mixed two coordinate spaces once the panel could scale: the grid wraps in
  unscaled child DIP while the panel's `DesiredSize` is already transformed, so a zoomed widget
  would have been given an HWND sized to the unscaled grid. At 100% the two are equal, which is
  why nothing caught it before. The capture helpers had the same mistake and cropped the picture;
  `WidgetFixture.RenderWidget` and `AccountUiChecks.RenderCurrent` now take the applied scale.
- `IndependentWindowZoomTests` pins the settings contract: separate values, per-window
  normalisation, an absent widget value opening unscaled, and an explicitly null one leaving the
  file unreadable so the store keeps the last good copy - the same rule as every other number in
  that file, which this change does not alter.
- Previews affected by the two new header buttons were regenerated from the production views with
  synthetic accounts (`CycleArc.UiSmoke --screenshots`): `widget.png` and the detail-card images.
  `settings.png` also differs from its checked-in copy, but for an unrelated earlier drift in the
  tray-icon explanation text, so it was left alone. Fourteen of the exported previews are not
  byte-stable between two runs of identical code because they contain relative times; a byte
  difference in those is not evidence that a change affected them.
- Run locally on Windows: `dev-run.ps1 -NoLaunch` (exit 0, 1574 unit tests, full UiSmoke).
- Not run: any live account request, and any installed-app update or removal. `package-verify`
  exercises an isolated portable root, which is not an installed-app update. The multi-account
  and zoomed layouts use injected `ScreenRect` work areas and synthetic accounts throughout.

## Widget period alignment, 2026-09-19

- Five-hour and weekly labels reserve the same marker gutter and share the remaining value's
  font size and baseline. Each period uses a 16-DIP primary line and a 14-DIP reset line;
  the two periods and their 4-DIP gap match the 64-DIP ring. Single-period and two-period
  accounts therefore keep their rings aligned across the row.
- An immediate remeasure after binding includes a newly visible status line, before WPF's
  deferred parent invalidation. The existing shown-window status/rebind regression caught
  this as a clipped module and now passes without changing its bounds assertions.
- `WidgetMultiAccountChecks.CheckAlignment` compares label starts, text baselines, right
  edges, period-block/ring centers and rings within each account row. It also runs in the
  zoom and DPI suites. The missing-reset fixture reproduces 100% left for five hours and
  77% left for the week using an invented Claude account.
- The DPI fixture applies its scale at the window root so a synchronous module remeasure
  inherits the simulated DPI throughout the visual tree. Text-DPI equality remains asserted.
- Focused checks passed locally: 24 multi-account renders, 151 layout checks, 531 zoom checks,
  and 180 DPI/layout renders plus native windows on three monitors. Inspected EN/KO, Dark/Light,
  80/150% widget sizes and 125% DPI; updated only the affected `docs/images/widget.png` preview.
- Final local gate: `dev-run.ps1 -NoLaunch` passed in 4m20s, including 1,574 unit tests,
  full UiSmoke, single-file publish and package/rollback component checks. No live account
  request or installed-app replacement was performed.

## Build-local previous-statusLine fixture, 2026-09-20

- A normal `build-local.cmd` run passed 1,574 unit tests and the built-executable WPF checks,
  then stopped in `publish`: the single-file receiver's Git Bash bridge check reported
  exit 0 with empty stdout/stderr. The same published executable subsequently passed the
  focused check with the normal Windows PATH. The original log did not retain the inner
  forwarding failure, so it does not establish a particular OS error or timeout.
- The synthetic previous statusLine no longer starts another PowerShell inside the
  production four-second forwarding budget. A UiSmoke child reads stdin through EOF,
  requires the same exact five-hour marker, and emits the same Korean/ASCII line. Missing
  quota input is explicitly rejected. The generated production wrapper still runs through
  both PowerShell and Git Bash, with authentication, receipt and output-preservation checks.
- Process failures now include elapsed time. Production forwarding behavior and the
  four-/ten-second deadlines are unchanged; this removes nested fixture startup variance,
  not a claim that every external statusLine command can finish within the deadline.
- The repaired checkout passed `build-local.cmd -Fast` with the persisted Windows PATH,
  including the Store-installed PowerShell 7 entry point. `-Fast` reused the 1,574 passing
  unit tests for unchanged application/unit-test code; all WPF/process checks, single-file
  publish, packaging and package verification reran and passed in 2m54s. The generated
  installer's live `CycleArc Setup` window and `awaiting-approval` state were verified;
  installation was left at its confirmation screen for the user.


## Screen-edge snapping, 2026-09-22

- `WindowEdgeSnap` is shared DIP arithmetic: detection is inclusive at 12 DIP from the
  8-DIP inset target, with independent axes, closest-candidate selection and left/top ties.
  Each production window detects only after an actual drag, after choosing its monitor and
  measuring its final content. Shift skips detection, while safety recovery remains active.
- `FloatingWidget` and `FlyoutWindow` keep their own horizontal/vertical anchors. Relayout
  reuses these anchors after zoom, wrapping, content-height and DPI/work-area changes; it
  never infers an attachment from a refresh or a legacy saved position. App callbacks save
  final positions and anchors into the existing settings store, including physical pixel
  positions for mixed-DPI recreation. Disabling clears both windows' anchors; widget position
  reset clears only the widget's. Re-enabling waits for a new drag.
- Focused verification passed: Release build (0 warnings/errors), deterministic production
  `--edge-snap` checks, and 45 `--settings-window` checks. The latter drives Save, checks the
  localized accessible name, both languages/themes, the declared size and minimum-size
  scrolling. Only `settings.png` and the new snap comparison captures were updated.
- `--edge-snap-native artifacts/window-edge-snap/native` passed on the actual connected
  monitors: primary work area `(0,0,2560,1528)` at 150% OS DPI and secondary
  `(-1920,0,1920,1032)` at 100%. For **both** production windows it used native mouse
  down/move/up, header clicks and zoom buttons at 100/150/80%, Shift release near the target,
  passive content/zoom updates with a separate foreground window, and pixel/anchor recreation.
  The negative-coordinate monitor cases also crossed the physical monitor/DPI boundary with
  a native drag. No monitor geometry or DPI was injected in this opt-in run.
- The default `--edge-snap` suite simulates production gesture state and uses synthetic
  coordinates; it is not evidence of OS mouse delivery. Core tests additionally cover
  thresholds, corners, portrait/taskbar rectangles, negative origins, removed-monitor
  recovery, oversize/invalid inputs and scaling. Existing WPF DPI fixtures inject
  100/125/150/175/200% layout DPI; they are separate from the two hardware DPIs above.
- The disable -> re-enable -> same-coordinate reattachment regression caught a stale
  flyout persistence-deduplication tuple. Applying changed anchors now invalidates that tuple,
  so the new attachment is saved even if the final coordinates match the earlier drop.
- Final local gate: `pwsh -NoProfile -File ./dev-run.ps1 -NoLaunch
  -TestResultsDirectory artifacts/window-edge-snap/test-results` passed in 5m17s:
  1,796 unit tests, complete UiSmoke (including 151 layout, 531 zoom, 45 settings and the new
  edge-snap checks), test-flavour compile, single-file publish, built/published receiver
  checks, Velopack packaging and isolated portable apply/rollback verification. The build
  reported only the two existing xUnit1031 warnings in `ChildReportFileTests` and
  `UpdateRecoverySnapshotTests`. The log and TRX are in `artifacts/window-edge-snap`.
- Native screenshots use `PrintWindow` on the synthetic HWND only, positioned at its measured
  coordinates on a neutral work-area canvas. Other apps and actual account data are never
  captured. Checked-in `edge-snap-{widget,flyout}-{100,150}.png` show the primary monitor;
  80% and secondary-monitor captures plus `native-monitors.txt` remain in the local artifacts.
- Not run: changing this PC's monitor configuration, physical monitor removal, a physical
  portrait monitor, or taskbars placed on other edges. Those geometry cases use injected
  tests. No actual account login/quota/model request, installation/update/removal, remote CI,
  push, version change, tag or release was used for this work.


## Screen-edge inset reduced to 2 DIP, 2026-09-22

- Baseline: `c08558d675b3cc5120c6be9bb492930bef5d0783`. `WindowEdgeSnap.MarginDip`
  is now 2, while `ThresholdDip` remains 12. Both windows already apply anchored placement
  after generic recovery, so their WPF drag, zoom, sizing and restore code needs no change.
  Internal layout, fonts, rings, account sizing, settings and persisted anchor formats are unchanged.
- General recovery remains 8 DIP. In particular, `ClampRecoveredAxis` previously reused the
  snap constant for non-finite input; it now has a separate private 8-DIP recovery constant.
  `FlyoutPlacement` safety clamping and `WidgetGridLayout` wrapping clearance are unchanged.
- Focused tests passed: 38 coordinate/settings/placement tests, then production `--edge-snap`
  checks for both windows. Literal 2-DIP expectations independently pin every corner and
  supplied work-area inset; both directions around each edge test 11.999/12/12.001 DIP.
  Old 8-DIP attached coordinates restore at 2 DIP, while the same unanchored position stays
  unchanged. Invalid/oversized safety recovery, independent free axes, Shift and disabled
  snapping retain their previous behavior.
- Native `--edge-snap-native` passed on actual primary `(0,0,2560,1528)` work area at
  150% OS DPI and secondary `(-1920,0,1920,1032)` at 100%. It covers native drop/release,
  header clicks, 80/100/150% app zoom, passive height/status changes without focus theft,
  and recreation from saved pixel/DIP coordinates still carrying the old 8-DIP inset.
  Both windows retain their anchors and the new inset; Shift detaches as before.
- Twelve before/after native capture pairs use identical fixed synthetic snapshots and
  matching app zoom. Every HWND width/height is unchanged; each moves exactly 6px at
  100% OS DPI or 9px at 150%. Measured gaps are 1-2px at 100% and 2-4px at 150%, within
  the existing 1px native-coordinate rounding of the 2/3px targets. After aligning window
  origins for pixel comparison, only the reset-countdown hour digit differs (the real clock
  crossed an hour boundary); other internal pixels are identical. Geometry and full-size
  captures are under `artifacts/snap-margin-2dip`, including `comparison.json`.
- The first pre-change native attempt did not reach the requested drop coordinates and
  failed its anchor assertion. A rerun with start/target/DPI diagnostics passed, as did the
  post-change run. Its cause was not established; no input logic or timeout was changed.
- Only the four current edge-snap previews were refreshed; two 100% baseline captures were
  added. The previous 8-DIP validation record above remains historical evidence.
- Final local gate passed in 5m10s: `pwsh -NoProfile -File ./dev-run.ps1 -NoLaunch
  -TestResultsDirectory artifacts/snap-margin-2dip/test-results`. All 1,800 unit tests,
  complete WPF checks (including input/focus, 151 layout, 531 zoom and 180 DPI/layout cases),
  test-flavour build, single-file publish, built/published receiver checks, installer packaging
  and isolated portable apply/rollback verification passed. Log: `artifacts/snap-margin-2dip/full-gate.log`.
- Not run: physical 200% OS DPI, monitor removal/rotation, or taskbar relocation, because
  the connected desktop remains at its existing 100/150% configuration. Other DPI/work-area
  cases use injected arithmetic/layout checks. No user installation, account or developer-tool
  configuration was changed; no push, CI run, merge, version change, tag or release was performed.

## Usage ring color bands, 2026-09-24

- Baseline: `02dc07a`. `UsageRingBands.From` classifies the unrounded used percentage of the
  limit each ring already represents: below 70 blue (`AccentBrush`), 70 amber
  (`RingCautionBrush`), 85 orange (`RingNearLimitBrush`), 100 red (`RingExhaustedBrush`).
  Exhaustion stays `IsDangerLevel` (clamped value >= 100), so 99.6% is orange and not
  exhausted even where the Codex tray glyph rounds it to 100. Stale color keeps priority
  (Claude in detail/widget, Claude/Cursor in widget, any non-available status in the tray);
  unknown values keep the gray track without a band. Fetching, authentication, storage,
  refresh, representative-limit selection, percent text and arc geometry are unchanged.
- Resources: dark amber `#F59E0B`, orange `#EA580C`, red `#F87171` (as `DangerBrush`);
  light amber `#D97706`, orange `#C2410C`, red `#DC2626`. The light ring red is deeper than
  `DangerBrush`, which stays for text, because `#F87171` measured about 2.4:1 on the light
  background. Tray icons keep their fixed dark center and use amber `#F59E0B`, orange
  `#EA580C` and the existing red `#DC2626`/blue `#2563EB`. Widget/detail tooltips and
  accessible names append Caution/Near limit/Limit reached (주의/소진 임박/소진) only when the
  ring shows a band; values and existing text are retained. The 127-character tray tooltip is
  unchanged.
- Focused tests: new `UsageRingBandTests` (boundaries 69.99/70/84.99/85/99.5/99.6/99.999/100,
  NaN/infinity/null, unknown statuses, stale priority, representative five-hour vs weekly
  window, Cursor allowance, selection independence and EN/KO labels) with the existing ring,
  surface-percent and Cursor widget tests: 98 passed.
- WPF: new `--ring-bands` check renders the production widget with eight mixed Codex/Claude/
  Cursor accounts (two different selections) and the detail popup for each, in EN/KO and
  Dark/Light: 128 cases. It asserts arc/full-circle brush per band, unchanged value-text,
  selection-border and stale colors, 99.6% not drawn full, accessible band labels, 3:1 ring
  contrast on cards (2.8:1 on the page background) and separation between band colors.
  Tray checks add band, 99.99/70/84.99/85/99.6, stale 90, Claude and Cursor cases and assert
  the rounded 99.6% ring has no red pixels. Existing usage-percent, Cursor and mixed-provider
  checks now expect the band color instead of the former blue/red rule.
- Previews: previews were exported from both `main` and this branch and pixel-compared; only
  the images whose rings crossed a band were replaced (`widget.png`, `claude-overview-*`,
  `cursor-popup-*`, `cursor-widget-*`, `cursor-tray-icons.png`). Other differences were clock
  text only. `ring-bands-*` images were added and visually inspected in both themes.
- Final local gate passed in 4m30s: `pwsh -NoProfile -File ./dev-run.ps1 -NoLaunch`
  (1,841 unit tests, complete WPF checks, test-flavour build, publish, package and isolated
  package apply/rollback verification).
- Synthetic only: no live account, installed-app update or native notification-area screen
  capture was run. Tray results are the production `TrayIconRenderer` bitmaps, not a capture
  of the Windows taskbar. Dark-theme amber is close in hue to the existing stale yellow;
  stale values are also distinguished by their value text and status row.
- 0.6.3 preparation: ring-band previews were re-exported with synthetic English-named accounts
  (Personal, Research, Design, Work, Writing, Prototype, Travel, Lab; `example.invalid` emails)
  and embedded in both README guides. The 18 version-bearing previews and the Cursor popups
  were re-exported after the version change; no user account store was read.

## Settings layout and running version, 2026-09-28

- Reworked only the production settings window: icon navigation, a keyboard-accessible
  System/Light/Dark theme picker, grouped preferences, inline widget help and expandable
  tray/connection instructions. Existing control names, enum ordering, save/cancel semantics,
  account actions and stored preferences remain intact. The wider window is bounded by the
  work area's width as well as height.
- The sidebar version comes from the running desktop assembly's informational version;
  the tooltip and accessibility name retain the complete build identifier. No release-version
  constant or available-update version is used for this display.
- Focused Release compile and 126 settings checks passed. The production views were rendered
  and visually inspected across all three tabs, EN/KO, Dark/Light, and default/minimum sizes
  (24 images). General fits at its declared size; compact tabs and expanded help remain
  scrollable. Checks cover dependent widget controls, version provenance, saved edge options,
  and Cancel preserving every editable preference and independent saved window positions.
  The unshown WPF harness uses explicit ancestor visibility and excludes text margins from
  DesiredSize when checking clipping. Refreshed only the EN/KO General documentation previews.
- Version audit before editing: the running managed desktop was 0.6.2 at `e70a88d`, while
  local and remote main were 0.6.3 at `f4e182e`. The root was resolved with
  `Get-ManagedInstallRoot`; the process path and embedded ProductVersion agreed.
- Local verification: 1,841 unit tests passed with no skips. The first full gate exposed a
  pre-existing zero-tolerance refresh-selector assertion after BringIntoView (top was
  -5.7e-14 DIP at 150% DPI). The check now locates the moved selector at the window's minimum
  size and uses the same 0.5-DIP tolerance as the settings clipping checks. The focused
  settings command also exercises all refresh choices and timer application in EN/KO and
  System/Dark/Light. The final `dev-run.ps1 -NoLaunch -Fast` passed in 4m34s, reusing those
  unchanged unit-test results and completing full WPF, test-flavour compile, single-file
  publish, published receiver, installer assets and isolated package apply/rollback checks.
- No installation/restart, live-account access or destructive installed-app update check was
  performed on this working Windows profile. Screen captures use production views with
  in-memory settings under OfflineApp.

## Separate quota colors from lookup failures, 2026-09-28

- Widget, detail popup and account-summary quota numbers now keep their normal text color
  when a lookup fails. Their usage rings use the last received percentage's band, while
  the existing stale/failure status stays yellow and bold. Unknown values remain unknown;
  the native tray's independent stale-ring policy is unchanged.
- Removed the freshness argument from the shared WPF arc/accessible-band helpers so callers
  cannot replace quota colors with request state. Status text remains part of the accessible
  widget description. There are no changes to polling, authentication, provider projection,
  caches, retry delays or saved settings.
- The rate-limit explanation was checked against the current implementation: a live Claude
  attempt verifies the profile before querying usage, HTTP 429 preserves last-good data,
  and both manual and automatic checks observe the cached retry deadline. A missing
  Retry-After falls back to one minute. This does not establish the server's unpublished
  request limit or guarantee that any configured interval avoids throttling.
- Focused verification passed: 42 `UsageRingBandTests` and 148 WPF ring-band cases. The
  new fixture retains Claude 0% five-hour / 10% weekly usage (100% / 90% remaining) through
  HTTP 429 and successful recovery, checking widget, detail and account-summary numbers
  separately from status colors. It also covers stale Cursor period-label color, stale
  90% usage, unknown values, accessible labels and unchanged selection colors.
- Visually inspected the production views with synthetic accounts in EN/KO and Dark/Light.
  Refreshed the four affected ring-band widget previews and their comparison sheet only.
  New failed/recovered previews are under `artifacts/usage-state-colors`; widget reset
  countdowns use the fixture's fixed clock. No account or credential data was read.
- Final local gate passed in 5m50s: `pwsh -NoProfile -File ./dev-run.ps1 -NoLaunch
  -TestResultsDirectory artifacts/usage-state-colors/test-results` (1,850 unit tests,
  complete WPF checks, test-flavour build, single-file publish, built/published receiver
  checks, installer assets and isolated portable package apply/rollback verification).
  Log: `artifacts/usage-state-colors/full-gate.log`. No installation/restart, live quota
  request or destructive installed-app update test was performed on this working profile.
- A read-only process audit during this change found the running desktop at
  `0.6.3+79caf01a039ea3cd156f334f617e138b7bbc477e`, with SHA-256
  `3B93C6B64D07FB3140B6683D48410EC8EA363F25E57B7F65848AA9E62C0C7102`.
  That build contains the preceding settings redesign but not this color separation.

## Cursor recent request model, 2026-10-10

- Added an opt-in Cursor hook receipt that shows the composer model of the last request (or
  its completion) received on this PC, with the limit link reported as unconfirmed. The widget
  keeps its size; the representative Cursor allowance is now named in ordinary bold text with a
  ring-coloured marker instead of the accent colour that read as "the model used last". Codex
  and Claude modules keep their accent marker.
  Contract and evidence: [Cursor](CURSOR.md#recent-request-model-from-cursor-hooks-2026-10-10).
- **Real events: not verified.** The development environment was a Linux cloud VM. A
  temporary project `hooks.json` there never received an event, so no real Cursor hook payload,
  `model_id`/`model_params` value, `user_email` behaviour or end-to-end Windows receipt was
  observed. Field handling follows the official hooks reference only. The user's Cursor
  configuration was not read or changed.
- Synthetic unit tests (Linux, `dotnet test tests/CycleArc.Tests/CycleArc.Tests.csproj -c Release`):
  61 new `CursorActivityTests` / `CursorHookInstallerTests` cases pass. They cover documented
  request/completed/aborted/error payloads, missing and duplicate fields, malformed or unsafe
  model text, prompt/attachment/path/email absence in the stored file, duplicate and late
  events, parallel sessions, account switching, eight-account cap, concurrent hook processes,
  corrupt inboxes, monitor change detection, restart from the saved inbox, unverified/protected/ambiguous accounts,
  disconnected/off states, EN/KO wording, widget periods/status unchanged, hooks.json
  preservation, idempotent install/remove, created-file cleanup, invalid/duplicate-key
  refusal, missing `.cursor`, concurrent edit, another installation's entry, edited
  lookalikes, partial status, command round trip, receiver responses, oversized input, missing
  data root, a locked inbox, and time-boxed, non-throwing uninstall cleanup.
- Rebased on `7f55059`, the full unit suite ran 2,105 tests: 2,046 pass and the same 59
  Codex/Claude/settings/shortcut tests fail as on that base (2,044 tests, 59 failures) in this Linux environment,
  where Codex executable discovery and Windows file semantics are unavailable. They are not
  evidence about this change and need the Windows run.
- `src/CycleArc` and `tests/CycleArc.UiSmoke` compile on Linux with
  `-p:EnableWindowsTargeting=true` (compile only). **Not run:** UiSmoke (default suite and the
  new `CursorUiChecks.CheckRecentActivity`), visual EN/KO Dark/Light inspection, host-DPI
  checks, the `dev-run.ps1` gates and the `--cursor-hook` process path, because WPF and
  PowerShell 5 processes require Windows. These must run on Windows before this reaches `main`.

### Windows follow-up and option sync fix, 2026-10-10

- Defect (static review): saving Off while the On connection was still writing hooks.json set a
  pending flag, but the follow-up ran from inside the still-running task, saw itself as busy,
  set the flag again and returned. The option stayed Off while CycleArc's entries remained.
  `CursorHookSynchronizer` now reruns the apply with the latest setting whenever the option
  changed during a run. `CursorHookSynchronizerTests` hold the write open and cover On→Off,
  Off→On, several changes in one run, On→Off→On, a later separate run, cancellation at exit
  and an unexpected failure.
- The recent-request clipping check compared `ActualWidth` with a `DesiredSize` that includes
  the label's 12 px margin; the text itself was not clipped. The check now adds the margin.
- Windows 11 (10.0.26300), 96 DPI host, .NET SDK 10.0.401: `dotnet build CycleArc.sln -c Release`
  succeeded; the full unit suite passed 2,112 of 2,112, including the 59 tests that fail on
  Linux; the argument-free UiSmoke exited 0 with `[ui-smoke] COMPLETE all default suites`.
  `--cursor-ui` renders of the popup row and widget in EN/KO and System/Light/Dark were
  inspected: no clipping, widget size unchanged.
- Receiver process path (synthetic, isolated): the real installer wrote a temporary
  `.cursor/hooks.json` holding another tool's `stop` hook, and each registered command ran
  through `cmd.exe` with documented-shape stdin against the Release `CycleArc.exe`. Every
  event exited 0 with `{"continue":true}` (`{}` for `stop`), including malformed input; the
  inbox held the latest completion without prompt or email; removal restored the original
  file. `beforeSubmitPrompt` took 901 ms cold and a 607 ms median (max 731 ms) over five warm
  runs, mostly PowerShell and process start. The self-contained installed build was not timed.
- Still not verified: a real Cursor event (the user's Cursor configuration was not changed),
  the installed-app path, real Korean IME composition in the accounts window, and CPU, memory or
  responsiveness measurements of the earlier UI update trimming.

### Real Cursor hook events, 2026-10-10

- With the user's approval, the user-level `%USERPROFILE%\.cursor\hooks.json` of Cursor 3.24.12
  on Windows received CycleArc entries pointing at a copied Release build with an isolated data
  root. Cursor ran them, but the first builds recorded nothing. Two causes, both invisible to
  the earlier synthetic checks:
  - Cursor starts hook stdin with a UTF-8 byte order mark, which `Utf8JsonReader` rejects.
    `CursorHookEvent.Parse` now skips it.
  - The wrapper piped PowerShell's `$input`, which decodes with the console code page. The
    agent shell used UTF-8, but the console Cursor gives hooks used CP949, which corrupted the
    byte order mark and Korean prompt text. The wrapper now copies stdin bytes to the receiver.
- Real receipt after both fixes: a completion and the next request were recorded with model
  `claude-opus-5-5` and effort `medium` under a hashed account; the stored file held no prompt,
  email, path or token count. Only key names, types and model fields of Cursor's hook log were
  inspected. Each prompt waited 1.0 to 1.4 s for the hook inside Cursor.
- Install and removal on the real file converted its LF line endings to CRLF and escaped
  non-ASCII text. Rewrites now keep line endings, the final newline and unescaped text, so a
  two-space indented file returns byte for byte after removal. The user's file was restored
  from a copy and matched its original SHA-256.
- New regressions: `ReceiverRecordsCursorWindowsInputWithAByteOrderMark` and
  `RemoveRestoresTheExactBytesOfAFileInTheSameLayout` (both fail on the previous code), and
  the UiSmoke `--cursor-hook-process` mode, which runs the generated commands through
  `cmd.exe` under code page 949 with a byte order mark, Korean text and a data path containing a
  space, apostrophe, `$` and backtick; it fails with the previous wrapper.
- Windows 11, 96 DPI: Release build; full unit suite 2,116 of 2,116; argument-free UiSmoke
  (now including `cursor-hook-process`) exited 0 with `[ui-smoke] COMPLETE all default suites`.
- Not verified: display of real receipts in an installed build (the installed 0.10.0 predates
  the feature and the test data root was isolated), real Korean IME composition, and CPU,
  memory or responsiveness measurements. The released Claude statusLine wrapper also reads
  `$input` and may share the code page problem; it was not changed here.

### Earlier-format Cursor hook entries, 2026-10-10

- Defect (review): after the byte-copy wrapper, ownership still compared only with the current
  command, so entries written by the earlier wrapper (`f61e941` to `ea83c50`, unreleased) were
  no longer CycleArc's: they showed as disconnected, turning the option off skipped them and
  turning it on added a second entry beside them.
- `CursorHookInstaller.TryRead` now also accepts that one earlier format when the decoded options
  regenerate it byte for byte; `ReadStatus` reports `Outdated`; connection replaces it in place;
  removal and uninstall delete it. With the option on, startup replaces it once.
- Regressions register entries in the earlier format (a fixture independent of the installer,
  matched line by line against the `ea83c50` source) and then check, with the new code:
  recognition and rejection of edited variants, in-place replacement next to another tool's
  hooks and restoration of the original content, removal by option off and by uninstall, and
  another existing installation's earlier entry being kept. With earlier-format recognition
  disabled, four of the five fail.
- Windows 11, 96 DPI, final code: Release build; full unit suite 2,121 of 2,121; argument-free
  UiSmoke exited 0 with `[ui-smoke] COMPLETE all default suites`, including
  `cursor-hook-process` with the byte-copy wrapper. The 607 ms median above was measured with
  the earlier wrapper; inside Cursor the byte-copy wrapper took 1.0 to 1.4 s per prompt.
- Not verified: the startup replacement in the desktop (`App`) has no automated test, and no
  real earlier-format entry from an installed build was upgraded.

### 2026-10-23 — Preserve refresh presentation when recreating the widget

- `FloatingWidgetController.Recreate` and deferred desktop/display recovery now pass the
  existing shared refresh state into `Update`. A replacement window keeps its refresh button
  disabled, tooltip and accessible name busy until the coordinator reports completion;
  recovery does not request new provider data.
- The production WPF recovery checks now replace the window through both paths while busy
  and idle, and assert the button state, tooltip and accessible name on each new window.
- Windows 11, .NET SDK 10.0.401, host WPF DPI 144 (150%), two monitors:
  `pwsh -NoProfile -File ./dev-run.ps1 -DevelopmentOnly -TestFilter FullyQualifiedName~WidgetRefreshCoordinationTests`
  passed Release compilation and 4/4 focused unit tests. Three existing nullable warnings in
  `UiReuseChecks.cs` remain; this change adds no compile warnings.
- The first argument-free UiSmoke run passed widget recovery but failed the later button
  Space-up assertion while another project's WPF fixture was open. The unchanged button
  suite then passed alone with `--widget-buttons`. After other WPF checks finished, the final
  `dotnet run --project tests/CycleArc.UiSmoke/CycleArc.UiSmoke.csproj -c Release --no-build`
  exited 0 with `[ui-smoke] COMPLETE all default suites`, including recovery, keyboard/Space,
  EN/KO Dark/Light renders, tray, zoom, pin, layout, DPI and edge-snap regressions.
- Synthetic accounts only. Native window recovery/focus runs are distinct from local
  high-contrast resource overrides; actual OS High Contrast, real account/provider calls,
  installation, packaging and remote Actions were not run. No new staging/capture directory
  was retained; pre-existing default output and dependency/build caches were preserved.

### 2026-10-25 — Representative Cursor ring follows the recent request's documented pool

- Cause: hook receipts reached the popup row and widget tooltip only. `WidgetAccountModel`
  ordered the canonical Cursor windows (Cursor Models, Other Models, Grok Bot) and
  `CodexRingPresentation.FromDetail` picked the first known one regardless of the model, so a
  Claude request with Cursor Models 100% left and Other Models 95% left still showed 100%.
  The popup and tray picked from the full snapshot the same way.
- Change: `CursorModelPools` maps documented model families to `cursor-auto` / `cursor-api`;
  `CursorRingPolicy` links a verified, at most 12-hour-old receipt to that pool's received
  window, and the popup, widget, tray icon and tray other-account summary all pass that window
  to the ring. Contract and sources: [Cursor](CURSOR.md#representative-ring-from-the-recent-request-model-2026-10-25).
- Synthetic unit tests (Linux cloud VM, .NET SDK 10.0.402,
  `dotnet test tests/CycleArc.Tests/CycleArc.Tests.csproj -c Release`): the new
  `CursorRingPolicyTests` (52 cases) parse the production `usage-summary`/Sand fixtures and
  Cursor 3.24-shaped hook payloads through `CursorHookEvent.Parse`, inbox merge and account
  attribution. They cover Claude with Cursor Models 100%/Other Models 95% selecting Other
  Models 95% (ring window, remainder, target, highlighted line, widget tooltip, popup beside-row,
  recent row and tooltip, tray window) in EN/KO; Claude/Grok/Composer/GPT switching; model id
  variants and `model_id` precedence; Auto, unknown and missing models; hook off, disconnected,
  unverified and empty; three accounts; an older generation's completion after a newer request
  and a late receipt; missing, disabled and unknown pools; expired and future receipts; a stale
  quota; identity mismatch and sign-out; and unchanged Codex/Claude rings and usage alerts.
  The full suite ran 2,415 tests (2,340 pass): the same 75 Codex/settings/shortcut tests fail as on the
  unchanged base in this Linux environment (Windows process and file semantics), and nothing
  else fails. `FlyoutCardRedesignTests` now expects the shared-policy call.
- `src/CycleArc` and `tests/CycleArc.UiSmoke` compile on Linux with
  `-p:EnableWindowsTargeting=true` (compile only; the three existing `UiReuseChecks` nullable
  warnings remain). `CursorUiChecks` now expects the Claude request to move the popup and widget
  ring to Other Models and adds Claude→Grok→Claude at widget zoom 80/100/150% and in compact
  mode, checking ring value, target, unchanged rows, highlight and size.
- **Not run:** Windows Release build, UiSmoke (default suite and the changed Cursor checks),
  visual EN/KO Dark/Light inspection, host-DPI checks and the `dev-run.ps1` gates, because the
  environment is Linux without WPF. These must run on Windows before this reaches `main`.
- **Real Cursor events: not verified in this change.** The user's Cursor configuration and
  hook setting were not read or changed. The only real model id on record is `claude-opus-5-5`
  (2026-10-10 receipt above). Ids for GPT, Gemini, Grok, Composer and Auto follow the official
  pages and this environment's model names, not observed hook payloads.
