using HectorBravo.StartupGuardian.Models;
using Microsoft.Win32;

namespace HectorBravo.StartupGuardian.Providers;

public sealed partial class RegistryProvider
{
    public void Disable(StartupItem item)
    {
        if (!item.IsRegistry || item.RegistryPath == null || item.ValueName == null) return;
        var (hive, path) = ParseRegPath(item.RegistryPath);
        using var key = hive.OpenSubKey(path, writable: true) ?? throw new InvalidOperationException("Key not writable");

        if (item.ValueName.StartsWith(DisabledPrefix, StringComparison.Ordinal))
            return;

        var origValue = key.GetValue(item.ValueName);
        var newValueName = DisabledPrefix + item.ValueName;
        key.SetValue(newValueName, origValue, RegistryValueKind.String);
        key.DeleteValue(item.ValueName, throwOnMissingValue: false);
        item.IsEnabled = false;
        item.ValueName = newValueName;
    }

    public void Enable(StartupItem item)
    {
        if (!item.IsRegistry || item.RegistryPath == null || item.ValueName == null) return;
        var (hive, path) = ParseRegPath(item.RegistryPath);
        using var key = hive.OpenSubKey(path, writable: true) ?? throw new InvalidOperationException("Key not writable");

        if (!item.ValueName.StartsWith(DisabledPrefix, StringComparison.Ordinal))
            return;

        var origValue = key.GetValue(item.ValueName);
        var origName = item.ValueName.Substring(DisabledPrefix.Length);
        key.SetValue(origName, origValue, RegistryValueKind.String);
        key.DeleteValue(item.ValueName, throwOnMissingValue: false);
        item.IsEnabled = true;
        item.ValueName = origName;
    }

    public void Delete(StartupItem item)
    {
        if (!item.IsRegistry || item.RegistryPath == null || item.ValueName == null) return;
        var (hive, path) = ParseRegPath(item.RegistryPath);
        using var key = hive.OpenSubKey(path, writable: true);
        key?.DeleteValue(item.ValueName, throwOnMissingValue: false);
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
