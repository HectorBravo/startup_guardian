# Startup Guardian

A native Windows utility that combines **startup management** (like Startup Manager) with **real-time monitoring** (like SterJo Startup Patrol) — without the memory leaks.

![Screenshot](screenshot.png)

## Features

- **Monitors 13+ startup locations** in real time:
  - Registry Run/RunOnce (HKCU, HKLM, WOW6432Node)
  - Startup Folders (User, Common)
  - Winlogon (Userinit, Shell)
  - AppInit_DLLs
  - Scheduled Tasks (with logon/boot triggers)
  - Windows Services (Auto-start)

- **Instant alert popup** when a new startup item is detected (same UX as Startup Patrol)
  - Shows section, name, value, digital signature status
  - One-click: **Allow** / **Disable** / **Delete**

- **Full startup manager** (same as Startup Manager):
  - List all items with Status, Title, Command, Location, Signature
  - Enable/Disable (uses `!` prefix convention — reversible)
  - Delete permanently
  - Add new items with Location selector

- **Auto-update**: checks GitHub Releases on startup, offers one-click update

## How Disable Works

| Item Type | Disable Mechanism |
|-----------|------------------|
| Registry value | Renames value with `!` prefix (preserves data) |
| Startup folder file | Renames file with `!` prefix |
| Scheduled task | `schtasks /change /disable` |
| Service | `sc config start=manual` |

## Building

Requires **.NET 8 SDK** (Windows).

```powershell
dotnet build startup_guardian.sln -c Release
```

Output: `src\StartupGuardian\bin\Release\net8.0-windows\StartupGuardian.exe`

## Running

```powershell
.\src\StartupGuardian\bin\Release\net8.0-windows\StartupGuardian.exe
```

The app minimizes to system tray on close. Double-click the tray icon to restore.

> **Tip**: HKLM items and services require admin. Run as Administrator for full functionality.

## Release

```powershell
.\release.ps1 -Notes "What's new in this release"
```

This builds, publishes, zips, and creates a GitHub Release tagged `gui/<timestamp>`.

## Technology

- C# / .NET 8 / WinForms
- Zero COM interop (uses `schtasks` CLI for tasks, `sc.exe` for services)
- Proper `try/finally` + disposal — no handle leaks
- Single-instance via mutex
- DPI-aware (PerMonitorV2)

## Why Not SterJo Startup Patrol?

SterJo Startup Patrol leaks ~216 handles/minute (VB6 app from 2013), reaching 900K+ handles after a few days. Startup Guardian provides the same real-time monitoring with proper resource management and covers far more persistence vectors.
