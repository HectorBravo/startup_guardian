using HectorBravo.StartupGuardian.Models;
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
                // Only report Auto-start services (they run at boot)
                if (svc.StartType == ServiceStartMode.Automatic)
                {
                    results.Add(new StartupItem
                    {
                        Name = svc.DisplayName,
                        Command = $"[Service: {svc.ServiceName}]",
                        Location = LocationKind.Service,
                        LocationDisplay = "Service (Auto)",
                        IsEnabled = svc.StartType == ServiceStartMode.Automatic,
                        IsService = true,
                        ServiceName = svc.ServiceName,
                        OriginalServiceStartType = "Auto",
                    });
                }
            }
        }
        catch { }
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
