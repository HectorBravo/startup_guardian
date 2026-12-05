# Startup Guardian

A native Windows utility that combines **startup management** (like Startup Manager) with **real-time monitoring** (like SterJo Startup Patrol) — without the memory leaks.

## Tabs

### Startup Apps
![Startup Apps](screenshot_apps.png)

### Services
![Services](screenshot_services.png)

### Scheduled Tasks
![Scheduled Tasks](screenshot_tasks.png)

## Features

- **Three tabs** (Startup Apps, Services, Scheduled Tasks), each with its own
  visible columns + column order, persisted between runs.
- **Autoruns-style row colors**:
  - **Blue** — verified **Microsoft** publisher
  - **Green** — verified **non-Microsoft** publisher
  - **Red** — **not verified** (image exists, no valid signature)
  - **Yellow** — **image file not found** (Image Path shows `File not found: <path>`)
- **Process icons** prefix the Title column; **Publisher** column replaces the old
  signature column; **Image Path** is split from **Arguments**.
- **Last change detected** column — persisted in `%APPDATA%\StartupGuardian\state.json`,
  updates automatically when an item's command or file hash changes.
- **VirusTotal** column — checks each image by SHA256 (score resets when the file
  changes). Requires an API key set in **Settings**; off until then.
- **Real-time alert cards** (no sound) stack at the bottom-right when a new startup
  item is detected; each is resolved independently with **Allow / Disable / Delete**.
- **Edit** any registry entry (double-click or the Edit button) with separate
  **Command** and **Parameters** fields; **Browse…** for the image path.
- **Search box** filters across every column (name, command, publisher, path, …).
- **Jump to image** (right-click) opens Explorer at the image location.
- **Close to tray** hides the taskbar entry but keeps monitoring.
- **Auto-update** via GitHub Releases (one-click), same pattern as nvidia_app/gadgets.

## Monitored locations (Startup Apps tab)

- Registry `Run` / `RunOnce` (HKCU, HKLM, WOW6432Node)
- Startup Folders (User, Common)
- `Winlogon\Userinit` and `Winlogon\Shell`
- `AppInit_DLLs`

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
