using HectorBravo.StartupGuardian.Models;
using Microsoft.Win32;

namespace HectorBravo.StartupGuardian.Providers;

public sealed partial class RegistryProvider
{
    /// <summary>StartupApproved sub-key for a Run/RunOnce location, or null for locations
    /// (Winlogon/AppInit) that have no Task Manager state and keep the "!" convention.</summary>
    private static string? ApprovedSub(LocationKind kind) => kind switch
    {
        LocationKind.RegistryUserRun or LocationKind.RegistryMachineRun => @"Explorer\StartupApproved\Run",
        LocationKind.RegistryUserRunOnce or LocationKind.RegistryMachineRunOnce or LocationKind.RegistryMachineRunOnce32 => @"Explorer\StartupApproved\RunOnce",
        _ => null,
    };

    public void Disable(StartupItem item)
    {
        if (!item.IsRegistry || item.RegistryPath == null || item.ValueName == null) return;
        var (hive, path) = ParseRegPath(item.RegistryPath);
        using var key = hive.OpenSubKey(path, writable: true) ?? throw new InvalidOperationException("Key not writable");

        var sub = ApprovedSub(item.Location);
        if (sub == null)
        {
            // No Task Manager state for Winlogon/AppInit — legacy "!" rename.
            if (item.ValueName.StartsWith(DisabledPrefix, StringComparison.Ordinal)) return;
            var origValue = key.GetValue(item.ValueName);
            var newValueName = DisabledPrefix + item.ValueName;
            key.SetValue(newValueName, origValue, RegistryValueKind.String);
            key.DeleteValue(item.ValueName, throwOnMissingValue: false);
            item.IsEnabled = false;
            item.ValueName = newValueName;
            return;
        }

        // (b/s) Task-Manager-compatible disable: keep the clean value name and mark it
        // disabled via the StartupApproved binary (first byte 0x03).
        var name = item.ValueName.TrimStart(DisabledPrefix[0]);
        if (item.ValueName != name)
        {
            var v = key.GetValue(item.ValueName);
            key.SetValue(name, v, RegistryValueKind.String);
            key.DeleteValue(item.ValueName, throwOnMissingValue: false);
        }
        WriteApproved(hive, path, sub, name, disabled: true);
        item.IsEnabled = false;
        item.ValueName = name;
    }

    public void Enable(StartupItem item)
    {
        if (!item.IsRegistry || item.RegistryPath == null || item.ValueName == null) return;
        var (hive, path) = ParseRegPath(item.RegistryPath);
        using var key = hive.OpenSubKey(path, writable: true) ?? throw new InvalidOperationException("Key not writable");

        var sub = ApprovedSub(item.Location);
        if (sub == null)
        {
            if (!item.ValueName.StartsWith(DisabledPrefix, StringComparison.Ordinal)) return;
            var origValue = key.GetValue(item.ValueName);
            var origName = item.ValueName.Substring(DisabledPrefix.Length);
            key.SetValue(origName, origValue, RegistryValueKind.String);
            key.DeleteValue(item.ValueName, throwOnMissingValue: false);
            item.IsEnabled = true;
            item.ValueName = origName;
            return;
        }

        var name = item.ValueName.TrimStart(DisabledPrefix[0]);
        if (item.ValueName != name)
        {
            var v = key.GetValue(item.ValueName);
            if (v != null) key.SetValue(name, v, RegistryValueKind.String);
            key.DeleteValue(item.ValueName, throwOnMissingValue: false);
        }
        WriteApproved(hive, path, sub, name, disabled: false);
        item.IsEnabled = true;
        item.ValueName = name;
    }

    /// <summary>Write/clear the StartupApproved marker Task Manager uses for startup items.</summary>
    private static void WriteApproved(RegistryKey hive, string runPath, string approvedSub, string name, bool disabled)
    {
        try
        {
            int cut = runPath.LastIndexOf('\\');
            if (cut <= 0) return;
            using var ap = hive.CreateSubKey(runPath[..cut] + @"\" + approvedSub, writable: true);
            if (ap == null) return;
            if (disabled)
                ap.SetValue(name, new byte[] { 0x03, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, RegistryValueKind.Binary);
            else
                ap.DeleteValue(name, throwOnMissingValue: false);
        }
        catch { /* HKLM needs elevation; the scan reflects whatever was written */ }
    }

    public void Delete(StartupItem item)
    {
        if (!item.IsRegistry || item.RegistryPath == null || item.ValueName == null) return;
        var (hive, path) = ParseRegPath(item.RegistryPath);
        using var key = hive.OpenSubKey(path, writable: true);
        key?.DeleteValue(item.ValueName, throwOnMissingValue: false);
        // Also clear any StartupApproved marker so it doesn't linger.
        var sub = ApprovedSub(item.Location);
        if (sub != null)
            WriteApproved(hive, path, sub, item.ValueName.TrimStart(DisabledPrefix[0]), disabled: false);
    }

    public void Add(string name, string command, string comment, LocationKind location)
    {
        var (hive, path) = location switch
        {
            LocationKind.RegistryUserRun => (Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Run"),
            LocationKind.RegistryUserRunOnce => (Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\RunOnce"),
            LocationKind.RegistryMachineRun => (Registry.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\Run"),
            LocationKind.RegistryMachineRunOnce => (Registry.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\RunOnce"),
            LocationKind.RegistryMachineRunOnce32 => (Registry.LocalMachine, @"Software\Wow6432Node\Microsoft\Windows\CurrentVersion\RunOnce"),
            _ => throw new ArgumentException($"Location {location} not supported here.")
        };

        using var key = hive.OpenSubKey(path, true) ?? hive.CreateSubKey(path, true)!;
        key.SetValue(name, command, RegistryValueKind.String);
        // A fresh entry is enabled by definition: drop any stale StartupApproved marker.
        var sub = ApprovedSub(location);
        if (sub != null) WriteApproved(hive, path, sub, name, disabled: false);
    }

    private static (RegistryKey Hive, string Path) ParseRegPath(string regPath)
    {
        var idx = regPath.IndexOf('\\');
        var hiveName = regPath[..idx];
        var subPath = regPath[(idx + 1)..];
        var hive = hiveName switch
        {
            "HKCU" => Registry.CurrentUser,
            "HKLM" => Registry.LocalMachine,
            _ => throw new ArgumentException($"Unknown hive: {hiveName}")
        };
        return (hive, subPath);
    }
}
