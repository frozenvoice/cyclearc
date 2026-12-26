# Cursor usage research and contract

This file records the read-only interface research and contract used by the Windows
Cursor provider. Local implementation checks and remaining gaps are recorded in
[Validation](VALIDATION.md).

## Recent request model from Cursor hooks (2026-10-10)

Source: the official [Cursor hooks reference](https://cursor.com/docs/agent/hooks), checked
2026-10-10. No Cursor API reports the latest model per account; hooks are the only documented
local source. Cursor 3.24.12 on Windows was observed on 2026-10-10 with the user-level
`hooks.json` (only top-level key names, types and the model fields were inspected):
`beforeSubmitPrompt` and `stop` both carried `model`, `model_id`, `model_params`
(context, `effort`, fast), `user_email`, `session_id` and `generation_id`; `stop` added
`status`, token counts and `loop_count`. Stdin begins with a UTF-8 byte order mark, and
Cursor reloads `hooks.json` without a restart.

| Question | Documented evidence | Handling |
| --- | --- | --- |
| Which event | `beforeSubmitPrompt` runs after the user sends and before the backend request. `stop` runs when the agent loop ends, with `status` `completed`, `aborted` or `error` | Submit = **Last request**. Only `stop` + `completed` for the same `generation_id` as the latest request = **Last completed**. Aborted/error stops are ignored. Neither is a billing record |
| Model | Common `model` ("legacy model slug configured for the composer"); optional `model_id` and `model_params` (`[{id, value}]`, e.g. `effort`, `thinking`, context) | Show `model_id`, else `model`, else "Model not provided". Keep only `effort` / `thinking` values. Nothing for a model Auto chose internally is documented, so none is shown |
| Account | Common `user_email` (string or null) | SHA-256 of the normalized email, matched against the server-verified email held in memory. Null, unmatched, protected-identity or duplicate-email accounts get no receipt |
| Time | No timestamp field | Local receipt time, captured before stdin is read; a later receipt replaces an earlier one only if received later |
| Scope | Hooks run in this Cursor installation | Always labelled "this PC" |
| Model → allowance | Documented for legacy plans (checked 2026-10-25); see [Representative ring from the recent request model](#representative-ring-from-the-recent-request-model-2026-10-25) | The ring shows the documented pool of a recent verified request; otherwise it keeps the representative limit |

Contract:

- Opt-in setting `CursorActivityEnabled`. Entries go to `%USERPROFILE%\.cursor\hooks.json` only
  when the `.cursor` folder exists and the file is absent or has a positive integer `version`.
  Entries are `{command, timeout: 5}`; a CycleArc entry is recognised only when its encoded
  command regenerates byte for byte. Other hooks, properties and order are preserved; duplicate
  keys, malformed JSON, concurrent edits and another existing installation's entry abort the
  write. Removal (setting off or Velopack uninstall, the latter limited to executables inside the
  removed installation within 5 seconds) deletes only owned entries and the containers/file
  CycleArc created, while empty. Rewrites keep the file's line endings, final newline and
  unescaped non-ASCII text, so removing from a two-space indented file restores its bytes; the
  previous file is kept beside it as `hooks.json.cyclearc.bak`. A removed or edited entry is
  shown as **Disconnected** and is never re-added automatically; only a change of the option
  edits the file, with one exception below.
- Entries in the earlier command format (which piped PowerShell's decoded `$input`, written by
  unreleased builds before the byte copy) are recognised only when they regenerate byte for byte
  from their own options; an edited one is not CycleArc's. They count as **Disconnected**
  (`Outdated`), are deleted by turning the option off or by uninstall, and connecting replaces
  them in place rather than adding a second entry. When the option is already on, startup
  replaces them once; a failed replacement keeps the option and only logs the failure category.
- The command runs Windows PowerShell with an encoded script that copies stdin bytes to the
  receiver. PowerShell's `$input` would decode them with the console code page (CP949 on a
  Korean system), corrupting the byte order mark and non-ASCII text.
- The receiver `CycleArc.exe --cursor-hook` runs before WPF, the mutex or account startup, reads
  at most 8 MiB of stdin within 3 seconds, parses only top-level fields, never writes the
  prompt, attachments, paths, transcript, conversation/generation IDs or raw email, never
  creates the data folder, makes no network request and always replies `{"continue":true}`
  (`{}` for `stop`). Any failure exits 0 or 1, never Cursor's blocking code 2.
- `cursor-activity.json` keeps at most one request and one completion for each of eight hashed
  accounts. Duplicate generations and late receipts are ignored; concurrent hooks serialise
  through a one-second lock and replace the file atomically.
- The desktop rereads the file only when its stamp changes on the existing two-second local
  loop and only rebinds the popup row, the representative ring (popup, widget, tray) and the
  widget tooltip; the same loop rebinds once when a linked receipt ages past 12 hours. Receipts
  are never part of the quota snapshot, freshness, alerts, account management, selection or
  caches, and never trigger a usage request.
- Changes of the option are applied one at a time and always end on the latest saved value: an
  Off saved while a connection is still being written removes the entries right after it, and
  On saved during a removal adds them again.
- Trade-off: each prompt waits for PowerShell and the receiver to start (bounded by the
  five-second hook timeout, fail-open). Inside Cursor on a development build this took 1.0 to
  1.4 s per prompt (2026-10-10, see [Validation](VALIDATION.md)).

## Representative ring from the recent request model (2026-10-25)

Sources, rechecked 2026-10-25: [Legacy Cursor plans](https://cursor.com/docs/account/pricing/legacy-cursor-plans),
[Models & Pricing](https://cursor.com/docs/models-and-pricing) and the
[hooks reference](https://cursor.com/docs/hooks). The earlier statement that no official
model-to-allowance mapping exists is superseded for legacy plans:

- "Cursor Models. Included usage for Grok 4.7, Grok 4.6, Grok 4.5, and Composer 2.5." "Other
  Models. Included usage for third-party models." "When you select a third-party model, or Auto
  routes to one, the request draws from Other Models." "Named third-party models in subagents
  draw from Other Models too, even when the parent chat is on Auto, Grok, or Composer."
- Models & Pricing lists Grok 4.5–4.7 and Composer 2.5 under Cursor models, and Anthropic
  (Claude), OpenAI (GPT), Google (Gemini), Z.ai (GLM), Moonshot (Kimi) and Meta (Muse) models
  under third-party models.
- Auto's Cost mode draws from Cursor's pool "whatever model serves it", and Router modes bill at
  the routed model; the hook does not report the routed model.
- Grok Bot (`cursor-sand`) is a separate weekly allowance; no editor model is mapped to it.
- The X Subscription has one weekly pool and no included third-party pool; such an account has
  no `cursor-api` value to link.

`CursorModelPools.Classify` uses `model_id` when Cursor supplied it, otherwise `model`, split on
`-`, `_`, `:` and spaces:

| First word | Pool |
| --- | --- |
| `claude`, `gpt`, `gemini`, `glm`, `kimi`, `muse` | Other Models (`cursor-api`) |
| `composer`; `grok` followed by 4.5, 4.6 or 4.7 (optionally after `cursor`) | Cursor Models (`cursor-auto`) |
| `auto`, `default`, `router`, `cursor-auto`, `cursor-router` | Routed: no switch |
| Anything else, including `grok-code-fast-1`, `grok-4` and a missing model | Unknown: no switch |

`CursorRingPolicy.Resolve` is the only rule; the popup, widget and tray all use it. It links the
ring only when the integration is **Connected**, the account is verified (unique server-verified
email matching the hook's hashed `user_email`), the snapshot is not identity-protected or signed
out, the latest receipt (request, or its own completion) is at most 12 hours old and not more
than five minutes in the future, its pool is Cursor Models or Other Models, and that pool's
enabled window carries a finite percentage. The linked window is the snapshot's own instance, so
values, order, bars, resets, alerts and precision are untouched; only `Ring.Window` and the
highlighted summary line move. Every other case keeps the surface's existing choice and says why
(**Auto · ring unchanged**, **Limit link unconfirmed**, **No Other Models value · ring
unchanged**, **Not recent · ring unchanged**). A linked ring is labelled with the pool (**Ring
shows Other Models**, widget tooltip **Ring target: Other Models · from the last request's
model**), never as a model-specific percentage. The tooltip carries the model, the original
receipt time, the linked limit and the caveat that the pool does not confirm billing.

## Selected-account on-demand card (2026-10-01)

| Contract | Evidence and handling |
| --- | --- |
| Source | Existing verified `GET /api/usage-summary`, `individualUsage.onDemand` only; `teamUsage` is never added to it |
| Types and units | `enabled` is optional boolean; `used`, `limit`, `remaining` are optional numeric minor amounts. Existing parser normalizes `/100` once into `UsedAmount`, `LimitAmount`, `RemainingAmount` with USD default; the card never converts them again |
| Scope and period | Personal allowance under the verified Cursor identity, current billing cycle; `billingCycleEnd` is a period end, not a card payment date |
| Missing / zero / unlimited | Null/missing amount is unknown; explicit zero remains zero. Only an explicit allowance `isUnlimited` flag means unlimited. `enabled=false` means Off |
| Remaining | Server `remaining` wins even when it differs from `limit-used`; no inferred fallback or conversion from model percentages |
| Excess / optional failure | Preserve spend above cap and never divide by a zero cap. In a confirmed open cycle, keep previous numeric amounts and their original check time with a warning. Keep any fresh percentage and current enabled/unlimited status. A missing percentage stays unknown |
| Billing boundary | Require at least one matching start or end instant, no conflicting boundaries and an observation within the open cycle. Keep the known boundary with a retained amount through partial responses and restart. Discard the amount on a new, expired or unconfirmed cycle |
| Cache | Optional window metadata reads old caches. Failure/restart retain original observation; identity mismatch, disconnect and superseded binding checks retain their existing protection |

The card replaces the duplicate personal on-demand row only in the selected detail. Other
windows and account-list/widget/tray policies remain intact. It uses the existing requests,
backoff and authentication path, without requests on selection or expansion.

The official [usage guide](https://prod.cursor.com/help/models-and-usage/usage-limits) was
rechecked: on-demand charges are separate from model pools and usage follows the billing
cycle. The observed JSON format is still an app-owned interface, not a public API contract.
The 2026-10-01 read-only production-client probe verified the current identity and found a
valid personal on-demand object with a known enabled flag, a used amount, USD normalization
and a reported period end; limit and remaining were not provided. No amounts, identifiers,
credentials or raw response were recorded. Enabled/disabled transitions, explicit unlimited,
zero-cap, excess and inconsistent server remaining are covered by synthetic fixtures, not
created against the real account.

## Windows verification

On 2026-09-20, with Cursor 3.21.13 signed in on Windows, the local session
database was found at:

`%APPDATA%\Cursor\User\globalStorage\state.vscdb`

The `ItemTable` row named `cursorAuth/accessToken` contained the access JWT.
The database was read only. The access JWT was kept in memory for the check;
no token, refresh token, email, or raw response was recorded here.

On 2026-11-01 that same row was no longer a JWT. Cursor stores it as
`cursor-safe-storage:v1:` plus the base64 of Electron `safeStorage.encryptString`.
On Windows the buffer is Chromium OSCrypt `v10`: a 3-byte prefix, a 12-byte nonce,
AES-256-GCM ciphertext and a 16-byte tag. The key is `os_crypt.encrypted_key` in
`%APPDATA%\Cursor\Local State`, base64 of the ASCII `DPAPI` prefix plus a
`CryptUnprotectData` blob. CycleArc unwraps that in memory. A row without the
prefix is still a plaintext JWT. A sealed row that cannot be unwrapped is an
unreadable account, not a missing login. The refresh-token row is still not read,
neither file is written, and the JWT is not persisted.

The following bounded, read-only requests returned HTTP 200. Response bodies
are intentionally summarized rather than copied.

| Source | Request | Authentication | Result |
| --- | --- | --- | --- |
| Cursor native dashboard RPC | `POST https://api2.cursor.sh/aiserver.v1.DashboardService/GetCurrentPeriodUsage` | `Authorization: Bearer <access JWT>`, `Content-Type: application/json`, `Connect-Protocol-Version: 1`, body `{}` | 200 |
| Cursor native account RPC | `POST https://api2.cursor.sh/aiserver.v1.AuthService/GetUserMeta` | Same Bearer/Connect headers and `{}` body | 200 |
| Cursor web session | `GET https://cursor.com/api/auth/me` | `Cookie: WorkosCursorSessionToken=...` | 200 |
| Cursor web session | `GET https://cursor.com/api/usage-summary` | Same Cookie header | 200 |
| Cursor web session | `POST https://cursor.com/api/dashboard/get-sand-usage-status` | Same Cookie, `Origin: https://cursor.com`, JSON body `{}` | 200 |

The web cookie is derived only in memory from the JWT when the web endpoints
are used. The current upstream construction is
`WorkosCursorSessionToken=<JWT sub user id>%3A%3A<access JWT>`; the final
pipe-delimited component of the JWT `sub` is the user id. The app must not log,
persist, or expose this value. The access JWT is accepted only while its
decoded `exp` is more than 60 seconds away; the upstream Cursor.app reader does
not refresh it.

Between 2026-12-06 and 2026-12-09 the stored access JWT changed from one that
lasted weeks to one that lasts about a day (about 25 hours from Cursor's last
write). Cursor's own session logs on this PC showed no Cursor run from
2026-11-01 to 2026-11-30 while CycleArc checks kept succeeding; from 2026-12-10
each failure came about 25 hours after the previous Cursor launch, and each
recovery at the minute Cursor was opened. Only the running Cursor app renews the
token. Both `GET cursor.com/api/auth/me` (204, no identity) and
`AuthService/GetUserMeta` (401) rejected the expired token, so it is not the local
check that fails. CycleArc still never renews it: an expired token is reported as
`cursor-live-session-expired` ("Cursor session expired · updates when Cursor
opens"), keeps the last values without the warning icon, and sends no request.
While that state lasts, CycleArc compares only the write times of `state.vscdb`
and its `-wal`; when they change it reads the token's `exp` once, and if Cursor
has stored a usable token it re-checks that account immediately. The production .NET reader/client was also verified on this PC at
2026-09-20 12:35 UTC: server identity matched, four separate quota rows were read,
three contained known percentages, four carried reset timestamps, and the optional
Grok request completed. The probe wrote no account, connection or quota cache.

## Usage fields and display rules

The web usage response has this shape, with the optional values preserved as
optional values:

```text
billingCycleStart, billingCycleEnd, membershipType, limitType, isUnlimited
autoModelSelectedDisplayMessage, namedModelSelectedDisplayMessage
individualUsage.plan:
  enabled, used, limit, remaining, breakdown.{included, bonus, total}
  autoPercentUsed, apiPercentUsed, totalPercentUsed
individualUsage.onDemand: enabled, used, limit, remaining
teamUsage: optional shared/team blocks
```

The percentages and the dollar/cents counters are different source metrics.
Cursor's own support response says that `totalPercentUsed`,
`autoPercentUsed`, and `apiPercentUsed` are not calculated as
`totalSpend / limit`; the dashboard `displayMessage` uses
`includedSpend / limit` and can disagree with those percentages. Therefore:

- `autoPercentUsed` is the monthly Cursor Models / Auto + Composer lane;
  display its remaining percentage as `100 - value` when the field is present.
- `apiPercentUsed` is the monthly Other Models / named-model lane; display it
  separately with its own remaining percentage.
- `totalPercentUsed` is an aggregate source metric, not a third independent
  quota. Only when both split percentages are absent, it is shown as the
  explicitly labelled **Plan total** fallback. An invalid split is unknown and
  does not make the total a substitute for it. Do not derive a bar from
  `plan.used / plan.limit`, and do not merge the Auto and API lanes.
- `billingCycleEnd` is the reset timestamp for the monthly lanes. The app's
  `updatedAt` is the actual successful response time, not the billing-cycle
  timestamp.
- `individualUsage.onDemand` is a separate spend allowance. A numeric limit is
  displayable as its own row. A null or missing limit stays unknown; only an
  explicit unlimited flag means unlimited. Neither becomes zero. An explicitly
  disabled allowance is shown as Off.
- `teamUsage` is a separate shared/team scope. It must not be combined with an
  individual allowance; if the source cannot identify the applicable scope,
  leave that lane unavailable.

The optional Sand/Grok Bot response is another independent allowance:

```text
currentPeriodStart, nextResetTimestampUtc, usagePercent
hasAvailableUsage, hasNonZeroIncludedLimit, includedLimitZero
sandTrialExpiresAt
```

Show it only when the response establishes an included allowance or an
unexpired trial. A paid allowance resets at `nextResetTimestampUtc`; a trial
expiry is not a recurring reset. A missing/malformed/expired trial, or a Sand
request failure, must omit only this lane and preserve the monthly lanes.
The display names match Plan & Usage: `cursor-auto` is **Cursor Models · Monthly**,
`cursor-api` is **Other Models · Monthly**, and `cursor-sand` is **Grok Bot · Weekly**.
Korean uses the same official names with **월간/주간**. These are presentation labels only;
no duration or reset is synthesized and the internal keys and selection policy stay unchanged.

Widget reset countdowns (2026-10-14): the existing Monthly / Weekly heading row shows the same `ResetCountdown` format as
Codex and Claude, calculated from the reported `ResetsAt` and the local clock. Adjacent
allowances share a heading and countdown only when both their cadence and exact reported
deadline match; formatted text is not used to decide this. Different monthly deadlines,
or a deadline missing for only one monthly allowance, receive separate headings. Two
missing deadlines may share an explicit **Reset not provided** heading. An elapsed
deadline shows **Awaiting refresh**; no period is added to invent the next reset.

The exact local date/time stays in the allowance tooltip and existing detail popup.
This changes presentation only: no provider requests, model calls, cache fields or account
bindings are added. Fixed module width, usage rows and ring dimensions are retained.
Normal countdowns use the existing single heading row; exceptionally long localized
missing, elapsed or imminent-reset states use a second line without shrinking or
clipping text. Independent differing deadlines require additional headings.

Sand failure and retry metadata are persisted independently. A Sand retry deadline skips
only that request; verified monthly responses continue to update their own timestamp and
remain available. The popup can explain the missing Grok data without marking the monthly
sample stale. A previously received Grok value is not attached to a new monthly receipt.

Missing, null, malformed, or failed values remain unknown. They are not
converted to zero. A failed refresh may retain the last valid snapshot and its
original successful timestamp, but must not claim that a stale value is current.
CodexBar also has a legacy request-based `GET /api/usage?user=<sub>` fallback.
CycleArc does not implement that unverified legacy route; it leaves an unsupported
plan unknown instead of mixing request counts with token-based Auto/API lanes.

## Source evidence

- [Cursor official usage and limits](https://prod.cursor.com/help/models-and-usage/usage-limits) documents the separate monthly Cursor Models and Other Models pools and billing-cycle reset.
- [Cursor Grok Bot documentation](https://cursor.com/docs/grok-bot) confirms the official Grok Bot name and weekly usage reset (checked 2026-09-20).
- [CodexBar Cursor provider notes](https://github.com/steipete/CodexBar/blob/main/docs/cursor.md) documents the endpoint set, app-token fallback, cookie construction policy, and independent Sand allowance.
- [CodexBar Cursor app auth](https://github.com/steipete/CodexBar/blob/main/Sources/CodexBarCore/Providers/Cursor/CursorAppAuth.swift) shows read-only `state.vscdb` access, JWT `sub`/`exp` handling, and the `WorkosCursorSessionToken` construction.
- [CodexBar status probe](https://github.com/steipete/CodexBar/blob/main/Sources/CodexBarCore/Providers/Cursor/CursorStatusProbe.swift) shows Cookie-only web requests, `Origin` handling for Sand, and legacy request fallback.
- [CodexBar usage-summary projection](https://github.com/steipete/CodexBar/blob/main/Sources/CodexBarCore/Providers/Cursor/CursorStatusProbe%2BUsageSummary.swift) shows the optional fields and separate plan/Auto/API/on-demand/team paths.
- [CodexBar Sand projection](https://github.com/steipete/CodexBar/blob/main/Sources/CodexBarCore/Providers/Cursor/CursorSandUsage.swift) defines the paid/trial/reset semantics.
- [Cursor support forum: usage-summary example](https://forum.cursor.com/t/cursor-usages-is-not-showing-correct-information/170210/16) contains a sanitized public response shape with explicit `null` on-demand limits.
- [Cursor support forum: percentage semantics](https://forum.cursor.com/t/bug-report-dashboard-ui-percentages-frozen-due-to-totalpercentused-calculation-bug-in-get-current-period-usage-api/168210/7) explains why percentage fields and included dollar counters can disagree.
- [CodexBar 0.61.0 release](https://github.com/steipete/CodexBar/releases/tag/v0.61.0) is the current upstream release observed during this research; the `main` source links above may contain later changes.

## Aggregate plan currency projection — 2026-10-13

An invalid Auto, API or total percentage (including a value outside 0–100) stays
unknown. An invalid optional budget leaves other valid readings intact. Personal,
team on-demand, team pool and member-cap errors use separate failure keys
(`cursor-on-demand-unavailable`, `cursor-team-on-demand-unavailable`,
`cursor-team-pool-unavailable`, `cursor-overall-unavailable`). Older builds may
ignore a cache containing a new failure key and fetch again. Malformed required
containers, contradictory cycle dates and wholly malformed responses still fail
the check. Failed checks retain the verified previous sample and its original
time. After the known end, the card identifies the expired period.

The selected-account card now displays `individualUsage.plan.{used,limit,remaining}` and `breakdown.{included,bonus,total}` independently from personal on-demand, member caps and shared-team amounts. USD cents are normalized once and reported negative remaining is retained. Malformed optional plan amounts preserve Auto/API percentages and retain an older amount observation only in the same confirmed open period with a warning. There is no verified monetary split for Auto/API percentage lanes: speculative prefix fields are not parsed and percentages never become dollars. See [Credit sources](CREDIT-SOURCES.md).
