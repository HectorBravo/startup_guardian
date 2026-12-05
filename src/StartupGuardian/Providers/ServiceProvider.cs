using HectorBravo.StartupGuardian.Helpers;
using HectorBravo.StartupGuardian.Models;
using Microsoft.Win32;

namespace HectorBravo.StartupGuardian.Providers;

/// <summary>
/// Handles Windows services (startup persistence vector). Enumerated straight from
/// HKLM\SYSTEM\CurrentControlSet\Services — no System.ServiceProcess dependency,
/// which proved unreliable to resolve from published folders.
/// </summary>
public sealed class ServiceProvider : IStartupProvider
{
    private const string ServicesKey = @"SYSTEM\CurrentControlSet\Services";

    public IEnumerable<StartupItem> Scan()
    {
        var results = new List<StartupItem>();
        RegistryKey? root = null;
        try { root = Registry.LocalMachine.OpenSubKey(ServicesKey, writable: false); }
        catch { return results; }
        if (root == null) return results;

        string[] names;
        try { names = root.GetSubKeyNames(); }
        catch { names = Array.Empty<string>(); }

        foreach (var name in names)
        {
            RegistryKey? key = null;
            try
            {
                key = root.OpenSubKey(name, writable: false);
                if (key == null) continue;

                // Start: 0=boot, 1=system, 2=automatic, 3=manual, 4=disabled.
                int start = key.GetValue("Start") is int s ? s : 3;
                bool delayed = key.GetValue("DelayedAutoStart") is int d && d != 0;
                string mode = start switch
                {
                    0 => "Boot Start",
                    1 => "System Start",
                    2 => delayed ? "Automatic Delayed Start" : "Automatic",
                    4 => "Disabled",
                    _ => "Manual",
                };

                var imagePath = key.GetValue("ImagePath") as string ?? "";
                var description = MuiHelper.Resolve(key.GetValue("Description") as string ?? "");
                var displayName = (key.GetValue("DisplayName") as string) ?? name;
                if (string.IsNullOrEmpty(displayName)) displayName = name;

                // Expand %SystemRoot%, %ProgramFiles% etc. BEFORE any downstream
                // signature check, hash computation or File-Exists check.
                if (!string.IsNullOrEmpty(imagePath))
                {
                    try { imagePath = Environment.ExpandEnvironmentVariables(imagePath); }
                    catch { /* keep raw value */ }
                }

                bool enabled = start is 0 or 1 or 2;

                results.Add(new StartupItem
                {
                    Name = displayName,
                    Command = imagePath,          // image path drives enrichment (publisher/icon/hash)
                    Description = description,
                    StartMode = mode,
                    Location = LocationKind.Service,
                    LocationDisplay = $"Service ({mode})",
                    Category = ItemCategory.Services,
                    IsEnabled = enabled,
                    IsService = true,
                    ServiceName = name,
                    OriginalServiceStartType = mode,
                });
            }
            catch { /* skip this service; keep scanning the rest */ }
            finally { key?.Dispose(); }
        }
        try { root.Dispose(); } catch { }
        return results;
    }

    public void Disable(StartupItem item)
    {
        if (!item.IsService || item.ServiceName == null) return;
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("sc.exe", $"config \"{item.ServiceName}\" start=manual")
            { UseShellExecute = false, CreateNoWindow = true })?.WaitForExit(5000);
        }
        catch { }
    }

    public void Enable(StartupItem item)
    {
        if (!item.IsService || item.ServiceName == null) return;
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("sc.exe", $"config \"{item.ServiceName}\" start=auto")
            { UseShellExecute = false, CreateNoWindow = true })?.WaitForExit(5000);
        }
        catch { }
    }

    public void Delete(StartupItem item)
    {
        if (!item.IsService || item.ServiceName == null) return;
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("sc.exe", $"delete \"{item.ServiceName}\"")
            { UseShellExecute = false, CreateNoWindow = true })?.WaitForExit(5000);
        }
        catch { }
    }

    public void Add(string name, string command, string comment, LocationKind location)
        => throw new NotImplementedException("Adding services from GUI not supported.");
}
