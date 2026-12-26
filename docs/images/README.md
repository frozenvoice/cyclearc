# Documentation previews

On **2026-12-26**, the **0.17.0** source build refreshed the four English and Korean
General and Alerts settings previews with the new version label. They were generated
with `--settings-window` on a 96 DPI host and rendered at 192 DPI (2×).

On **2026-12-26**, the development build based on **0.16.0** refreshed `settings.png`,
`settings-ko-dark.png`, `accounts-overview-*` and `claude-live-*`. New
`settings-alerts-{en,ko}-dark.png` and `claude-auth-required-{en-light,ko-dark}.png`
show the Alerts tab and the profile recovery action. These are production WPF views
with synthetic accounts on a 96 DPI host, rendered at 192 DPI (2×).

On **2026-12-24** for **0.15.0**, `settings.png`, `settings-ko-dark.png`, `tray-preview-*`,
`overview-*`, `accounts-overview-*`, `claude-{live,waiting,overview}-*` and the new
`mini-widget-preview-ko-light.png` were generated from the 0.15.0 release source at 125% host DPI.
`TrayPreviewChecks` now renders at 192 DPI (2x) so `tray-preview-*` fills its full 612×415 frame
without empty margins. Earlier that day `tray-preview-*`, `ring-bands-tray.png`, `cursor-tray-icons.png`,
`settings.png`, `settings-ko-dark.png`, `mini-widget-*` and `ring-bands-comparison.png` were generated
from development source, where the tray counts what is left, collapsed mini-widget accounts are small
rings, and Settings has **Show usage as** (all showing the default, what is left).

On **2026-12-23** every current preview was generated again from the 0.14.3 release's app source.
The 29 that show a version or a date changed; the other 60 came out identical. The
`tray-preview-{en,ko}-{dark,light}.png` show the card for the pointed-at tray icon. They replace the
set of 2026-12-22, made when the popup, widget, Settings and account window took the mini widget's
look and the dark theme became neutral: `overview-*`, `accounts-*`, `claude-live-*`, `claude-waiting-*`, `claude-overview-*`,
`claude-connection-*`, `claude-reset-*`, `cursor-{popup,widget,accounts}-{en,ko}-{dark,light}`,
`cursor-tray-icons`, `monitoring-*`, `ring-bands-*`, `compact-widget-*`, `mini-widget-*`, `settings*`,
`tray-menu-*`, `tray-widget-menu-*`, `updates-*` and `widget.png`. All accounts are synthetic and
no real account was read. The host ran at 125%.

Reproduce after a Release build, into a scratch folder, with these options (each takes a directory
except `--updates`, which writes `artifacts/update-ui`):

| Option | Files |
| --- | --- |
| `--usage-period-screenshots` | `overview-*`, `accounts-overview-*`, `claude-{live,waiting,overview}-*` |
| `--screenshots` | `accounts-manage-*`, `claude-connection-*`, `claude-auth-required-*`, `widget.png` |
| `--settings-window` | `settings-en-dark.png` (kept as `settings.png`), `settings-ko-dark.png`, `settings-alerts-{en,ko}-dark.png` |
| `--cursor-ui`, `--tray-icons` | `cursor-{popup,widget,accounts}-*`; `cursor-tray-icons.png` |
| `--monitoring`, `--claude-reset`, `--ring-bands`, `--account-features` | the files of the same name; `compact-widget-*` |
| `--tray-widget` | `tray-menu-*`; `tray-widget-menu-{English,Korean}.png` (kept as `-en`, `-ko`) |
| `--widget-mini` | `mini-widget-normal-{en-dark,ko-light}-150`, `mini-preview-placed-{en-dark,ko-light}`, `mini-preview-placed-open-{en-dark,ko-light}` (kept as `mini-widget-*`, `mini-widget-preview-*`) |
| `--tray-preview` | `tray-preview-claude-*` (kept as `tray-preview-*`) |
| `--updates` | `updates-*` |

Every other image here (`zoom-percent-*`, `flyout-*`, `widget-buttons-*`, `widget-status-*`,
`cursor-widget-{summary,compact}-*`, `edge-snap-*`, `usage-*`, `observed-trends-*`) is dated evidence
of an earlier look and was left as it was. The notes below describe the previews as they were on
their own dates; where they differ from the list above, the list applies.

On **2026-10-22** the `monitoring-*`, `overview-*`, `accounts-*`, `claude-live-*`,
`claude-overview-*`, `claude-waiting-*`, `settings.png`, `settings-ko-dark.png`, `widget.png` and
`tray-widget-menu-{en,ko}.png` previews were refreshed from the development source with synthetic
accounts. They show the trends chart's fixed 0–100% usage scale, aligned time axis, gridlines and
**Export CSV…**, the Claude reset card without a duplicate usage-page button, the account window's
close button, the tray's **Accounts** and **Widget** submenus, the optional global shortcut and the
accessible light-theme accent. New `compact-widget-{en,ko}-{dark,light}.png` show
**Settings → Widget → Compact accounts**, and `tray-menu-{en,ko}-{dark,light}.png` show the tray
menu following the app theme. Reproduce after a Release build with `--screenshots`,
`--monitoring`, `--settings-window`, `--tray-widget` and `--account-features`, each followed by
`artifacts/previews`. Host DPI was 144 (150%). No real account was accessed.

The `cursor-widget-{en,ko}-{dark,light}.png` previews were refreshed from production WPF
views on **2026-10-14** with synthetic accounts. Monthly / Weekly heading rows show the
same reset countdown format as Codex and Claude, once per matching reported deadline;
exact dates remain in tooltips and details. Missing dates show **Reset not provided**,
elapsed dates show **Awaiting refresh**, and differing or partly unknown monthly
deadlines use separate headings. The module width remains fixed and normal countdowns
keep the existing single heading row. Exceptionally long localized missing, elapsed
or imminent-reset states use a second line without shrinking or clipping text.
These captures do not verify a real account's dates or entitlements.
After a Release build, reproduce the synthetic layouts and previews with:

```powershell
dotnet run --project tests/CycleArc.UiSmoke/CycleArc.UiSmoke.csproj -c Release --no-build -- --cursor-widget-summary-previews artifacts/previews
```

`claude-reset-{en,ko}-{dark,light}-{detail,widget}.png` (2026-10-13) are production WPF
views with synthetic data. They show latest Desktop percentages with a separately
preserved server reset, an independent weekly reset, Extra usage and read-only reset
inventory. Reproduce with `--claude-reset artifacts/previews`; 60 state/locale/theme/zoom
cases also check original source/time and text clipping. No real account was accessed.

The `monitoring-{en,ko}-{dark,light}-{detail,widget}.png` previews render the new credit/spending
monitor in the 0.10.1 development source on 2026-10-13. Their three accounts, money, reset
inventory and observed points are explicitly synthetic. They show separate actual spending
and caps, a read-only Claude reset inventory and an optional one-line widget summary. The
new summary switches default off; the detail trend panel defaults collapsed. Reproduce with
`--monitoring artifacts/previews` after a Release build. The focused suite covers EN/KO,
Dark/Light and 80/100/150% at host 96 DPI. These captures do not demonstrate real account
entitlements or a public release. Older removed-history evidence below is historical;
the new `usage-history` monitor does not revive those retired components or files.

These PNGs render the actual production WPF views and native tray icons with synthetic profiles and quota metadata.
They show the CycleArc product name, Codex/Claude/Cursor provider labels and current connection controls.
They are not captures of a user's account or fabricated UI mockups. The sample percentages,
reset times and credits illustrate the layout; they do not promise specific plan entitlements.

Except for the newer refreshed previews documented above, current overview,
account/Claude detail, Cursor popup, ring-band detail/widget,
and the two guide settings previews are generated from the **0.10.0
development source**. The published stable release checked on **2026-10-05** is **0.9.1**;
these previews do not describe a newly published release. Current popup and widget captures
show the visible zoom percentages described below. The window headers use
magnifying-glass −/+ zoom buttons. Their tooltips, accessibility names, shortcuts and
independently saved 80–150% zoom remain unchanged. Missing/unknown/zero/failure credit
states remain visible according to the existing presentation rules.

The `zoom-percent-{widget,detail}-{en,ko}-{dark,light}.png` previews show the 0.10-era
production headers at 100% with synthetic accounts. A muted, fixed-width percentage
between −/+ shows each window's saved size relative to the original 100%; buttons,
shortcuts and reset update it immediately. The localized tooltip explains the ratio.
Reproduce the full 80/100/150% and DPI evidence after a Release build:

```powershell
dotnet run --project tests/CycleArc.UiSmoke/CycleArc.UiSmoke.csproj -c Release --no-build -- --widget-zoom artifacts/zoom-percent
```

![Zoom percentage in the Korean dark widget](zoom-percent-widget-ko-dark.png)
![Zoom percentage in the Korean dark detail popup](zoom-percent-detail-ko-dark.png)

The detail header now uses a compact status icon with its full explanation in the tooltip
and accessible name/help. Confirmed current usage has a green dot, known warnings keep a
warning shape during checks, and pending/unknown/local receipts remain neutral. The existing
refresh button owns the single spinner. A permanent rightmost × hides only the popup,
including when pinned; zoom percentage stays directly accessible. The pin button beside ×
now replaces Window options: upright/filled with selected chrome is pinned, angled/outlined
is unpinned. Spacing groups zoom, refresh/settings and pin/close without changing popup width.
The `flyout-pin-{pinned,unpinned}-ko-dark.png` captures show both current states.
The earlier `flyout-header-{healthy,refreshing,warning}-ko-dark.png` captures use the same fixed
synthetic accounts as `flyout-header-before-ko-dark.png`; the widget and quota body are
compared separately. Reproduce the production header state and injected DPI checks:

```powershell
dotnet run --project tests/CycleArc.UiSmoke/CycleArc.UiSmoke.csproj -c Release --no-build -- --flyout-header artifacts/previews
```

The opt-in `--flyout-header-baseline <directory>` collector must be run against the
original production header before editing; it is evidence collection, not a check of the
current contract. `--flyout-header-native artifacts/previews` is separate from the default
suite and sends native input only to guarded synthetic HWNDs. Current direct-pin state,
keyboard/automation, isolated persistence and normal/HC fixture checks use:

```powershell
dotnet run --project tests/CycleArc.UiSmoke/CycleArc.UiSmoke.csproj -c Release --no-build -- --flyout-pin artifacts/previews
```

The 2026-10-07 source removed the earlier usage-history graph, selected-widget sparkline, actual-value
expander, metric selector and storage warning. The detail header keeps zoom, refresh and
settings beside direct pin and Close; multi-account details have a display-account dropdown.
Healthy missing credits remain folded auxiliary rows. The removal refresh, completed
2026-10-07 Asia/Seoul, replaced 36 current popup/widget guide images plus eight zoom-percentage
previews after EN/KO Dark/Light visual inspection, including individual mixed, wrapped and
expanded examples. The two settings images and historical dated evidence below are unchanged.
The exact 44 source paths/hashes remain in `artifacts/observed-removal/preview-manifest.csv`.
[Validation](../VALIDATION.md) records the checks and the unresolved optional native-input failure.

Reproduce current production removal/layout checks after a Release build:

```powershell
dotnet run --project tests/CycleArc.UiSmoke/CycleArc.UiSmoke.csproj -c Release --no-build -- --observation-removal artifacts/observed-removal/after/layout
```

This runs 60 fixtures with 228 selection states in EN/KO, Dark/Light, 80/100/150%,
one/three/five accounts, wrapped widgets and mixed provider states, collecting native HWND
sizes and requiring no graph or selection-induced module/outer-height change. Legitimate
quota content can still change module height. The 1,020 matched module rows in
[the paired layout CSV](../measurements/observed-removal-2026-10-06-layout.csv) were captured
on 2026-10-06 around 23:55 Asia/Seoul with the same synthetic source for both products.
Ring dimensions, fonts, quota text and surfaces match; selected natural height is
143→109 DIP at 100%. The one-account native widget is 254×199→254×165 pixels, and
its popup is 440×589→440×539 in the 96-DPI context.

The optional before comparison requires an **archived pre-removal binary** built with
this same collector. Run that archived UiSmoke executable with
`--observation-removal-baseline <output-directory>`; never use the current product as
the before artifact. Baseline mode collects the old empty-history section without
invented points. It is evidence collection, while the normal current check requires
complete removal. These HWND/layout checks do not establish native gesture delivery:
the separate optional flyout native zoom-click check failed at the same stage before
and after removal, and its cause remains unknown.

| Historical observed-history evidence (2026-10-05; feature removed) | Meaning |
| --- | --- |
| `observed-trends-{before,after}-{en-light,ko-dark}.png` | Same production two-account documentation fixture at baseline `684f20e` and after the update: header/account controls, concise period state, compact missing credits and the initial empty history. Percentages/accounts are unchanged; fixture-relative timestamps reflect each capture time. |
| `observed-trends-populated-ko-dark.png` | Production detail with four actual synthetic used-percent observations and an explicit gap; the ring still shows remaining percentage. |
| `observed-trends-values-en-light.png` | Expanded actual-value list with original observation and first app-receipt times, plus a labeled metric selector. |
| `observed-trends-remaining-ko-dark.png` | Separate USD remaining-amount series: normal decreases connect inside their segment, and the unknown interval stays open. |
| `observed-trends-widget-ko-dark.png` | Five-account production widget with a graph on the selected account only. |

The populated fixture uses a fixed synthetic clock starting at **2026-10-05 05:00 UTC**,
four source observations over eight minutes and first app receipts seven seconds later.
It contains no real account data. The following exporter belonged to that earlier source
revision and was removed with the feature. Reproduce historical captures only from the
recorded earlier source after a Release build:

```powershell
dotnet run --project tests/CycleArc.UiSmoke/CycleArc.UiSmoke.csproj -c Release --no-build -- --observed-trends artifacts/observed-trends/after/trends
```

See [historical observed-history verification](../OBSERVED-TRENDS.md) for its original local
checks, persistence limits and separate same-fixture CPU/memory comparison. These graphs
and before/after images are preserved as evidence and are not current-product previews.

The earlier 2026-10-01 common-status and monetary-card evidence uses the fixed synthetic time
2035-06-07 and account names prefixed **Synthetic**. Only selected details gain monetary
cards; the account list, widget and tray retain their existing content policy.

| Earlier feature evidence (2026-10-01) | Meaning |
| --- | --- |
| `widget-common-warning-synthetic-3-{en,ko}-{dark,light}-100.png` | Same stale header warning icon on Codex, Claude and Cursor; tooltips retain Last received for local Claude receipts and Last checked for the others; ring colors still follow usage |
| `usage-card-codex-ko-dark-expanded.png` | Decimal credit balance and original check time, separate from reset credits |
| `usage-card-claude-en-light-expanded.png` | Synthetic monthly spend/cap and calculated remainder |
| `usage-card-cursor-ko-light-collapsed.png` | One-line personal on-demand summary |
| `usage-card-claude-ko-dark-off.png` | Explicitly disabled extra usage |
| `usage-card-cursor-en-dark-missing.png` | Optional information not provided |
| `usage-card-codex-en-light-failed.png` | Last valid balance/time with separate status warning; amount retains normal text color |

After a Release build, reproduce with UiSmoke `--usage-credits artifacts/usage-credits` and
`--widget-status artifacts/widget-common-status`. The first checks 180 production WPF state
cases in EN/KO, Dark/Light, 80/100/150%, 1/3/5 accounts, long names/large amounts, per-account
expansion through refresh/recreation, accessibility, small work area and native 2-DIP snap
retention. The second includes first receipt, retries, recovery and identity protection.
That export refreshed the overview, account overview, Claude detail/waiting, Cursor popup, widget and
ring-band widget/detail images; historical before/after images and unrelated settings/management/update
previews were preserved. Those overview/header previews have since been refreshed for 0.10.0.
Full local captures remain
in the ignored artifact directories; no real-account pixels or amounts are included.

Historical export record for 0.6.7: the same layout set was re-exported after the version bump.
It introduced the selected account's lifted surface and short accent marker in place of the
full-height left line, and settings previews showed the **Apply** button between Cancel and Save.
The current guide previews now show the development assembly version instead of 0.6.7.
Historical before/after comparisons were not regenerated.

| Files | Contents |
| --- | --- |
| `updates-{en,ko}-{dark,light}.png` | Production update window showing a sample 0.6.0 → 0.6.1 upgrade with the release's widget and installer highlights; download and restart require separate approval |
| `overview-dark.png`, `overview-light.png`, `settings.png`, `widget.png` | English single-account popup, settings, and the multi-account widget (three synthetic accounts in one row) |
| `settings-ko-dark.png` | Korean settings with the three tabs at the top, one row per setting, expandable help and the running version; the English counterpart remains `settings.png` |
| `edge-snap-{widget,flyout}-{100,150}.png` | Historical native placement captures, retaining the header/version at that test: synthetic widget/detail windows at 100% and 150% app zoom, attached right/bottom at the 2-DIP inset on the 150%-DPI primary monitor; measured work-area surround is neutral and excludes other apps |
| `edge-snap-margin-before-{widget,flyout}-100.png` | Historical 8-DIP baseline from `c08558d`, with the same fixed synthetic data and 100% app zoom as the corresponding 2-DIP captures |
| `accounts-overview-{en,ko}-{dark,light}.png` | Two ready Codex accounts in the switcher, with Work / 업무용 selected; the unconnected Claude profile is absent |
| `accounts-manage-{en,ko}-{dark,light}.png` | All three registered profiles, one row each; unconnected Research / 실험용 Claude is unfolded with its nickname, order, connection and remove controls |
| `claude-waiting-{en,ko}-{dark,light}.png` | Connected Research before its first sample, with unknown shared subscription limits, Awaiting usage and Open usage page |
| `claude-live-{en,ko}-{dark,light}.png` | Research selected with a synthetic server response: 46% five-hour / 11% weekly, known resets, Updated and Last checked |
| `claude-overview-{en,ko}-{dark,light}.png` | Research selected with a Desktop history fallback: 91% five-hour / 47% weekly, unknown resets, Received and original observation time |
| `claude-connection-{en,ko}-{dark,light}.png` | Official CLI connection choices, existing Desktop login for server checks and manual usage-page access; advanced settings collapsed |
| `cursor-popup-{en,ko}-{dark,light}.png` | Cursor Models and Other Models monthly allowances, Grok Bot weekly allowance, named usage ring, each reset named and counted down under its value, disabled on-demand and the shared Last checked row |
| `cursor-widget-{en,ko}-{dark,light}.png` | Cursor Models / Other Models monthly and Grok Bot weekly summary with integer used/remaining percentages and a named ring; healthy server status hides its header icon, with exact values/times and omitted budgets in tooltips/detail |
| `widget-status-{before,after}-{en,ko}-{dark,light}.png` | Actual WPF Codex / Claude / Cursor accounts before and after collapsing healthy server status rows, at unchanged 100% width and typography |
| `cursor-widget-summary-{before,after}-{en,ko}-{dark,light}.png` | Fixed synthetic Codex / Cursor / Claude accounts in the actual WPF widget, before and after the Cursor summary change at 100% zoom |
| `cursor-widget-compact-{before,after}-{en,ko}-{dark,light}.png` | The follow-up comparison from `f0a9964`: the same synthetic mixed accounts, with the repeated ring target moved inside the ring at unchanged width/font sizes |
| `cursor-accounts-{en,ko}-{dark,light}.png` | Current Windows Cursor connection, reconnect/disconnect, nickname and saved-order controls |
| `ring-bands-{widget,detail}-{en,ko}-{dark,light}.png`, `ring-bands-tray.png`, `ring-bands-comparison.png` | Production widget, detail popup and tray renderer with synthetic accounts. The widget and popup compare a rounded Codex reading (≈0% left) with a server-confirmed single-period limit (0%, Limit reached). Other examples cover the blue, amber, orange and red bands, a fractional Claude remainder, stale data and unknown usage. |
| `cursor-tray-icons.png` | Cursor fractional inputs shown as whole tray digits in number/ring styles at 16/24/32 pixels on dark/light taskbars; zero, full usage and unknown included |

The 2026-10-05 zoom refresh replaced 38 current guide previews after visual inspection:
overview (2), account/Claude detail (16), Cursor popup/widget (8), ring-band detail/widget
and comparison (9), base widget (1), and EN/KO settings (2). It left the dated evidence
and unrelated management, connection, update and tray-only images intact. To reproduce
that selection after a Release build, export production views into a scratch folder:

```powershell
dotnet build CycleArc.sln -c Release
$ui = 'tests/CycleArc.UiSmoke/CycleArc.UiSmoke.csproj'
$out = 'artifacts/doc-previews'
dotnet run --project $ui -c Release --no-build -- --usage-period-screenshots $out
dotnet run --project $ui -c Release --no-build -- --screenshots "$out/base"
dotnet run --project $ui -c Release --no-build -- --settings-window "$out/settings"
dotnet run --project $ui -c Release --no-build -- --cursor-ui $out
dotnet run --project $ui -c Release --no-build -- --ring-bands $out
$names = @('overview-dark.png', 'overview-light.png', 'ring-bands-comparison.png')
foreach ($family in @('accounts-overview', 'claude-live', 'claude-waiting',
    'claude-overview', 'cursor-popup', 'cursor-widget', 'ring-bands-detail', 'ring-bands-widget')) {
    foreach ($language in @('en', 'ko')) {
        foreach ($theme in @('dark', 'light')) { $names += "$family-$language-$theme.png" }
    }
}
# Inspect the exported PNGs before replacing these exact current previews.
foreach ($name in $names) { Copy-Item "$out/$name" "docs/images/$name" -Force }
Copy-Item "$out/base/widget.png" docs/images/widget.png -Force
Copy-Item "$out/settings/settings-en-dark.png" docs/images/settings.png -Force
Copy-Item "$out/settings/settings-ko-dark.png" docs/images/settings-ko-dark.png -Force
```

The multi-account fixtures live in `DocumentationScreenshots.SampleAccounts`. They use the
names Personal / Work / Research (개인용 / 업무용 / 실험용), reserved `example.invalid` email
addresses and display-only paths under `C:\CycleArc-Samples`. Personal and Work have Codex
weekly usage of 18% and 64%; Work is selected in the account overview, so its ring shows 36% left; the switcher above keeps the
saved order. Research is unconnected in the main/manager
comparison: the main popup counts two ready accounts, while management retains all three profiles.
Account-management previews use the window's own width and natural height.

The widget has its own fixture in `DocumentationScreenshots.Export`: Personal (Codex, 28%
weekly), Lab (Codex, 62% five-hour), and selected Work Claude (85% five-hour / 23% weekly).
Period labels share a baseline with the remaining values and a fixed marker gutter;
the two-period block and the rings across accounts share the same vertical alignment.
The settings preview uses the production window's declared size so the General tab, including
**Snap windows to screen edges**, is fully visible. To update only the affected settings previews:

```powershell
dotnet run --project tests/CycleArc.UiSmoke/CycleArc.UiSmoke.csproj -c Release --no-build -- --settings-window artifacts/window-edge-snap/settings
```

The exporter renders all three tabs in EN/KO and Dark/Light, at the declared and minimum
window sizes (24 images). It also checks clipping, expandable help, dependent widget controls,
Save/Cancel and the assembly-derived version. `settings.png` is the English Dark General
render; `settings-ko-dark.png` is its Korean counterpart. Edge placement captures and gesture checks run separately with
`--edge-snap artifacts/window-edge-snap/placement`; these use synthetic accounts in production
WPF windows and report injected coordinates separately from host-monitor checks.

For an interactive local desktop only, `--edge-snap-native artifacts/window-edge-snap/native`
drives actual mouse drags and header clicks on the connected monitors. It restores the pointer,
uses synthetic accounts, and captures only those HWNDs with `PrintWindow`. Each capture is placed
at its measured physical coordinates on a neutral work-area background; other applications are
not captured. This hardware/input check is opt-in and is not part of the unattended gate.

The 2-DIP comparison uses the fixed synthetic timestamp 2035-06-07 in both runs. Reset
countdowns still use the current clock, so their hour digit can differ between captures.
The PNG sidecars record HWND size/position, work area, OS DPI and app zoom. Across the
12 before/after pairs (two windows, two monitors, 80/100/150% zoom), sizes are identical;
positions move 6 physical pixels at 100% OS DPI and 9 pixels at 150%. Only the reset
countdown hour digit differs inside the window. Local paired evidence and geometry are
in `artifacts/snap-margin-2dip/{before,after}` and `comparison.json`; only the affected 2-DIP
placement captures and the two 100% baseline images are checked in.

The Claude previews use those same profiles with Research connected and selected, so all three
accounts appear. The waiting view has no quota yet. The server preview supplies synthetic
46% / 11% usage and reset timestamps to show Updated / Last checked. The separate history
preview supplies 91% / 47% observed 12 minutes ago. Desktop history has no reset timestamps,
so those remain unknown, and the original Last received time stays visible. Exporting through
any supported command uses the same source and reset metadata for each image name.

Auto selects the known five-hour value for the ring; the display-period selector applies to
the ring, tray and widget. Selecting Claude removes the Codex reset-credit card. These previews
illustrate display states, not real-account compatibility. Connection previews drive the
production window through `IClaudeConnectionActions` using `PreviewClaudeConnection`; the adapter
returns fictional login metadata and only changes in-memory state. It never runs a CLI,
starts a browser, creates a home, opens a session or changes settings. These Claude fixture dates
are generated relative to export time; the Cursor summary comparison below uses a fixed time.

Generate on Windows after building the solution. Export to `artifacts/` for visual review
before copying affected images into `docs/images`.

Cursor checks and previews (also exports the current System theme):

```powershell
dotnet run --project tests/CycleArc.UiSmoke/CycleArc.UiSmoke.csproj -c Release --no-build -- --cursor-ui artifacts/cursor-ui
```

Cursor summary checks and previews (standalone/mixed accounts, EN/KO, Dark/Light,
80/100/150% zoom, plus unknown/stale/authentication states, long names and a budget-first response):

```powershell
dotnet run --project tests/CycleArc.UiSmoke/CycleArc.UiSmoke.csproj -c Release --no-build -- --cursor-widget-summary-previews artifacts/cursor-widget-summary-after
```

`CursorWidgetSummaryChecks` uses a fixed observation time with Cursor Models 76.9%,
Other Models 41.2%, Grok Bot 12.5%, disabled on-demand and a separate team pool.
The mixed fixture places Cursor between Codex (63%) and Claude (34%) to expose vertical
alignment. The before set was exported from `012d514` with the export harness added before
production edits; the after set uses the same accounts and times. The checked-in comparison
files are those actual renders, not generated mockups. Layout DPI checks separately include
Cursor at 100/125/150/175/200% through `--widget-dpi`.

The compact follow-up uses the same fixed accounts and timestamps. Before images were
exported from `f0a9964` before production edits into `artifacts/cursor-compact-before`;
after images use `artifacts/cursor-compact-after`. The short ring labels Cursor / Other /
Grok Bot sit above the used percentage; complete names and Monthly / Weekly headings
remain in the adjacent list, with the represented row emphasized. Full ring targets remain
in tooltips and accessibility text. At that revision, standard standalone and mixed content was 192 DIP high
instead of 206, with the same 232-DIP modules and original font sizes. Large money amounts
and failure messages can use additional lines to preserve their complete information.
The earlier `cursor-widget-summary-*` comparison remains historical evidence of the first
summary change. All comparisons are actual WPF renders, with no image generation.

The historical Cursor-only integer-percent follow-up changed the visible widget strings.
At that revision the ring read 77%, with 23% / 59% / 88% remaining, while its source and
tooltips retain 76.9% used and 23.1% / 58.8% / 87.5% remaining. That change kept the 192-DIP layout,
ring geometry and warning colors. The earlier compact comparison remains
historical. `CursorUiChecks` also exports `cursor-rounded-{widget,popup}-*` from the same
76.91% / 2.9% / 12.5% synthetic source: the widget shows 77% used and 23% / 97% / 88%
remaining, while the actual popup retained its decimals. The 88% expectation for 12.5%
used is superseded: the current complementary display is 13% used / 87% remaining.
Outputs for that historical verification are
under `artifacts/cursor-integer-ui` and `artifacts/cursor-integer-summary`.

The current all-provider precision correction uses `UsagePercentUiChecks` to render
the actual widget and detail popup from the same synthetic source side by side.
All providers show 77% used / 23% left in the widget for 76.91% / 23.09%; detail rings,
account summaries and quota rows retain decimals. At 99.6% / 0.4%, the widget uses
">99%" / "<1%"; at 12.5% / 87.5%, it uses 13% / 87%. Tiny detail values use <0.01% / >99.99%.
The existing Cursor widget preview changes Grok Bot remaining from 88% to 87%.
Historical comparison and execution images remain unchanged.

Reproduce the paired precision checks after a Release build:

```powershell
dotnet run --project tests/CycleArc.UiSmoke/CycleArc.UiSmoke.csproj -c Release --no-build -- --usage-percent artifacts/percent-display
```

The 306 rendered cases cover all three providers in EN/KO, Dark/Light/System and
80/100/150% zoom, plus three simultaneously shown native widget/flyout pairs. These
fixtures use the fixed observation time 2035-06-07; reset countdowns in the popup
are relative to export time. No real account is accessed.
Historical percentage-format validation examples (with their original headers/versions): [Codex](usage-percent-codex-en-light.png),
[Claude](usage-percent-claude-ko-dark.png), [Cursor](usage-percent-cursor-en-light.png),
[widget boundary](usage-percent-cursor-ko-light-boundary.png), and
[tiny detail boundary](usage-percent-codex-en-dark-tiny.png).

The earlier 2026-10-03 reserved-footer implementation kept a 30-DIP, two-line status
area plus a 5-DIP top margin. That implementation is superseded by account-header
status icons, which remove all 35 DIP of footer space. Healthy server data hides the
icon; refresh participation, including a queued wait, shows a rotating arc for each
provider. A retry keeps its warning color and explanation on the arc; completed attention
states show a warning triangle. Other states use pending/information icons.
Full status, original checked/received age and details remain in tooltips and accessible
name/help. Provider badges and quota presentation keep their own meaning.

EN/KO, Dark/Light and 80/100/150% transition checks passed with
`--widget-status artifacts/widget-inline-status`; healthy Codex/Claude modules measure
109 DIP and three-allowance Cursor modules measure 137 DIP at 100% zoom. The native
`--widget-layout artifacts/widget-inline-status/native-layout` run passed 151 checks,
including unchanged HWND height while animations run, warnings replace them and the
tooltip displays full status. The final `dev-run.ps1 -NoLaunch -Fast` gate passed in
3m18.7s. That run's exports in `artifacts/widget-inline-status/current-previews` passed
36 `--screenshots` views, EN/KO Dark/Light `--cursor-ui` and 148 `--ring-bands` cases.
Its affected image set was `widget.png`, four `cursor-widget-*` images, four
`ring-bands-widget-*` images and four `widget-common-warning-synthetic-3-*` images.
All 13 images were visually inspected and copied into this directory at that time: provider badges
and quota do not overlap, healthy views have no footer space, and EN/KO Dark/Light
warning icons sit within the account headers. Historical before/after evidence stays intact.

The historical healthy-status follow-up uses `WidgetStatusRowChecks` and a fixed 2035-06-07 timestamp.
The before images render the production model/view from `5875b52`; after images use the
same accounts, values and times with only healthy server footers collapsed. All 36
standalone/mixed image pairs retain their widths and reduce their heights across EN/KO,
Dark/Light and 80/100/150% zoom. At 100%, mixed PNGs are 720 × 192 → 720 × 174 pixels,
Cursor is 254 × 192 → 254 × 174, and Claude is 254 × 176 → 254 × 158. Font sizes and ring
positions are unchanged; collapsing the status also removes its 5-DIP top margin.
The four-language/theme mixed comparisons above are checked in. Other captures and
the generated dimension report are in `artifacts/widget-status-{before,after}` and
`artifacts/widget-status-image-metrics.json`.

The after check also exercises healthy → stale/request/auth/identity failure → healthy
on the same WPF widget, preserves Claude Desktop/Code receipt rows and initial waiting,
and checks exact timestamps/source details in tooltips and the detail popup. Regenerate
with `--widget-status <directory>` after a Release build; `--widget-status-before <directory>`
is the baseline-only export path, intended to run with the original production model/view.

Native tray pixel checks and contact sheets (including `cursor-tray-icons.png`):

```powershell
dotnet run --project tests/CycleArc.UiSmoke/CycleArc.UiSmoke.csproj -c Release --no-build -- --tray-icons artifacts/tray-icons
```

`CursorUiChecks` uses reserved `example.invalid` identity and synthetic Cursor Models 76.9%,
Other Models 0%, Grok Bot 12.5% used values. Separate assertions cover unknown and monetary
allowances. The explicit `--cursor-live-read` command is a separate, opt-in real
Windows account check; it emits only redacted result counts and never exports images.

Update approval and layout checks (exports four screenshots to `artifacts/update-ui`):

```powershell
dotnet run --project tests/CycleArc.UiSmoke/CycleArc.UiSmoke.csproj -c Release --no-build -- --updates
```

Full export (36 PNGs, including additional authentication-failure previews):

```powershell
dotnet run --project tests/CycleArc.UiSmoke/CycleArc.UiSmoke.csproj -c Release --no-build -- --screenshots artifacts/docs-previews
```

Only the four server quota previews:

```powershell
dotnet run --project tests/CycleArc.UiSmoke/CycleArc.UiSmoke.csproj -c Release --no-build -- --claude-live-screenshots artifacts/claude-live-docs
```

Only the four Desktop history fallback previews:

```powershell
dotnet run --project tests/CycleArc.UiSmoke/CycleArc.UiSmoke.csproj -c Release --no-build -- --claude-usage-screenshots artifacts/claude-history-docs
```

All 16 Claude server, history, waiting and connection previews:

```powershell
dotnet run --project tests/CycleArc.UiSmoke/CycleArc.UiSmoke.csproj -c Release --no-build -- --claude-desktop-screenshots artifacts/claude-docs
```

Only the ring color band previews and their widget/detail/tray assertions:

```powershell
dotnet run --project tests/CycleArc.UiSmoke/CycleArc.UiSmoke.csproj -c Release --no-build -- --ring-bands artifacts/ring-bands
```

Only the 18 detail previews affected by the shared display-period selector or the version
shown in the popup header (regenerate these after changing `Directory.Build.props`):

```powershell
dotnet run --project tests/CycleArc.UiSmoke/CycleArc.UiSmoke.csproj -c Release --no-build -- --usage-period-screenshots artifacts/period-docs
```

The exporter never runs production startup, requests account data, or reads/writes user settings.
View previews use WPF `RenderTargetBitmap` at 2x resolution under the smoke harness's
`OfflineApp`; tray contact sheets use the production GDI icon renderer at native sizes.
Neither takes a desktop screenshot. Each image must be visually inspected before
replacing the checked-in file. Keep English and Korean captions consistent with the account counts,
selected profile, data source and separate Claude periods.

## Widget button and keyboard previews

The production native tray menu now offers **Show widget / 위젯 표시** after Open
CycleArc. `tray-widget-menu-{en,ko}.png` shows the menu from 0.10.1 development source
on 2026-10-12; only that menu was rendered, without desktop or real-account capture.
After a Release build, reproduce with `--tray-widget artifacts/previews`.

![Korean tray menu with Show widget](tray-widget-menu-ko.png)

`widget-buttons-{en,ko}-{dark,light}.png` renders the production widget with synthetic
accounts and the Refresh button focused. These five button/focus previews and
`widget.png` were refreshed from **0.10.1 development source on 2026-10-12**;
the earlier dated widget captures retain their original headers as evidence.
Header hit targets are 26×28 DIP instead of 22×22 DIP, with unchanged icons.
The 36 matching before/after WPF fixtures retain their outer widget and account-module
bounds. Tab follows the header controls and then the account modules; Enter or Space
on a module opens its existing detail popup. The focus preview
`widget-buttons-focus-ko-dark-hc-fixture.png` uses a local high-contrast resource override.

![Keyboard focus on the compact Korean dark widget](widget-buttons-ko-dark.png)

Reproduce the production layout, keyboard/automation and preview checks after a Release build:

```powershell
dotnet run --project tests/CycleArc.UiSmoke/CycleArc.UiSmoke.csproj -c Release --no-build -- --widget-buttons artifacts/previews
```

The host was at 150% Windows DPI. Injected 100/125/150/175/200% layout checks do not
establish physical-monitor behavior at those DPIs.

The separate optional `--widget-buttons-native artifacts/previews` mode guards synthetic
HWNDs before sending native input. The latest attempt failed at `SetForegroundWindow`
before any input was sent, so native mouse/keyboard delivery remains unverified.
Windows high contrast was false and actual OS high-contrast behavior remains untested;
the local resource override does not change or establish that Windows setting.

## Historical opened window-options menu (removed 2026-10-08)

These historical menu-only PNGs render the **opened production ContextMenu Popup**, not the Flyout
body. The before images were captured on `3ef21eb` before the scoped templates were applied;
the after images use native mouse hover on the checked item at Windows DPI 150%, app zoom
100%, with synthetic account data. The keyboard image uses native Up at DPI 100%; the Close
hover image uses DPI 150%, app zoom 150%.

| State | Dark / Korean | Light / Korean |
| --- | --- | --- |
| Before (checked default template) | [Before Dark](flyout-menu-before-ko-dark.png) | [Before Light](flyout-menu-before-ko-light.png) |
| After (checked + mouse hover) | [After Dark](flyout-menu-after-ko-dark.png) | [After Light](flyout-menu-after-ko-light.png) |
| Additional input state | [Keyboard selection](flyout-menu-keyboard-ko-dark.png) | [Close hover](flyout-menu-close-hover-ko-light.png) |

Reproduce the following retired menu checks only from source before the direct-pin change
(for example `fbc8e4c`), after a Release build of that source:

```powershell
dotnet run --project tests/CycleArc.UiSmoke/CycleArc.UiSmoke.csproj -c Release --no-build -- --flyout-menu artifacts/flyout-menu
```

That source's default UiSmoke suite includes these state/layout checks without native input or captures.
`--flyout-menu-baseline artifacts/flyout-menu` captures that checkout's menu without
requiring the new template; use an unmodified checkout to reproduce the original template.
For an explicit interactive desktop check on connected monitors:

```powershell
dotnet run --project tests/CycleArc.UiSmoke/CycleArc.UiSmoke.csproj -c Release --no-build -- --flyout-menu-native artifacts/flyout-menu
```

This opt-in mode moves only synthetic Flyout windows, checks their own HWND before sending
mouse/keyboard input, restores the pointer, and checks the Popup against each monitor's work
area. It does not replace, stop or start the installed application. DPI injection in the
focused mode tests 100/125/150/200% layout; it does not establish physical-monitor behavior
at an unavailable DPI. High-contrast resource simulation does not change the Windows setting.
