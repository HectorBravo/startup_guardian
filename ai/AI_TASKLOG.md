# AI Tasks Log

## Summary

| Created | Task | Status | Type | Subtasks | Time Spent | Blockers |
|---------|------|--------|------|----------|------------|----------|
| 05-12-2026 05:16:48 | [T3: Autoruns polish batch (a-s + update banner)](#task-t3-autoruns-polish-batch) | <span style="background-color:#22863a;color:#fff;padding:2px 8px;border-radius:12px;font-size:12px;">done</span> | <span style="background-color:#9e6a03;color:#fff;padding:2px 8px;border-radius:12px;font-size:12px;">fix</span> | 24/25 | 2h 45m | none |
| 06-12-2026 01:41:06 | [T4: Alert redesign + history/undo + whitelisting](#task-t4-alert-redesign--historyundo--whitelisting) | <span style="background-color:#22863a;color:#fff;padding:2px 8px;border-radius:12px;font-size:12px;">done</span> | <span style="background-color:#22863a;color:#fff;padding:2px 8px;border-radius:12px;font-size:12px;">feat</span> | 9/9 | 45m | none |
| 06-12-2026 03:14:45 | [T5: Batch a–v (tooltips, alerts, pserv services, MUI/env/lnk, VT badges, history)](#task-t5-batch-a-v) | <span style="background-color:#22863a;color:#fff;padding:2px 8px;border-radius:12px;font-size:12px;">done</span> | <span style="background-color:#22863a;color:#fff;padding:2px 8px;border-radius:12px;font-size:12px;">feat</span> | 20/22 | 1h 5m | none |

> ✅ **5 completed task(s)** — [View completed tasks](#completed-tasks)

---

## Task T5: Batch a–v

- **Status**: <span style="background-color:#22863a;color:#fff;padding:2px 8px;border-radius:12px;font-size:12px;">done</span>
- **Type**: <span style="background-color:#22863a;color:#fff;padding:2px 8px;border-radius:12px;font-size:12px;">feat</span>
- **Created**: 06-12-2026 03:14:45
- **Last Updated**: 06-12-2026 03:14:45
- **Time Spent**: 1h 5m (this continuation session; earlier spans in prior commits)
- **Branch**: [`feat/ai-autoruns-style-tabs`](https://github.com/HectorBravo/startup_guardian/tree/feat/ai-autoruns-style-tabs)
- **Commit(s)**: [0abc212](https://github.com/HectorBravo/startup_guardian/commit/0abc2128cc8ba537cffb4175a97dbdd29806aea2)
- **Blockers**: none
- **Findings & Notes** (visually verified against running app — 3 tabs + alert card screenshots):
  - (b/e/g) Toolbar/menus ASCII-clean (no mojibake); Title column draws the app icon **before** the text with a gap; Status column uses real toggle pills (green=on/grey=off), not a tick.
  - (d) Legend row removed; row-color meaning shown as a hover tooltip. Color priority: file-not-found > not-verified > needs-quotes > verified-by-Microsoft > verified.
  - (e) Alert card is SterJo-style: title bar + icon, red "New startup item detected!" banner, Section/Name/Value, item icon on the right, **Digital Signature on the right above the buttons**, Whitelist/Allow/Disable/Delete. (k/l) Card is compact, grey footer band. (f) Modified alerts show Previous vs Current. (g) One card at a time; next only after resolving.
  - (c) Filter/search keeps focus on tab switch until the user clicks elsewhere.
  - (e→services) Services tab no longer empty: 936 services, MUI-resolved localized **descriptions**, icons, pills. **Known gap (2 remaining):** some driver **Display Names** still render raw `@inf,%VAR%;` MUI tokens in the Title column (descriptions resolve, display names don't) — needs LoadMUIString on the INF's MUI pair.
  - (f/pserv) `ServicePropertiesDialog` (new): pserv-style properties — Display Name, Description, Image Path, Startup Type dropdown (Boot/System/Automatic/Manual/Disabled), Log on (System/This Account+password), plus a row context menu (Start/Stop/Restart/Pause/Continue, Startup:…, Registry editor, Explorer, CMD, Copy, Properties).
  - (h/i) Row context menu: Copy cell value; Go to registry entry (regedit jump).
  - (j) Links (.lnk): signature/icon resolved from the **target** file (new `LnkHelper`), not the .lnk itself.
  - (m) Service binary paths resolve (`\SystemRoot\`, `\??\`, etc.) via env/syspath expansion.
  - (n/o) Services show Start mode + Run-as User columns.
  - (q) Alert text is readable (wrapped, adequate contrast).
  - (t/u/v) History dialog on the main window; Undo re-enabled when the recorded data can reverse it; "Flush all" + "Whitelisted" column + "Flush whitelisted" buttons.
  - Chores: removed unused `System.ServiceProcess.ServiceController` NuGet ref; purged stale `0/0` VT cache entries; ColumnSchema bumped to 2 to reset stale column layouts. **Stripped all temporary `sg_dbg.log` diagnostics** (MainForm.Populate.cs, MainForm.Monitor.cs, RealtimeMonitor.cs) — app is silent again.

---


## Task T4: Alert redesign + history/undo + whitelisting

- **Status**: <span style="background-color:#22863a;color:#fff;padding:2px 8px;border-radius:12px;font-size:12px;">done</span>
- **Type**: <span style="background-color:#22863a;color:#fff;padding:2px 8px;border-radius:12px;font-size:12px;">feat</span>
- **Created**: 06-12-2026 01:41:06
- **Last Updated**: 06-12-2026 01:41:06
- **Time Spent**: 45m
- **Branch**: [`feat/ai-autoruns-style-tabs`](https://github.com/HectorBravo/startup_guardian/tree/feat/ai-autoruns-style-tabs)
- **Commit(s)**: [8beca8c](https://github.com/HectorBravo/startup_guardian/commit/8beca8cc8c4bc55422e50b9cd2f244acf8436cb5)
- **Blockers**: none
- **Findings & Notes**:
  - (a) Registry values now ALWAYS stored quoted (`BuildValue` in MainForm.Edit.cs) → no more false "needs quotes".
  - (c) Stable display order: `_itemOrder` slot map in MainForm.cs; edits (delete+recreate) keep position.
  - (d) Legend bar removed; row-color meaning now a hover tooltip (TabView.OnMouseMove).
  - (e/f/h) AlertQueue rewritten: SterJo-style card (icon, Section/Name/Value, Digital Signature, wrapped readable text), timestamp "dd MMMM yyyy HH:mm:ss", Modified alerts show Previous vs Current (monitor now baselines command+sig, event carries prevCommand).
  - (g) One card at a time; next shown only after resolving current.
  - (i) `HistoryDialog` (tray → Action history) + `_state.History` (500 cap); Undo reverses Disable/Enable/Delete/Whitelist.
  - (j) Whitelist: `_state.Whitelisted` (key→ISO), monitor skips whitelisted keys, Whitelist button on task/service alert cards, Whitelist column on Services+Tasks tabs, Whitelist/Un-whitelist in row menu.
  - (k) Row menu greys out Enable when already enabled (and vice-versa).
  - (l) ToggleItem now flips the row in place (Populate + UpdateStatus) instead of full rescan.

---

## Task T3: Autoruns polish batch

- **Status**: <span style="background-color:#22863a;color:#fff;padding:22863a;color:#fff;padding:2px 8px;border-radius:12px;font-size:12px;">done</span>
- **Type**: <span style="background-color:#9e6a03;color:#fff;padding:2px 8px;border-radius:12px;font-size:12px;">fix</span>
- **Created**: 05-12-2026 05:16:48
- **Last Updated**: 05-12-2026 06:58:00
- **Time Spent**: 2h 45m
- **Branch**: [`feat/ai-autoruns-style-tabs`](https://github.com/HectorBravo/startup_guardian/tree/feat/ai-autoruns-style-tabs)
- **Commit(s)**: pending
- **Blockers**: none
- **Findings & Notes**:
  - (b) Mojibake root cause: earlier PowerShell `Set-Content` round-trip read UTF-8 as ANSI. FIX: ASCII-only literals; glyphs via `\uXXXX`.
  - (c) Shifted columns root cause: `new ListViewItem{}` (empty main text) + all columns added as subitems → shifted right one; icon draws in col 0. FIX: col-0 = item main text (Title), rest subitems.
  - (j/l) Signed (artcraft/svchost) shown Not Verified: `X509Chain.Build` on code-signing certs fails. FIX: WinVerifyTrust for validity; publisher from cert O=/CN=; unsigned → LegalCopyright then CompanyName.
  - **Crash fix**: `Marshal.StructureToPtr` was called with `fDeleteOld=true` on freshly-allocated memory in `PublisherHelper.IsAuthenticodeValid` → .NET freed garbage → AV in `coreclr.dll`. Fixed to `false`.
  - App icon: `app.ico` (5 sizes: 16/24/32/48/256, PNG-compressed Vista ICO) generated via `System.Drawing` and wired via `<ApplicationIcon>` in csproj. Also `Icon.ExtractAssociatedIcon(Application.ExecutablePath)` used for tray.

### Subtasks / Plan

- [x] (a) release.ps1 → normal build, then copy runnable set (exe+dll+json+ServiceController.dll) to repo `bin\`
- [x] (b) ASCII-only toolbar/menu labels; re-authored MainForm.cs (no emoji)
- [x] (t,u) Toolbar: blinking blue "Update available" + "Check updates" button; startup + hourly; no popup
- [x] (c) TabView.Populate: alignment fixed; icon in first (Title) column
- [x] (d) Rename Arguments → Parameters
- [x] (g) Add/Edit dialog: Comment removed; smaller
- [x] (h) Browse opens image folder (Edit: image dir; Add: only if selected this session)
- [x] (i) Smart SplitCommand for unquoted spaced paths
- [x] (j) Publisher via WinVerifyTrust + LegalCopyright fallback
- [x] (k) Tasks: filters removed; show all enabled/disabled
- [x] (l) svchost/services verified (follows j)
- [x] (m) Comment column removed
- [x] (n) AutoWidth columns by default
- [x] (o) Show disabled items (services/tasks all)
- [x] (p) Alert card: white bg, readable layout
- [x] (q) Monitor detects enabled/disabled changes → alerts
- [x] (r) Status column → tick glyph (✓/✗ via \uXXXX escape)
- [x] (s) "Run" command in apps right-click menu
- [x] (e) Settings: full text + rate limits + link + Start-minimized checkbox
- [x] (f) VT only via right-click; "2 / 70" format; good/bug icons; report link
- [x] AppState migration (drop comment, rename params, autowidth)
- [x] Crash fix (StructureToPtr AV)
- [x] Custom app icon (task d)
- [x] Start minimized to tray, default ON (task e)
- [x] Rename "Recalc hashes" → "Refresh"; merged the two refresh buttons (task f)
- [ ] Screenshot each tab (blocked by multi-monitor DPI in this agent env; user to capture on their machine)

- **Status**: <span style="background-color:#22863a;color:#fff;padding:2px 8px;border-radius:12px;font-size:12px;">done</span>
- **Type**: <span style="background-color:#0969da;color:#fff;padding:2px 8px;border-radius:12px;font-size:12px;">feat</span>
- **Created**: 05-12-2026 02:54:36
- **Last Updated**: 05-12-2026 03:15:40
- **Time Spent**: 1h 20m
- **Branch**: [`feat/ai-autoruns-style-tabs`](https://github.com/HectorBravo/startup_guardian/tree/feat/ai-autoruns-style-tabs)
- **Commit(s)**: [ab761c5](https://github.com/HectorBravo/startup_guardian/commit/ab761c5cbdea04e2be9a5bb50e54fa32fa4b3578)
- **Release**: [gui/20261205_0311](https://github.com/HectorBravo/startup_guardian/releases/tag/gui/20261205_0311)
- **Blockers**: none
- **Findings & Notes**:
  - UI rewrite: TabControl (Startup Apps / Services / Scheduled Tasks); each tab has its own ListView with visible-columns + order persisted to state.json.
  - Autoruns row colors: Blue=Microsoft-verified, Green=verified-other, Red=Not-Verified, Yellow=file-not-found (Image Path shows "File not found: <path>"). Verified live on all three tabs.
  - Publisher column replaces Signature; process icon prefixed on Title; Command split into Image Path + Arguments columns.
  - "Last change detected" column persisted in %APPDATA%\StartupGuardian\state.json; VirusTotal column (SHA256-keyed, reset on image change; off until key set in Settings).
  - Multiple non-modal compact alert cards stack bottom-right (no sound, no masking); each Allow/Disable/Delete independently.
  - Add/Edit dialog has separate Command + Parameters fields + Browse…; Edit reachable via toolbar, context menu, and double-click.
  - Auto-update CONFIRMED end-to-end: release `gui/20261205_0311` published via release.ps1 (under repo `bin/StartupGuardian`); a stale exe prompted "New version available: gui/20261205_0311 — Update now?".
  - **Bug fixed**: `schtasks /query /xml` emits one `<?xml?>` prolog per task inside a `<Tasks>` wrapper (invalid XML). Fix = strip every `<?xml[^>]*?>` before `LoadXml`, and do NOT set `StandardOutputEncoding=Unicode` (corrupts schtasks output). Result: 278 tasks parse, 7 third-party startup tasks shown.

### User Confirmations

**Pending (awaiting user response):**

- None yet.

**Confirmed (user provided):**

- (05-12-2026 02:50:00) Autoruns color scheme → Blue=MS verified, Green=other verified, Red=Not Verified, Yellow=file-not-found ("File not found: <path>").
- (05-12-2026 02:50:00) Output bin under repo `bin/` like gadgets.

### Subtasks / Plan

- [x] S1 — Extend `StartupItem` model: Publisher, IsVerified, PublisherKind, ImagePath, Arguments, Description, FileHash, LastChange, VtScore, VtCheckedAt, IconPath, FileNotFound
- [x] S2 — `AppState` JSON store (%APPDATA%\StartupGuardian\state.json): per-tab columns (visible+width+order), search text, last-change map, VT cache {hash→score,checkedAt}, VT api key, last baseline
- [x] S3 — `PublisherHelper`: extract publisher name + verified (X509 chain) + SHA256 hash + file-exists; classify Microsoft/other/notverified/missing
- [x] S4 — `IconHelper`: cache ExtractAssociatedIcon per path into a shared ImageList
- [x] S5 — `VirusTotalClient`: SHA256 → GET /files/{hash}; parse detection ratio; cache; async; reset on hash change
- [x] S6 — Providers populate new fields (ImagePath/Arguments split, Description from version info, IconPath)
- [x] S7 — MainForm → TabControl with 3 tabs; per-tab ListView + column manager; search box (filter all columns); async load (apps fast, services/tasks on tab focus)
- [x] S8 — Column definitions per tab (id, header, width, visible) + persistence + context-menu to toggle
- [x] S9 — Publisher color rendering per row (Blue/Green/Red/Yellow) + Publisher column
- [x] S10 — Process icon prefix in title column via ImageList
- [x] S11 — "Last change detected" column (from state, updates when item command/hash changes)
- [x] S12 — VirusTotal column (async fills score; "..." while checking)
- [x] S13 — Alert queue: multiple non-modal, compact stacked cards; no sound; each Allow/Disable/Delete independently
- [x] S14 — Edit existing entry (double-click + Edit context menu); Add/Edit dialog: Command + Parameters separate fields
- [x] S15 — Services tab columns (icon, description, publisher, image path, last change, VT); Scheduled Tasks tab columns (image+icon, description, publisher, image path, last change, VT, last execution)
- [x] S16 — release.ps1 → publish under repo `bin/StartupGuardian`; screenshots per tab; auto-update confirmed via real GitHub release gui/20261205_0311
- [x] S17 — Right-click context menu includes "Jump to image" (opens Explorer /select at the row's image path)

### Full Context Notes for AI Agents

> Self-contained recovery notes.

State file: `%APPDATA%\StartupGuardian\state.json`. Structure:
```
{
  "vtApiKey": "",
  "columns": { "apps": [ {id,header,width,visible}, ... ], "services": [...], "tasks": [...] },
  "search": { "apps":"", "services":"", "tasks":"" },
  "lastChange": { "<itemKey>": "ISO8601" },
  "baseline": { "<itemKey>": "<hash|command>" },
  "vt": { "<sha256>": { "score":"0/70", "checkedAt":"ISO8601" } }
}
```

Color rule (helper `Colorize(item)`):
- item.FileNotFound → Yellow #FFF4CC
- !item.IsVerified → Red #FFDCDC
- IsVerified && publisher~"Microsoft" → Blue #DCE9FF
- IsVerified (other) → Green #DFF5DF

VirusTotal: needs key. Endpoint `https://www.virustotal.com/api/v3/files/{sha256}`, header `x-apikey`. If HTTP 404 → never scanned (submit optional; keep simple: show "not scanned"). If data.attributes.last_analysis_stats → malicious+harmless/suspicious → "M/S". Only run when key present; queue serially to respect rate limit; never block UI.

Startup scan on Load; services+tasks load when their tab first selected (and on Refresh). Keep monitor timer but it's fine if heavy scans are async.

Files already present (from T1) that will be edited/added — see repo tree under src/StartupGuardian.

---

## Completed Tasks

| Created | Task | Type | Subtasks | Time Spent |
|---------|------|------|----------|------------|
| 05-12-2026 02:54:36 | [T2: Autoruns-style tabs](#task-t2-autoruns-style-tabs-done) | <span style="background-color:#0969da;color:#fff;padding:2px 8px;border-radius:12px;font-size:12px;">feat</span> | 17/17 | 1h 20m |
| 05-12-2026 00:01:00 | [T1: Build Startup Guardian](#task-t1-build-startup-guardian) | <span style="background-color:#22863a;color:#fff;padding:2px 8px;border-radius:12px;font-size:12px;">feat</span> | 8/8 | 25m |

## Task T1: Build Startup Guardian

- **Status**: <span style="background-color:#22863a;color:#fff;padding:2px 8px;border-radius:12px;font-size:12px;">done</span>
- **Type**: <span style="background-color:#22863a;color:#fff;padding:2px 8px;border-radius:12px;font-size:12px;">feat</span>
- **Created**: 05-12-2026 00:01:00
- **Last Updated**: 05-12-2026 00:25:00
- **Time Spent**: 25m
- **Branch**: [`main`](https://github.com/HectorBravo/startup_guardian/tree/main)
- **Commit(s)**: [b7d20cd](https://github.com/HectorBravo/startup_guardian/commit/b7d20cd)
- **Blockers**: none
- **Findings & Notes**:
  - C# .NET 8 WinForms chosen for native feel + zero runtime deps
  - ScheduledTaskProvider uses `schtasks /query /xml` CLI (NOT COM) — COM `Schedule.Service` dynamic calls crash .NET 8 runtime with ACCESS_VIOLATION
  - SignatureHelper uses `X509Certificate.CreateFromSignedFile` (NOT WinVerifyTrust P/Invoke — crashes with bad IntPtr.Zero)
  - `!` prefix convention for disable (matches Startup Manager)

### Subtasks / Plan

- [x] Project scaffold (.sln, .csproj, .manifest, .gitignore)
- [x] Models (StartupItem, LocationKind enum)
- [x] Registry provider (Run, RunOnce, Winlogon, AppInit, WOW6432Node)
- [x] Startup Folder provider
- [x] Scheduled Task provider (schtasks CLI)
- [x] Service provider (sc.exe)
- [x] MainForm with ListView + toolbar + tray + alert + add dialog
- [x] RealtimeMonitor (3s poll diff, event-based notification)
- [x] UpdateService (GitHub Releases, same pattern as nvidia_app/gadgets)
- [x] release.ps1
- [x] README.md + screenshot
- [x] Initial commit + push

### Full Context Notes for AI Agents

Project at `D:\Repos\startup_guardian`, remote `github.com:HectorBravo/startup_guardian`.
Build: `dotnet build startup_guardian.sln -c Release`
Output: `src\StartupGuardian\bin\Release\net8.0-windows\StartupGuardian.exe`

Key decisions:
- .NET 8 SDK only (not .NET Framework 4.8 as originally planned — SDK is what's installed)
- WinForms (not WPF) for native look
- `System.ServiceProcess.ServiceController` NuGet for services
- `schtasks /query /xml` for tasks (avoid COM crashes)
- `X509Certificate.CreateFromSignedFile` for signature check (avoid WinVerifyTrust P/Invoke crash)
- `System.Threading.Timer` (fully qualified — WinForms Timer is ambiguous)
- Mutex with AbandonedMutexException handling for single-instance
- Form closes to tray; tray menu has Show/Exit

Release mechanism: `release.ps1` stamps assemblies + creates GitHub Release with tag `gui/<yyyyMMdd_HHmm>`. UpdateService compares exe LastWriteTime vs newest `gui/` release tag (30 min tolerance). Swap helper PowerShell script waits for process exit, backs up, extracts, relaunches.
