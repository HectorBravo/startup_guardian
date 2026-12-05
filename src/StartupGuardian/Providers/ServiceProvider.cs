using HectorBravo.StartupGuardian.Models;
using Microsoft.Win32;
using System.ServiceProcess;

namespace HectorBravo.StartupGuardian.Providers;

/// <summary>Handles Windows services set to Auto start (startup persistence vector).</summary>
public sealed class ServiceProvider : IStartupProvider
{
    public IEnumerable<StartupItem> Scan()
    {
        var results = new List<StartupItem>();
        try
        {
            foreach (var svc in ServiceController.GetServices())
            {
                var (imagePath, description) = GetServiceDetails(svc.ServiceName);
                var mode = StartModeDisplay(svc.StartType);
                // A service is treated as "enabled" when it is configured to start
                // automatically (Automatic / Automatic (Delayed) / Boot / System).
                bool enabled = svc.StartType is ServiceStartMode.Automatic or ServiceStartMode.Boot
                    or ServiceStartMode.System;

                results.Add(new StartupItem
                {
                    Name = svc.DisplayName,
                    Command = imagePath,          // image path drives enrichment (publisher/icon/hash)
                    Description = description ?? "",
                    Location = LocationKind.Service,
                    LocationDisplay = $"Service ({mode})",
                    Category = ItemCategory.Services,
                    IsEnabled = enabled,
                    IsService = true,
                    ServiceName = svc.ServiceName,
                    OriginalServiceStartType = mode,
                });
            }
        }
        catch { }
        return results;
    }

    private static string StartModeDisplay(ServiceStartMode m) => m switch
    {
        ServiceStartMode.Automatic => "Auto",
        ServiceStartMode.Manual => "Manual",
        ServiceStartMode.Disabled => "Disabled",
        ServiceStartMode.Boot => "Boot",
        ServiceStartMode.System => "System",
        _ => "Unknown",
    };

    /// <summary>Read the service's ImagePath + Description from its registry key.</summary>
    private static (string ImagePath, string? Description) GetServiceDetails(string serviceName)
    {
        RegistryKey? key = null;
        try
        {
            key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{serviceName}", writable: false);
            if (key == null) return ($"[Service: {serviceName}]", null);
            var imagePath = key.GetValue("ImagePath") as string ?? $"[Service: {serviceName}]";
            var description = key.GetValue("Description") as string;
            return (imagePath, description);
        }
        catch { return ($"[Service: {serviceName}]", null); }
        finally { key?.Dispose(); }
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
