# AI Tasks Log

## Summary

| Created | Task | Status | Type | Subtasks | Time Spent | Blockers |
|---------|------|--------|------|----------|------------|----------|
| 05-12-2026 02:54:36 | [T2: Autoruns-style tabs, publisher colors, VT, state](#task-t2-autoruns-style-tabs) | <span style="background-color:#0969da;color:#fff;padding:2px 8px;border-radius:12px;font-size:12px;">in_progress</span> | <span style="background-color:#0969da;color:#fff;padding:2px 8px;border-radius:12px;font-size:12px;">feat</span> | 0/16 | 0m | none |

> ✅ **1 completed task(s)** — [View completed tasks](#completed-tasks)

---

## Task T2: Autoruns-style tabs

- **Status**: <span style="background-color:#0969da;color:#fff;padding:2px 8px;border-radius:12px;font-size:12px;">in_progress</span>
- **Type**: <span style="background-color:#0969da;color:#fff;padding:2px 8px;border-radius:12px;font-size:12px;">feat</span>
- **Created**: 05-12-2026 02:54:36
- **Last Updated**: 05-12-2026 02:54:36
- **Time Spent**: 0m
- **Branch**: [`feat/ai-autoruns-style-tabs`](https://github.com/HectorBravo/startup_guardian/tree/feat/ai-autoruns-style-tabs)
- **Commit(s)**: pending
- **Blockers**: none
- **Findings & Notes**:
  - UI rewrite: TabControl (Startup Apps / Services / Scheduled Tasks), each with own ListView + column visibility/order persisted
  - Autoruns row colors: Blue=Microsoft-verified, Green=verified-other, Red=Not-Verified, Yellow=file-not-found
  - Publisher replaces Signature column; image path split from arguments; process icon prefix on title
  - "Last change detected" + VirusTotal columns; state in JSON under %APPDATA%\StartupGuardian
  - Startup Apps scan immediate; Services/Tasks load async (tab activation)
  - Multiple stacked alerts (no sound, no mask); compact
  - Close to tray hides taskbar entry
  - VirusTotal needs an API key — stored in settings; graceful N/A when absent; score keyed by SHA256, reset when image hash changes

### User Confirmations

**Pending (awaiting user response):**

- None yet.

**Confirmed (user provided):**

- (05-12-2026 02:50:00) Autoruns color scheme → Blue=MS verified, Green=other verified, Red=Not Verified, Yellow=file-not-found ("File not found: <path>").
- (05-12-2026 02:50:00) Output bin under repo `bin/` like gadgets.

### Subtasks / Plan

- [ ] S1 — Extend `StartupItem` model: Publisher, IsVerified, PublisherKind, ImagePath, Arguments, Description, FileHash, LastChange, VtScore, VtCheckedAt, IconPath, FileNotFound
- [ ] S2 — `AppState` JSON store (%APPDATA%\StartupGuardian\state.json): per-tab columns (visible+width+order), search text, last-change map, VT cache {hash→score,checkedAt}, VT api key, last baseline
- [ ] S3 — `PublisherHelper`: extract publisher name + verified (X509 chain) + SHA256 hash + file-exists; classify Microsoft/other/notverified/missing
- [ ] S4 — `IconHelper`: cache ExtractAssociatedIcon per path into a shared ImageList
- [ ] S5 — `VirusTotalClient`: SHA256 → GET /files/{hash}; parse detection ratio; cache; async; reset on hash change
- [ ] S6 — Providers populate new fields (ImagePath/Arguments split, Description from version info, IconPath)
- [ ] S7 — MainForm → TabControl with 3 tabs; per-tab ListView + column manager; search box (filter all columns); async load (apps fast, services/tasks on tab focus)
- [ ] S8 — Column definitions per tab (id, header, width, visible) + persistence + context-menu to toggle
- [ ] S9 — Publisher color rendering per row (Blue/Green/Red/Yellow) + Publisher column
- [ ] S10 — Process icon prefix in title column via ImageList
- [ ] S11 — "Last change detected" column (from state, updates when item command/hash changes)
- [ ] S12 — VirusTotal column (async fills score; "..." while checking)
- [ ] S13 — Alert queue: multiple non-modal, compact stacked cards; no sound; each Allow/Disable/Delete independently
- [ ] S14 — Edit existing entry (double-click + Edit context menu); Add/Edit dialog: Command + Parameters separate fields
- [ ] S15 — Services tab columns (icon, description, publisher, image path, last change, VT); Scheduled Tasks tab columns (image+icon, description, publisher, image path, last change, VT, last execution)
- [ ] S16 — release.ps1 → publish under repo `bin/`; screenshots per tab; confirm auto-update via a real GitHub release
- [ ] S17 — Right-click column context menu includes "Jump to image" (opens Explorer at the selected row's image path, /select)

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
