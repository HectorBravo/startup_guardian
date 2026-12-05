using HectorBravo.StartupGuardian.Models;
using Microsoft.Win32;

namespace HectorBravo.StartupGuardian.Providers;

/// <summary>Handles all registry-based Run/RunOnce/Winlogon/AppInit startup locations.</summary>
public sealed partial class RegistryProvider : IStartupProvider
{
    private const string DisabledPrefix = "!";

    private static readonly (LocationKind Kind, string Display, string Hive, string Path)[] Locations = new[]
    {
        (LocationKind.RegistryUserRun,         "[REG] User - Run",           "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Run"),
        (LocationKind.RegistryUserRunOnce,     "[REG] User - RunOnce",       "HKCU", @"Software\Microsoft\Windows\CurrentVersion\RunOnce"),
        (LocationKind.RegistryMachineRun,      "[REG] Machine - Run",        "HKLM", @"Software\Microsoft\Windows\CurrentVersion\Run"),
        (LocationKind.RegistryMachineRunOnce,  "[REG] Machine - RunOnce",    "HKLM", @"Software\Microsoft\Windows\CurrentVersion\RunOnce"),
        (LocationKind.RegistryMachineRunOnce32,"[REG] Machine - RunOnce32",  "HKLM", @"Software\Wow6432Node\Microsoft\Windows\CurrentVersion\RunOnce"),
    };

    public IEnumerable<StartupItem> Scan()
    {
        foreach (var (kind, display, hive, path) in Locations)
        {
            var items = ScanLocation(kind, display, hive, path);
            foreach (var item in items) yield return item;
        }

        foreach (var item in ScanWinlogon()) yield return item;
        foreach (var item in ScanAppInit()) yield return item;
    }

    private static IEnumerable<StartupItem> ScanLocation(LocationKind kind, string display, string hive, string path)
    {
        RegistryKey? key = null;
        RegistryKey? approvedRun = null;
        RegistryKey? approvedRunOnce = null;
        try
        {
            var baseKey = hive == "HKCU" ? Registry.CurrentUser : Registry.LocalMachine;
            key = baseKey.OpenSubKey(path, writable: false);
            if (key == null) return Enumerable.Empty<StartupItem>();

            // (b/s) Task Manager disables Run items via Explorer\StartupApproved\Run[Once]
            // binaries — read them so the enabled state matches what Windows shows.
            try
            {
                int cut = path.LastIndexOf('\\');
                if (cut > 0)
                {
                    var cv = path[..cut];
                    approvedRun = baseKey.OpenSubKey(cv + @"\Explorer\StartupApproved\Run", false);
                    approvedRunOnce = baseKey.OpenSubKey(cv + @"\Explorer\StartupApproved\RunOnce", false);
                }
            }
            catch { /* optional */ }

            var results = new List<StartupItem>();
            foreach (var valueName in key.GetValueNames())
            {
                if (string.IsNullOrEmpty(valueName)) continue;
                var value = key.GetValue(valueName) as string ?? "";
                bool isDisabled = valueName.StartsWith(DisabledPrefix, StringComparison.Ordinal)
                    || ApprovedDisabled(approvedRun, valueName)
                    || ApprovedDisabled(approvedRunOnce, valueName);
                string displayName = isDisabled ? valueName.TrimStart(DisabledPrefix[0]) : valueName;
                if (string.IsNullOrEmpty(displayName)) displayName = valueName;

                // Expand %SystemRoot%, %APPDATA% etc. so downstream enrichment
                // (signature check, hash, File-Exists) sees real paths.
                try { value = Environment.ExpandEnvironmentVariables(value); } catch { }

                results.Add(new StartupItem
                {
                    Name = displayName,
                    Command = value,
                    Location = kind,
                    LocationDisplay = display,
                    IsEnabled = !isDisabled,
                    IsRegistry = true,
                    RegistryPath = $"{hive}\\{path}",
                    ValueName = valueName,
                });
            }
            return results;
        }
        catch { return Enumerable.Empty<StartupItem>(); }
        finally { key?.Dispose(); approvedRun?.Dispose(); approvedRunOnce?.Dispose(); }
    }

    /// <summary>True when StartupApproved holds a binary whose first byte marks the entry
    /// disabled (Task Manager writes 0x03; 0x00/enabling removes the value).</summary>
    private static bool ApprovedDisabled(RegistryKey? approved, string valueName)
    {
        try
        {
            if (approved?.GetValue(valueName) is byte[] b && b.Length > 0)
                return b[0] != 0;
        }
        catch { }
        return false;
    }

    private static IEnumerable<StartupItem> ScanWinlogon()
    {
        RegistryKey? key = null;
        try
        {
            key = Registry.LocalMachine.OpenSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\Winlogon", false);
            if (key == null) return Enumerable.Empty<StartupItem>();
            var results = new List<StartupItem>();

            var ui = key.GetValue("Userinit") as string;
            if (!string.IsNullOrEmpty(ui))
            {
                try { ui = Environment.ExpandEnvironmentVariables(ui); } catch { }
                results.Add(new StartupItem { Name = "Userinit", Command = ui, Location = LocationKind.RegistryWinlogonUserinit, LocationDisplay = "[REG] Winlogon - Userinit", IsEnabled = true, IsRegistry = true, RegistryPath = @"HKLM\Software\Microsoft\Windows NT\CurrentVersion\Winlogon", ValueName = "Userinit" });
            }

            var shell = key.GetValue("Shell") as string;
            if (!string.IsNullOrEmpty(shell) && !string.Equals(shell.Trim(), "explorer.exe", StringComparison.OrdinalIgnoreCase))
            {
                try { shell = Environment.ExpandEnvironmentVariables(shell); } catch { }
                results.Add(new StartupItem { Name = "Shell", Command = shell, Location = LocationKind.RegistryWinlogonShell, LocationDisplay = "[REG] Winlogon - Shell", IsEnabled = true, IsRegistry = true, RegistryPath = @"HKLM\Software\Microsoft\Windows NT\CurrentVersion\Winlogon", ValueName = "Shell" });
            }

            return results;
        }
        catch { return Enumerable.Empty<StartupItem>(); }
        finally { key?.Dispose(); }
    }

    private static IEnumerable<StartupItem> ScanAppInit()
    {
        RegistryKey? key = null;
        try
        {
            key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Windows", false);
            if (key == null) return Enumerable.Empty<StartupItem>();
            var val = key.GetValue("AppInit_DLLs") as string;
            if (string.IsNullOrEmpty(val)) return Enumerable.Empty<StartupItem>();
            try { val = Environment.ExpandEnvironmentVariables(val); } catch { }

            return new[] { new StartupItem { Name = "AppInit_DLLs", Command = val, Location = LocationKind.RegistryAppInitDlls, LocationDisplay = "[REG] AppInit_DLLs", IsEnabled = true, IsRegistry = true, RegistryPath = @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Windows", ValueName = "AppInit_DLLs" } };
        }
        catch { return Enumerable.Empty<StartupItem>(); }
        finally { key?.Dispose(); }
    }
}
