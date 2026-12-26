# CycleArc architecture

## Active product — Codex, Claude and Cursor (2026-10-01)

Claude reset timestamps now use a separate bounded, exact-binding continuity ledger;
percentage source arbitration does not erase prior verified reset evidence. Per-window
source/time, durable invalidation, fail-closed cache recovery, CAS saves and one-minute
ordinary write coalescing are specified in [Claude reset continuity](CLAUDE-RESET-CONTINUITY.md).
No network request or credential path was added.

### Desktop startup and installation (0.6.0)

`Program.Main` routes all three headless Claude modes before Velopack startup, desktop argument
parsing, IPC and WPF. The headless paths run before Velopack so callbacks do not create desktop
state, cleanup logs or update UI. `DesktopBootstrap` gives the first desktop ownership of the
unchanged legacy mutex in the current Windows session. A later ordinary launch requests activation over a bounded,
current-user/session named pipe; autorun only probes it. The popup shows the running assembly
version. There is no dev/release precedence.

`CycleArc-Setup.exe` is the distributed installer: a small Native AOT window that shows the
confirmation, progress and completion screens and runs the embedded Velopack 1.2.0 engine with
`--silent`. Velopack's own installer is one-click by design and has no confirmation screen, which
is why the window is a wrapper rather than an engine option. The engine still performs the
installation, and the wrapper is what the checksum manifest and the release asset list describe.
The window is a frameless dark Win32 window drawn without new runtimes: `SetupScene` paints the
backdrop, text and controls into an offscreen DIB with signed-distance-field shapes and GDI
ClearType text, while every button, checkbox and text line remains a real Win32 control with
its original ID, so keyboard navigation, accessibility and `Verify-SetupUi.ps1` keep working.
`SetupWindow` keeps the installing logic. The progress bar is indeterminate because the engine
reports completion, not a percentage; the line under the heading names the real stage, and the
bar fills only once the engine has succeeded. A failure shows the log path first, then the cause and the
engine exit code, as selectable text; the wrapper still launches only the engine and the
installed app. `--selftest` checks the scaled
layout and both languages' text at 96-240 DPI; `--render-preview <dir>` writes every page as
BMP images for review. Neither opens a window nor installs anything.

A new installation goes to `%LOCALAPPDATA%\Programs\CycleArc`. An installation that already
exists keeps its own location - resolved from its registered uninstall entry, then from a Velopack
layout at either known root - so one at the former `%LOCALAPPDATA%\CycleArc` is updated in place
rather than moved or duplicated. Nothing may assume a root; `Get-ManagedInstallRoot` resolves it.
The stable launcher at the root of that directory owns desktop and Windows-startup entry points
(startup is a per-account logon-triggered scheduled task, `WindowsStartupRegistration`, with the
HKCU Run value only as a fallback or where Startup apps switched it off);
the actual app runs from `current\CycleArc.exe` beneath it. Claude callbacks use the current
executable directly because statusLine stdin/stdout forwarding must remain synchronous.

The development single-file build replaces itself in `%LOCALAPPDATA%\Programs\CycleArc-dev`, a
different directory from every managed root: both would otherwise own a `CycleArc.exe` at the root
of the same one. It is excluded from the GitHub update channel.

The independent portable distribution contains only the same verified self-contained
`CycleArc.exe` as the Velopack full package. A loose executable runs in place, without
self-installation or Velopack initialization. Portable startup skips installation/autorun/tray
registry migration, does not register Windows startup and has no managed update actions.
Explicit Velopack/Squirrel fast-exit installer hooks still delegate version validation and
exit to the SDK in unmanaged layouts, without registering managed uninstall cleanup.
The package verification's disposable `.portable` updater fixture requires these hooks;
they never reach desktop argument parsing, WPF or account startup.
The explicit `dev-run.ps1` deployment still owns the separate development installation.
Portable users exit the desktop before manually replacing the executable with a new ZIP.
Both distributions share `%LOCALAPPDATA%\ProMeter`, its backups and the legacy desktop mutex;
the first instance owns tray/widget/settings for that session. A lifetime exclusive lease on
`%LOCALAPPDATA%\ProMeter\desktop.lock` also blocks a second desktop in another session of
the same Windows account, while the original Local mutex/IPC activation contract is preserved.
Older binaries do not participate in the data lease and must be closed across sessions before
switching to these builds; the lease does not retrofit protection into historical releases.
Portable replacement keeps the folder path so passive Claude and Cursor callbacks can find
their configured executable. Moving/deleting that path requires explicit reconnection; managed
startup can still retarget verified owned callbacks to its stable current executable.

One package invocation generates Setup, full package, portable ZIP, feed and checksums.
Packaging retains the originally validated publish SHA across external packaging/setup builds
and verifies both embedded EXEs against it. Formal release verification consumes packaged
and original-publish artifacts from the same exact successful Windows run, requires the
standalone portable job, and compares all three EXE hashes and versions before publication.
Existing public release assets and tags are never changed to add portable archives.

The managed installation's update client checks the stable GitHub Releases channel 20 seconds after startup and every six
hours, downloads only after explicit user action, verifies the complete `.nupkg` SHA-256 after
download and before apply, and applies only after explicit **Restart & update**. Velopack helper
files belong to the installer. There is no automatic startup apply. Before graceful desktop exit,
an external recovery copy under `%LOCALAPPDATA%\CycleArc-update-recovery` starts in bounded
`--apply-update` mode. It verifies the old process identity, waits for exit, owns the desktop mutex
during Velopack replacement, and releases it only to start the verified new executable. A bounded
IPC readiness check covers initialized settings, accounts and tray. Replacement/startup failure
restores the verified previous files and restarts them; recovery failures preserve the external
backup and display its location. Completed backups are cleaned after the helper exits.
Before handoff, a failed preparation or a Windows refusal to create the helper can discard
only the new, verified copy and job. Brief sharing violations get three 100 ms retries, each
with renewed ownership checks. Unknown entries, redirection, changed files, persistent locks,
an uncertain launch or a helper that has started all preserve the preparation. Recovery
covers initial desktop readiness only.

The first setup launch can close the canonical legacy desktop only after verifying its current
session IPC identity and executable metadata. A development build running from a different path
keeps the first-instance policy. New IPC servers become available only after WPF startup
initializes settings, accounts and the tray. Settings, accounts and quota compatibility remain
under `%LOCALAPPDATA%\ProMeter`; no data schema migration is required.

Settings/account compatibility remains under `ProMeter`. Existing exact CycleArc callback wrappers
are migrated to the stable current executable after authenticated binding checks, so the old app
binary need not be retained solely for callbacks. Tray migration uses only recorded, verified old
executable paths; it backs up registry values before deleting obsolete path-specific notification
entries. It does not restart Explorer or rewrite opaque icon caches.

### Provider and presentation contracts

- Settings keep the existing `settings.json` schema and canonical `.bak` path. Writes
  flush a same-directory temporary file before atomic replacement. If Windows 1175
  prevents removal of an open canonical backup, the commit uses one fixed `.bak.next`
  recovery slot instead. While present, that slot holds the immediate previous valid
  settings and is preferred over `.bak` when the primary is missing or damaged.
  After a successful primary commit, a same-directory rename normalizes it to `.bak`;
  blocked backup maintenance leaves `.bak.next` intact and sets `BackupRotationDeferred`,
  rather than reporting the already committed save as a failure. No delay/retry loop,
  timestamps, new setting or growing backup collection is used. Primary commit failures
  still propagate, and damaged-primary repair preserves both valid recovery copies.
  A process-wide settings gate serializes separate stores; the desktop lease provides
  cross-process ownership. If the active `.bak.next` is also locked, save fails while
  preserving existing files. Older builds still read the unchanged primary normally,
  but on primary damage during deferred rotation they only know the older `.bak`.

- Cursor uses `CursorUsageProvider` behind the same account-service boundary. Connection
  verifies the current Windows Cursor login through the first-party profile endpoint, binds
  its identity hash and reads usage without changing Cursor's login or renewing credentials.
  Only the exact access-token row of `state.vscdb` is queried; no history is collected.
  A `cursor-safe-storage:v1:` value is unwrapped in memory with the read-only Local State
  OSCrypt key. The refresh-token row is not read.
  The token and derived session header exist only in memory. The observed endpoint and
  Windows authentication evidence are documented in [Cursor](CURSOR.md).
- Cursor's internal Auto/API lanes retain their own named rows, while on-demand, team and Grok
  limits keep their separate scope and reset timestamps. Missing values remain unknown;
  historical included-dollar accounting is never turned into the split model percentages.
  Presentation maps `cursor-auto` to Cursor Models (monthly), `cursor-api` to Other Models
  (monthly), and `cursor-sand` to Grok Bot (weekly). Names stay in English in both UI languages;
  cadence and usage wording are localized. This changes no stored field, duration, reset,
  selected-window policy or calculation. The large ring names its represented allowance.
  The widget alone summarizes at most the reported Cursor Models, Other Models and Grok Bot
  rows in that priority order, grouping their monthly/weekly cadence. Its tooltip retains all
  reported budgets, disabled allowances, exact resets and the successful observation time.
  The small ring uses the shared selection/calculation only among those visible allowances
  and names its target inside it, so an omitted budget cannot become a fourth visible limit. This is a
  display projection only; the snapshot and other surfaces keep their complete windows.
  Monthly refresh failures retain the last successful observation, and identity mismatch
  hides it while retaining the last attempt for the automatic-refresh gate. A mismatch marker
  preserves that attempt even if the primary cache commit was interrupted.
  Optional Sand/Grok failure and retry metadata are separate from monthly failure/backoff;
  its retry delay skips only the optional request. A successful monthly response remains
  Available, omits unverified Grok data and keeps its own observation time. The popup explains
  optional failure without making the monthly tray/widget status stale.
  Cursor usage-cache v2 reads v1 and separates legacy Sand failure/backoff on load. Older
  Cursor builds cannot read v2 quota caches and may need a fresh query after rollback;
  account bindings and the registry are separate and remain intact.
  Popup, tray and widget share the same provider snapshot; the Codex period selector and reset-credit
  actions do not apply to Cursor.
- Adding Cursor advances the account registry to version 3 and upgrades the previous-good
  backup version before the primary. This prevents older builds from silently discarding the
  third provider. Existing profile IDs, labels, order, selection and Codex/Claude caches stay
  intact. Removing Cursor does not downgrade the registry.
  The first version transition keeps the previous-good profile set in the backup, with its
  version raised. If that new primary is damaged before another save, recovery can therefore
  lose the just-added Cursor registry reference; it does not delete that profile's files.

- Codex displays the five-hour (300 minutes) and weekly (10,080 minutes) windows supplied by
  the official App Server, regardless of plan name or primary/secondary position. Account
  cards and details retain all reported windows. The persisted global `AppSettings.UsagePeriod`
  (`Auto` / `FiveHour` / `Weekly`) drives the detail ring, tray and widget through
  `CodexQuotaSnapshot.DisplayWindow` and `UsageAccountOverview.Preference`. Auto prefers a finite
  five-hour percentage (including zero), then weekly; an explicit preference falls back to another
  known window when unavailable. Labels always identify the resolved window, and details explain
  explicit fallbacks. Without a known percentage, a present window remains unknown. The detail
  selector and ring shortcut save settings and rebind all surfaces without querying a provider,
  changing the selected account or renewing receipt metadata. Missing settings default to Auto.
  The popup shows a concise resolved-period label and preserves explicit fallback warnings;
  the full shared-period explanation lives in the collapsed General settings display/tray guide.
  Missing windows are omitted, and unknown percentages are never filled with zero.
  A present malformed window/container is a protocol failure and retains the same account's
  last-good sample and success time. Absent/null optional windows remain valid.
  Reported window durations must be positive whole minutes within the 32-bit integer range;
  fractional or overflowing durations fail parsing. The existing percentage clamp remains.
  Codex snapshots use flushed temporary files, atomic replacement and valid-backup recovery;
  bounded load validation rejects corrupt or unsupported cache shapes before projecting data.
  Account-list projection uses the service's last verified identity in memory. Binding
  revalidation stays in refresh/probe operations; conflict markers are persisted outside the
  shared projection lock so rendering does not wait on disk locks.
- IUsageProvider creates isolated IUsageAccountService instances for the shared account manager. CodexUsageProvider keeps the existing Codex protocol and identity behavior. ClaudeUsageProvider combines the Desktop live quota collector with the official statusLine inbox and the Desktop plan-usage-history fallback.
- Stale and failed-check presentation uses explicit localized warning text and the shared
  theme-aware warning resource. `WidgetStatusPresentation` classifies the actual state for
  all three providers, keeps a prior warning during retry, and distinguishes awaiting data
  and local receipt from a successful server check.
  The account manager projects refresh participation separately from the source snapshot,
  including queued eligible accounts within the existing two-request bound. Widget activity
  ends per account on completion/cancellation/failure; a retry uses a warning-colored arc
  while preserving its prior warning and observation time in tooltips and the button peer.
  Rings and bars retain their usage bands; in the widget and popup a remaining value takes the
  near-limit or used-up color of its own limit, and status never changes it. These surfaces
  retain the original success/receipt date/time. A separate bounded tray formatter places freshness,
  receipt and shared scope ahead of a potentially long nickname; full tooltips also retain
  the Code delivery context. Presentation changes never refresh provider metadata.
- Public `CodexAccount*` / `CodexQuota*` type names remain as shared presentation records for
  caller/cache compatibility; their default provider is Codex. Claude accounts carry
  `Provider = Claude`, an empty shared home path and no Codex authentication/reset-credit capabilities.
  `ClaudeConnectionService` separately owns official Claude CLI login and connection settings.
  The account registry advances to version 2 only when a Claude profile is added, so older
  Codex-only builds fail closed. Existing homes, aliases, order, selection and Codex caches remain.
- `Program.Main` routes `--claude-statusline-bridge <encoded-options>` and the legacy
  `--claude-statusline <profile-id>` before WPF, the desktop mutex,
  settings, tray and account startup. It accepts only an existing Claude profile, reads bounded
  stdin and stores the two projected rate-limit windows with local receipt/status metadata.
  No raw JSON, session/project/transcript metadata, auth/token file or `/usage` parsing is used.
  This headless entry point is part of the published `current\CycleArc.exe`. The stable root
  launcher is reserved for desktop and autorun forwarding; it is not used as a synchronous Claude
  callback target.
- Claude callbacks merge under a bounded exclusive lock and atomically replace a per-profile
  cache with a previous-good backup. Earlier receipt times cannot overwrite newer data.
  Missing/malformed input retains the last good values as stale. Optional absent windows are
  not filled from another sample. Idle samples stay Received with their original receipt;
  elapsed time and passed reset timestamps do not raise attention or invent zero usage.
  Invalid receipt metadata still makes the saved values stale.
  Bound quota/failure commits also hold the connection mutation lease, preventing a generation
  change between binding validation and file replacement. Superseded automatic and manual
  callbacks leave quota receipt metadata untouched while existing statusLine output is preserved.
- A separate two-second passive check reads Claude statusLine inboxes and Desktop history off the UI thread and emits changes only for new data or freshness transitions. It is cache-only and never sends a live request. Manual refresh and the configured account interval perform the active Desktop live check, while the existing Codex interval and bounded batch remain independent. Live failures preserve the last-good projection as stale; local fallbacks are ordered by observation time.
- The connection window offers current-login connection and official browser login. The CLI remains the authority for connection setup and statusLine fallback. The Desktop live reader narrowly reads app-owned config.json and Local State, decrypts the protected OAuth access token in memory with Windows DPAPI/AES-GCM, verifies the profile response, requests usage and discards the token. It never writes or refreshes Desktop credentials, reads cookies or stores secrets.
- `ClaudeStatusLineInstaller` updates statusLine and one owned `hooks.StopFailure` command, with validation, a local backup,
  an exclusive lock and atomic replacement that checks for concurrent changes. The encoded wrapper
  preserves an existing command's stdin/output; reconnect is idempotent and disconnect restores the
  previous entry only while the active command is still owned by this profile. Disconnect saves
  revocation before settings/inbox cleanup; cleanup failure is reported without restoring the binding.
- During installation migration, an existing exact CycleArc-owned statusLine and StopFailure wrapper
  is moved to the supplied existing fully-qualified `current\CycleArc.exe` only after the CLI has
  authenticated the matching saved profile binding. The old executable need not still exist. User
  replacements, unrelated hooks, disconnected profiles and mismatched bindings are left untouched;
  previous statusLine data, account generation and nicknames stay in place.
- StatusLine has no identity fields, and Desktop history carries an organization ID rather than an email. Each live profile response is checked against the bound identity before quota is accepted. A changed or unavailable identity cannot replace the last-good sample; a mismatch hides live quota. The old manual receiver cannot bypass an automatic binding check. Details are in [Claude integration](CLAUDE-INTEGRATION.md).
- Official StopFailure events carry request-error classifications through a separate bounded headless
  receiver in the same executable. Only projected failure kind, binding generation and observation
  time are persisted in `claude-failure.json`; no raw hook metadata is stored. Local signed-in
  metadata does not prove remote authentication validity. A matching authentication failure shows
  Sign-in required, preserving any quota sample as stale with its original receipt. Authentication
  failure persists until explicit sign-in recovery; repeated cached quota is not proof of repair. Existing-profile reauthentication uses the same CLI/configuration,
  preserves identity and quota history, and rotates a generation to reject earlier failure callbacks.
  Connection inspection upgrades exact owned settings only; user replacements remain untouched.
- A new Claude connection uses a draft profile and removes it on modal completion only if no
  connection or usage record exists. Repeated current-login setup resolves the existing profile
  for the same verified identity, configuration path and implicit/explicit directory mode.
- UsageAccountOverview shows verified connected Claude profiles before their first sample with unknown limits and **Awaiting usage**. A successful Desktop live result is **Updated**; statusLine and Desktop history fallback results are **Received**, and failures retain usable values as stale. Account totals, detail selection, tray tooltip and widget share this projection. Web/Desktop activity consumes the same allowance, and no profiles are added together.

- The repository is `frozenvoice/cyclearc`; clone instructions use the folder `cyclearc`.
  Clone instructions, documentation badges/download links and the app's repository link use
  the same repository. The solution is `CycleArc.sln`; source/test projects use CycleArc names.

- Tooltips share theme-owned foreground/background/chrome. Plain-string content wraps at a
  bounded width; oversized content can scroll within a bounded height. Rich UI content remains
  intact, and live placement targets propagate theme changes to open popups.

- Pointing at the tray icon opens `TrayPreview`: a non-activating, click-through card with the
  selected account's limits (`AccountSummary`), the other accounts and, for the usage-number style
  only, what the icon counts. It sits
  clear of the taskbar or hidden-icons panel (`TrayPreviewLayout`) and closes on a press or when the
  pointer leaves; its timer runs only while the pointer is on the icon. The icon keeps its bounded
  native text, empty only for that time, so keyboard and screen-reader users still get it.

- The tray icon, the global shortcut and the selected account in either widget share one toggle
  (`FlyoutWindowState.Toggle`): a popup in view or just in use is hidden, one that another app's
  window covers (`WindowCover`) is raised, and a minimized one is restored. The taskbar and the
  hidden-icons panel never count as covering it. Another account in the full widget is selected and
  uses the explicit open path, as do alerts and the tray's Open; in the mini widget it is only
  selected. The second press of a double-click never undoes what the first one did.

- Settings and account management are not modal, so the widget and popup stay usable. Options the
  widget or the tray menu changes meanwhile are synchronized into the open Settings window
  (`SyncOutsideChanges`), so saving there does not take them back. Account management opened from
  Settings outlives it. The Claude connection step stays modal over account management.

- Every surface counts one way, chosen by `AppSettings.UsageDisplayBasis` (left by default):
  numbers, captions, ring and bar fills, the pace mark, tray icon and tooltips, and usage-alert text.
  `UsageDisplay` in Core is the only place that turns a limit into a number, a caption or a fill, so
  they cannot disagree; the app sets its basis with the language, before anything is presented.
  Details and the ring tooltip name both values, Observed trends plots usage, and money keeps its
  own labels. Bands, exhaustion, comparisons, alert thresholds and marks never depend on the basis
  and are still stored as percentages used. The retired used-number tray style loads as Number.

- A collapsed account in the mini widget is the opened account's ring at 14 instead of 18 px, with
  the same share filled, so nothing seems to change in amount when it opens. While counting what is
  left, a limit near its end tints the empty track, because the arc alone is almost invisible there.

- Product branding is **CycleArc**. The solution, project paths, namespaces, assemblies,
  shipped executable, window titles, menus, startup entry and App Server identity use CycleArc.
  Saved account/cache data and the shared single-instance mutex retain their existing
  identifiers. Startup cleanup recognizes both previous product
  entries only when their command points to this installation; existing opt-in still gates it.
- A shared `UsageProviderBadge` identifies Codex or Claude on account cards, selected quota details and
  the widget. Its explicit text/background/border colors follow Dark, Light and System themes.
  Account usage rows and tray tooltips also identify the selected provider. The widget names
  the provider in plain muted text. Provider selection follows the selected account, never a login switch.

- Account ordering swaps profile references atomically in the existing registry; service/cache
  identity and selected account remain keyed by local ID. Reordering raises a presentation change
  without starting a refresh, and every account list follows the saved profile order.
- Connection settings and account management include contextual Korean/English setup guidance.
  Connection options initially expand for accounts with no successful check; existing users start
  with their list. The complete account body scrolls, including expanded advanced/action guidance.
- The official account projection has no ChatGPT web nickname/avatar. Existing local labels remain
  the nickname source; WPF generates a two-grapheme badge and stable profile-ID color without
  another network request, credential access or new persistence format. These icons are explicitly
  described as local presentation, and label edits do not change the ChatGPT profile.

- Multi-account support uses one `CodexAccountManager` with a registry of local profile IDs,
  labels and absolute Codex homes. `CodexRefreshCoordinator` owns the shared batch; account
  services own independent snapshots and read/redemption gates. At most two reads run at once.
  A single browser login may run alongside other accounts' reads; the logging-in profile is skipped.
- `CODEX_HOME` is set only in the child's `ProcessStartInfo.Environment`. Managed profiles use
  `cli_auth_credentials_store=file` through an invocation override; Codex owns persistence and renewal.
  Linked profiles retain the original credential-store configuration. API-key environment overrides
  are removed from account-scoped children. No authentication file is inspected, copied or migrated.
- Discovery probes only known environment/default homes through `account/read`; custom homes use a
  folder picker. It neither enumerates conversation files nor scans credential files. Removing a profile
  forgets its reference and suppresses automatic rediscovery without deleting or logging out its home.
- Login uses `account/login/start` with `type: chatgpt`, an exact official HTTPS browser origin allowlist,
  matching `account/login/completed` notifications, and a final `account/read`. An early completion
  notification is retained. Cancellation sends `account/login/cancel`, then the existing bounded
  shutdown reaps the process. Login has a five-minute ceiling; browser completion never implies quota
  success. UI progress stays active until cleanup finishes, including when the window closes.
- `codex-accounts.json` is atomic with backup recovery and fails closed on unrecoverable/unknown
  registry shapes. Existing settings remain separate; `default` retains the legacy quota-cache path.
  Each new profile receives its own home and cache. Emails are protocol-projected and memory-only;
  an identity hash binds quota caches and detects reported identity changes before stale fallback.
  Unavailable/signed-out identities never inherit another account's cached percentages.
- Codex profiles keep a separate, atomic, hash-only account binding. Legacy cached email/plan hashes
  must match the first official account read before migration to a normalized email hash; cached quota
  stays hidden until that verification. Plan changes after migration do not change the binding.
  Passive refresh never replaces a bound identity. A changed/missing identity hides quota and credits
  while preserving the binding; only explicit successful login may replace it.
- An imported Codex profile that matches a managed profile is projected as a connection conflict
  without percentages or credits. This also gates credit actions. Matching metadata does not prove
  workspace identity: account/read does not expose a stable workspace identifier.
  A data-free conflict marker keeps recovery required across restarts and removal of the matching
  managed profile; changes to another profile cannot make ambiguous cached quota trustworthy.
- Reconnecting an imported profile signs in to an unregistered, isolated managed home and verifies
  quota before atomically replacing the old reference at its current list position. The replacement
  has a new local ID required by the managed-home path contract; the same logical selection and
  current nickname are preserved, and the old home is ignored by discovery. Cancellation, duplicate
  login, failed quota and registry-write failure preserve the old registered profile and its data.
- Generated protocol 0.154.0 `Account` exposes email/plan, not a stable workspace ID. Matching
  reported identities are indicated without merging profiles or claiming distinct workspaces.
  Reset actions capture the selected local profile before confirmation and re-check reported identity
  inside the consuming App Server process. Credit IDs remain memory-only.
- The flyout's account switcher shows every account as the mini widget's ring, a name and what is
  left; its hover card carries everything else the account reports. The selected account fills the
  detail below and drives tray/widget output. The widget always identifies the selected account,
  including a single profile: its nickname, otherwise email or the existing provider/profile fallback.
  Tray account labels identify the selection when multiple profiles exist.
  `AccountsWindow` shares the existing Korean/English strings and themed controls.
- Official references: [Codex state locations](https://learn.chatgpt.com/docs/config-file/config-advanced#config-and-state-locations),
  [credential ownership](https://learn.chatgpt.com/docs/auth#credential-storage),
  [App Server account/login protocol](https://learn.chatgpt.com/docs/app-server#authentication-endpoints).

- The widget centers its complete status stack within the actual native window height.
  `SizeToContent` does not guarantee that the allocated height equals the requested content
  height; extra native-window space must be shared above and below the text.
- Widget positions persist physical screen pixels alongside legacy DIP coordinates. Initial
  restoration waits for target-monitor DPI/layout to settle before recovery or persistence.
  A fully visible widget keeps its exact position, including within 8 pixels of an edge.
- Each live reset-credit row has an explicit, confirmed Use reset action. The service serializes
  redemption with reads, sends the selected opaque ID and a per-attempt idempotency key through
  the installed App Server, then the app reads fresh limits. Uncertain retries reuse the same
  key in memory; no automatic redemption/retry occurs. Cached/stale rows cannot redeem.
  App exit cancels and waits for the bounded redemption process as well as active refreshes.

`CycleArc.exe` → `CodexAccountManager` / shared `CodexRefreshCoordinator` → per-account `CodexQuotaService` →
installed, signed-in Codex CLI (`app-server --stdio`) → account/rate-limit metadata.

- Tray, flyout, widget and timer all share one bounded refresh. Cancelling a
  waiting caller does not cancel the active owner's work. File/process work runs off the UI thread.
  Successful-check timestamps use completion time, while attempt timestamps retain start time.
  Codex uses the newest attempt or completion with a two-minute minimum after a failure.
  Claude uses its live attempt clock and Cursor its own last attempt. The timer wakes at
  the earliest upcoming account deadline. Eligibility always uses the configured interval.
  A display-only save leaves the schedule alone. A new Codex executable checks only Codex
  unless the interval also changed and another provider is due.
  Locking holds queued automatic checks and prevents recording or sending account alerts.
  After unlock, a delayed check waits for any active batch, evaluates any overdue accounts
  and rechecks notifications against recent readings. Manual refresh remains available.
- All three providers show actual provided periods, used/remaining percentages and reset times. Codex additionally shows reset-credit metadata. Claude labels a successful Desktop live response **Updated** with its fetched time, labels statusLine/history fallback data **Received**, preserves previous values as stale on failure, and hides live quota on identity mismatch. Signed-out or unavailable states remain distinct.
- The desktop never constructs ChatGPT transports, collectors, pairing servers
  or Pro reset services. Retired WPF views, WebView2, taskbar overlays, ChatGPT reconstruction
  code and `src/CycleArc.CompanionHost` have been removed from the active source tree (preserved
  in Git history).
- The development publish check bundles the .NET runtime and produces one self-contained Windows
  x64 `CycleArc.exe`; the stable 0.6.0 release is packaged as `CycleArc-Setup.exe` with Velopack
  helper assets managed by the installer. Codex CLI remains an external installed/sign-in
  prerequisite. No Claude companion callback host is shipped.
- Existing settings/cache paths are retained; history is neither read nor deleted.
  Startup removes only known native-host registrations matching the old owned manifest path.
  The browser extension must be removed via the browser's extension manager.
- The solution is `CycleArc.sln`; all source/test projects and namespaces use CycleArc.
  `src/CycleArc` is the WPF app, `src/CycleArc.Core` holds active provider and shared logic,
  and `tests/CycleArc.Tests` / `tests/CycleArc.UiSmoke` hold regression and UI smoke tests.
- `LegacyInstallation` centralizes persisted data, registry, mutex, pipe and backup identifiers.
  These retain their old values so upgrades continue finding settings/cache and safely removing
  previous registrations. The shared mutex also prevents old and new builds running together.
  The development launcher and installer retain previous executable names only for scoped
  replacement and rollback; their regression fixtures exercise those exact legacy names.
  New diagnostic log files use the `cyclearc-` prefix; previous log files remain in place.
- The retired `extension/` source and its CI validation step have been removed. Extension-only
  file consistency tests were removed; retained .NET transport and manifest fixture tests remain.
  Previous extension sources are available in Git history.
- Windows owns the notification icon's allocated slot through NotifyIcon. The retired taskbar
  overlay and TaskbarWin32 are excluded from the desktop build, with no geometry/fullscreen
  polling. Its old JSON settings remain compatible but startup/save disable the overlay.
- Settings has General, Widget, Alerts and Connection tabs with themed controls.
  Apply, Save and close-with-save validate all financial inputs before changing settings.
  A failed validation selects Alerts, expands the group and focuses the first invalid entry.
  Login recovery opens the matching profile without signing in. Shortcut registration
  warnings focus the shortcut setting. Every tray notification has an explicit click action. Korean/English and dark/light themes use the existing resources.
  Writes flush a same-directory temporary file before atomic replacement, retaining the previous
  valid primary as `.bak`. Missing or corrupt primary files recover from backup; corrupt data never replaces it.
  System theme/display, power-resume and session-unlock/connect events marshal through the
  owning Dispatcher and unsubscribe on exit.
  Fixed themes ignore system theme changes. Widgets recover into connected work areas after
  startup, size/DPI or monitor changes; position reset is applied only on Settings Save.
  `FloatingWidgetController` owns each widget window and its subscriptions. The existing
  two-second passive timer also checks native visibility, minimized state and topmost flags
  independently of quota changes. A closed window is replaced while the widget remains enabled
  with a displayable account. Coalesced resume/unlock/display recovery replaces the transparent
  HWND and restores saved preferences without activation; queued callbacks cannot resurrect a
  disabled widget or run after disposal. Minimized rectangles never overwrite saved positions.
  WPF's DPI resize can request activation even inside a non-activating native move. Widget
  settings/position updates, minimized restores and controller-owned closure use a synchronous
  activation guard on the current UI thread; it is released on success or exception and does
  not change DPI scaling, pointer interaction or other processes.
  Local development installation retries bounded file operations and restores/restarts the old
  executable when filesystem deployment fails. Failed pre-backup moves never restore a stale
  backup; a filesystem rollback does not claim health rollback for a process that already started.
- Reset rows show server reset time plus remaining days/hours. A one-minute UI-only timer
  refreshes countdowns; account refresh uses the saved 1/2/5/10/30/60-minute schedule (default five minutes).
- Last checked combines the local successful-refresh time with elapsed minutes/hours/days.
  The same display timer updates it without a request. Failed attempts do not reset its age;
  missing or future timestamps never produce an invented elapsed value.
- The detail popup supports Ctrl +/- and Ctrl 0, including keypad keys. A persisted
  80–150% scale in 10% steps scales the complete layout so fixed-size text does not overlap.
  Work-area bounds cap effective width, and the body scroll limit accounts for the scale.
  Loading settings and repeated keys at a limit do not trigger redundant saves.
- Root reset-credit metadata takes precedence as one container. Available Codex reset credits
  are deduplicated by ID. IDs for explicit redemption live only in memory; the cache contains nullable expiry timestamps only.
  The additive cache field preserves older snapshots; missing/partial expiries stay explicit.
  The separate reset-credit card shows each credit in a bounded scrolling list, with local expiry date and HH:mm always visible.
- Flyout keeps the large usage ring with its period, reset and pace beside it, then one compact
  line and bar per remaining limit (`FlyoutLimitPresentation`). Links open what is folded by
  default: trends, the usage card, reset credits and the exact used/left and reset rows. A credit
  failure or reconnect requirement shows its card without being opened. Its 440 DIP width and
  scrollable body fit the current work area.
  Fresh/refreshing/stale/identity-failure states stay distinct; credit unknown is never zero.
- The full widget has no header. `WidgetTray` holds its size, refresh, mini, settings and close
  buttons in a popup outside the window, shared with the mini widget: above the full widget, or below
  it at the top of the monitor (`WidgetMiniLayout.FullTraySide`), and left or right of the pill. It
  opens on hover, on keyboard focus and by Tab from the last account, never changes the widget's size
  and never covers an account. Each limit is one row: name, countdown, bare remaining value; a long
  localized reset state takes a second row. Module gaps are 4 DIP, a whole number of pixels at
  100-200% DPI.
- The widget context menu includes Close widget, which saves its disabled preference and hides
  only the widget. Settings can re-enable it; the tray and app remain running.
- Widget drag uses captured screen-coordinate deltas, independent of the moving window.
  Crossing the movement threshold suppresses click-to-open; release or capture loss emits
  one position-save event. Click-through remains an explicit setting and disables input.
- The final supplied sample removes the redundant ring legend and places the credit count in
  a badge beside its title. The badge opens help; the right chevron toggles the expiry list.
  Expansion defaults folded, survives refresh, and keeps a 108 DIP list viewport for 1+ credits.
- Reset-credit help is click-toggled on one reused tooltip instance. Refresh keeps its state;
  hiding the detail window closes it. Automatic hover opening is disabled for this button.
- Flyout refresh uses only the header status and fixed-size spinning button; no sliding progress
  bar or duplicate in-card refreshing message changes the card height.
- The flyout's bottom bar groups status, zoom, refresh/settings and direct pin/close actions; no
  options Popup or duplicate menu Close remains. Zoom appears while the bar is pointed at or holds
  keyboard focus; its shortcuts always work. Pin is a two-state ToggleButton with a real UIA toggle
  pattern, localized action/help and distinct filled/upright versus outlined/angled geometry.
  Checked/unchecked changes update the existing Pinned/Topmost/PinChanged save path once;
  settings restoration assigns Pinned first and emits no redundant save. Tab/Space/Enter
  work without a menu, and Close/Escape hide without changing pin state. The keyboard-accessible account switcher at the top
  raises the existing display-selection event without starting login or quota requests; binding
  suppresses duplicate selection events and credit redemption guards account changes.
  Its segments and hover cards retain attention and connection-recovery states. Settings is owned by the visible
  flyout so it stays above a pinned card. Ring captions omit the product prefix; the old
  accuracy badge is removed. Widget-only options are disabled when the widget is off.
- Cleanup audit: retired WPF views, WebView2, taskbar overlays, ChatGPT/companion source,
  `src/CycleArc.CompanionHost` and retired-only tests have been removed from the active tree
  (preserved in Git history). Active compatibility layers remain: `LegacyInstallation`
  (`%LOCALAPPDATA%\ProMeter`, mutex, registry), `LegacyCompanionCleanup`, `LegacyDesktopMigration`,
  JSON settings compatibility fields and `Microsoft.Data.Sqlite` (used by the Cursor local auth reader).

<a id="observed-quota-history"></a>

### Current quota and retired observation history

The credit/spending monitor adds a separate `CycleArc.Monitoring.UsageHistoryStore` under
`usage-history`; it does not restart the retired observations worker below. A serialized
background task samples immutable account projections at most once per minute. Each measured
value retains its provider source time and an independently typed series; balances/deltas
never become spending. Verified provider/profile/identity hashes isolate files and identity
mismatch hides history. Reads are asynchronous and cached; the popup's collapsed trend expander
does no disk reads. Optional money errors keep independent gap/status observations.

Retention is 31 days with 8,192 points / 256 statuses / 2 MiB primary per account plus backup,
64 saved identities and 16 loaded full states. Evicted dirty states retain only bounded touched
series tails/status additions and their write clock; failed writes preserve those overlays and
show a storage warning. Admission beyond 64 dirty identities reports a capacity warning.
The optional persisted write timestamp keeps the one-minute limit across reloads. Changed values coalesce at one minute; unchanged newly
observed values at 15 minutes. A missing reset timestamp or a shift of at most ten minutes
does not create a new period. The next known reset is compared with the last known one.
Aging thins measured points to 15 minutes after one day and one
hour after seven days, keeping source/period/cap/decrease/gap boundaries until hard limits.
Files use bounded validation and atomic replacement with backup recovery. No credentials,
emails, labels, prompts or project content enter the measurement files. Optional widget summaries
and financial alerts are opt-in settings; existing quota alerts and user caches remain compatible.
The financial evaluator accepts only identity-verified current amounts and dates, retains marks
during failures and rearms after recovery or a reported new period. Spending marks keep the
highest stage reached (0 clear, 1 approaching, 2 reached). Old single-stage marks count as
approaching. If both usage and spending policies report the same Cursor on-demand stage in
one evaluation, only the spending message is shown and both marks advance. Claude's undisclosed billing
boundary remains unknown. Source-gated read-only Claude reset fields add no requests or actions;
see [provider evidence](CREDIT-SOURCES.md).

The earlier product removed **Observed usage / 관측 추이** in work completed on
2026-10-07 Asia/Seoul (started 2026-10-06). The popup and
widget present current quota, remaining allowance, reset times and source/check/receipt state.
The quota card connects directly to the existing selected-account spending, reset-credit and
account sections. The new collapsed monitor above adds a separately bounded trend host;
the retired graph implementations remain removed. Selection alone does
not add height to a widget module; genuine quota rows or warnings may still affect its height.
Rings, provider badges, selection surfaces, fonts and independent zoom retain their contracts.

`ObservedTrendView`, `FlyoutObservedTrend`, `QuotaSparkline` and the dedicated
`QuotaObservationRecorder`, `QuotaObservationStore`, `QuotaObservationHistory` and
`QuotaObservationModels` implementations are removed. The account manager has no recorder,
observation-history point collection, history worker, history `Changed` subscription or
history-specific shutdown/reconnect wait. `CodexAccountView` no longer projects observation
history, loading or storage warnings. Normal provider refresh, cancellation, login, account
removal, cache persistence and shutdown still own their existing work.

The current source does not read, write, create or delete these retired per-profile files:

- `quota-observations.json` and `quota-observations.json.bak`
- `quota-observation-epoch.json` and `quota-observation-epoch.json.bak`

Existing files remain inert for rollback; this change performs no destructive migration or
storage cleanup. Provider identity checks, last-good quota caches, source observation and
app-receipt times, `LastSuccessfulRefresh`, reset times, optional-amount observation times and
stale/failure age remain in the active contracts. Claude still reads bounded local
`plan-usage-history.json` as a fallback source through the two-second passive loop; that
provider-owned source is separate from CycleArc's retired quota-history files. Manual and
scheduled requests, retry/backoff, alert evaluation, tray output and account selection retain
their existing behavior. No forecast, consumption rate, ETA or replacement analytics is added.

Names such as legacy `Models/UsageObservation.cs` belong to retired ChatGPT reconstruction
and are outside this removal. Historical design, screenshots and measurements remain in
[Observed quota history — 2026-10-05](OBSERVED-TRENDS.md); those records describe the earlier
implementation, not supported current behavior. Current removal evidence is in
[validation](VALIDATION.md).

### Selected-account usage credits and additional spending

`CodexQuotaSnapshot.UsageCredits` and `.ExtraUsage` are optional provider data, separate from
quota windows and earned reset credits. Cursor reuses the personal `cursor-on-demand` window's
existing normalized amounts. `UsageCreditPresentation` projects only the selected account's
detail card: **Credit balance**, **Extra usage**, or **On-demand**. The card starts collapsed;
`AppSettings.UsageCardExpandedAccounts` retains expansion by profile ID through account changes,
refresh and window recreation. Account lists, widget summaries and tray output keep their existing
policies. Card binding/expansion does not request data or alter usage-alert state.
Healthy, truly unprovided optional values use a compact folded auxiliary row; expanding restores
the normal card. Missing reset-credit metadata follows the same rule. Zero, unknown, stale/failure
and identity/reconnection states keep their existing meanings and visible warnings.

Optional data has its own observation time and failure classification. A successful quota refresh
does not renew the timestamp of omitted or malformed credit data. Collectors keep prior valid
optional values and their original times through transient failure, local fallback and restart;
identity mismatch/disconnection hides them. The Codex cache adds optional normalized values to
version 1, validates credit flags/decimal/time types, and preserves atomic writes and valid-backup
recovery. Claude's server sample and Cursor's personal amount cache carry the analogous optional
data without persisting authentication material. Provider-specific contracts are documented in
[Claude integration](CLAUDE-INTEGRATION.md) and [Cursor](CURSOR.md).

#### Codex credit contract and evidence (2026-10-01)

| Field/source | Type and meaning | Scope and handling |
| --- | --- | --- |
| `account/rateLimits/read` → `rateLimitsByLimitId.codex` → `credits` | Nullable `CreditsSnapshot`; absent/null means not provided. | Use the same selected metered bucket as quota parsing, falling back to legacy `rateLimits`; never borrow root/another bucket's credits or sum repeated balances. |
| `credits.hasCredits` | Boolean availability flag. | Retain the reported flag; it does not create a numeric zero when balance is unknown. |
| `credits.unlimited` | Boolean; `true` explicitly reports unlimited credits. | Keep unlimited separate from missing data and numeric balance. |
| `credits.balance` | Nullable decimal string; normalize to `decimal`, including fractional, zero and negative balances. | Unit is credits; no USD label or currency conversion. Null/missing balance stays unknown, and malformed optional fields do not invalidate healthy quota windows. |
| Selected bucket `limitId` and verified `account/read` identity | Metered bucket ID plus the existing account binding derived from reported identity. | Cache reuse requires the verified account and same selected bucket. The protocol exposes no stable workspace ID. |
| `UsageCredits.ObservedAt` | Completion time when a valid optional credit snapshot is accepted. | Point-in-time remaining balance, independent of quota success time; no consumption-period/history inference. |

[Official App Server field notes](https://learn.chatgpt.com/docs/app-server#6-rate-limits-chatgpt)
describe credits as remaining workspace credit details. The official
[CreditsSnapshot schema](https://raw.githubusercontent.com/openai/codex/main/codex-rs/app-server-protocol/schema/typescript/v2/CreditsSnapshot.ts)
and [RateLimitSnapshot schema](https://raw.githubusercontent.com/openai/codex/main/codex-rs/app-server-protocol/schema/typescript/v2/RateLimitSnapshot.ts)
match the locally generated Codex CLI 0.154.0 types. `Account` exposes email and plan only:
CycleArc verifies the saved account binding and selected bucket, but cannot independently verify
workspace identity or detect an unreported workspace switch. It does not merge accounts or claim
distinct workspaces from matching account metadata.

`CodexUsageCreditsTests` covers parsing, selected-bucket separation, missing/malformed optional
data, original timestamps, identity mismatch, restart and cache recovery with synthetic fixtures.
The opt-in UiSmoke `--codex-credits-live-read` check reads only existing registry/binding metadata
and the existing App Server query, rechecks the binding, and prints validation/presence/type
summaries without balances, emails or raw responses. Source/protocol confirmation and synthetic
regression coverage do not establish that a live account currently returns a numeric balance;
the live outcome is recorded separately in [Validation](VALIDATION.md).

## Historical ProMeter architecture (retired)

The following describes retained legacy code and prior investigations. It is not the
runtime or setup contract for CycleArc.
# ProMeter architecture

ProMeter reconstructs ChatGPT Pro usage from **account conversation history**, not from local request interception. History is the reconstruction input. Only a matching server quota counter is authoritative. That is what allows company PC, home PC, and mobile usage to share one meter.

```text
Browser companion (recommended)
  Chrome/Edge tab
    → MV3 extension (operation allowlist, page-local auth, endpoint projection)
    → Native Messaging full-duplex (stdin↔pipe and pipe↔stdout pumps)
    → prometer-companion-host.exe
    → named pipe ProMeterCompanion (CurrentUserOnly, serialized writer)
    → CompanionRequestHub (timeout, generation, FailAllPending)
    → BrowserCompanionTransport (logical operations only)

WebView2 fallback (only when that sign-in works)
  WebView2 session → SessionAuthCoordinator → WebViewTransport

Data Export (non-real-time)
  conversations.json  →  ConversationExportImporter

All three keep the same ChatGptProvider → SyncEngine → SQLite → QuotaEngine path.
Transports are never swapped silently.
```

## Layers

- `ProMeter.Core` — models, ChatGPT provider abstraction, parsers, SQLite, quota, import/export
- `ProMeter` — WPF tray app, WebView2 fallback login, companion pipe server, notifications, startup
- `ProMeter.CompanionHost` — Chrome/Edge native messaging host (`prometer-companion-host.exe`)
- Former `extension/` (Git history only) — Manifest V3 companion. `https://chatgpt.com/*` only. No `cookies` permission.

## Provider abstraction

`IChatGptProvider` is the only business-facing ChatGPT API. Endpoint strings live in `ChatGptEndpoints`. If ChatGPT changes paths, only the provider/endpoints change.

Observed 2026 web paths (same-origin from chatgpt.com):

- `GET /api/auth/session`
- `GET /backend-api/me`
- `GET /backend-api/accounts/check/v4-2023-04-27`
- `GET /backend-api/models`
- `GET /backend-api/conversations`
- `GET /backend-api/conversation/{id}`
- `POST /backend-api/conversation/init` (quota metadata, if present)
- `GET /backend-api/gizmos/snorlax/sidebar`
- `GET /backend-api/gizmos/{id}/conversations`

These are unofficial internal endpoints the ChatGPT website itself uses. They can change without notice. Programmatic history access is unsupported and may carry account or terms risk. Official ChatGPT Data Export remains the lower-risk, non-real-time fallback.

## Authentication

Social login must use a normal Chrome or Edge session plus the browser companion. Embedded WebView OAuth for Google, Microsoft, and Apple is unsupported. ProMeter does not spoof a user agent.

The companion security model:

- Native Messaging is initiated by the unpacked extension (`com.prometer.bridge`).
- The host binds only to the current-user named pipe `ProMeterCompanion` on loopback.
- A local pairing token authenticates host messages. It is not a ChatGPT secret.
- Native Messaging is two concurrent pumps. Application-initiated invoke messages do not wait for another extension message.
- The extension constructs method/path from a closed operation enum. Arbitrary `/backend-api` fetch is forbidden.
- Responses are projected through endpoint-specific metadata allowlists before leaving the browser. Access tokens stay in authenticated chatgpt.com page-local memory only.
- Cookie databases are never read. Cookies and access tokens are never sent to the Windows app.

WebView2 remains an optional fallback for authentication methods that actually work there. Its profile lives under `%LOCALAPPDATA%\ProMeter\webview`. Access tokens stay in process memory only.

Backend fetches validate both the current HTTPS ChatGPT origin and the requested relative target before credentials or JavaScript are attached.

## Deduping

One `request_id` is one usage event, even when hidden reasoning, tool calls, and the final assistant message share that id. If `request_id` is missing, ProMeter falls back to conversation + message id.

All mapping nodes are scanned, so regenerate branches are counted when the server returns them.

## Privacy

Usage events store model, timestamps, request/message ids, and source metadata only. Prompt and response text are discarded.


## Browser page request deadlines

- The page bridge runs immediately rather than waiting for `document_idle`; its modules do not
  depend on DOM readiness. Exact HTTPS origin and operation allowlists still apply.
- Runnable ChatGPT tabs take priority over frozen/discarded tabs. A suspended tab, or a tab
  whose bridge probe times out, is activated once in its own window before retrying preparation.
  This can select the ChatGPT tab but does not focus the browser window, explicitly reload/navigate
  a conversation, change VPN settings, switch accounts/tabs on fetch failure, or change transports.
- Tab query, bridge probe, and injection have bounded setup waits. The extension invocation has
  a 55-second ceiling, below the native hub's existing 60-second deadline.
- Page fetches and response-body reads share a 40-second operation deadline and AbortSignal.
  A stalled session probe releases single-flight waiters so retry can authenticate again;
  late responses from timed-out probes cannot overwrite recovered page-local authentication.
- PAGE_BRIDGE_VERSION 5 replaces the prior unbounded page executor after extension reload.
  Conversation endpoint/whole-conversation budgets are unchanged.

## Unknown Pro reset

When neither an applicable server/retained anchor nor a user-configured anchor exists, Pro
reconstruction and history scanning use the rolling interval (now - 7 days, now]. It is labelled
"Last 7 days reconstructed" and has no next-reset timestamp. It must never be described as an
actual quota cycle, exact remaining amount, or lower bound. Confirmed quota periods and Sol
local-calendar day/week analytics retain their existing rules.

- When init has no usable Pro metadata, quota lookup also checks models metadata. The models projection preserves only the existing scalar quota allowlist. Confirmed-reset cache is local to each PC; conversation sync does not transfer it.
