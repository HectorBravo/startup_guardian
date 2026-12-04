# AI Tasks Log

## Summary

| Created | Task | Status | Type | Subtasks | Time Spent | Blockers |
|---------|------|--------|------|----------|------------|----------|
| 05-12-2026 00:01:00 | [T1: Build Startup Guardian](#task-t1-build-startup-guardian) | <span style="background-color:#22863a;color:#fff;padding:2px 8px;border-radius:12px;font-size:12px;">done</span> | <span style="background-color:#22863a;color:#fff;padding:2px 8px;border-radius:12px;font-size:12px;">feat</span> | 8/8 | 25m | none |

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
