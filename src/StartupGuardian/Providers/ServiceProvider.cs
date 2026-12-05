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
                // DisplayName is often a MUI resource reference ("@oem32.inf,%devdesc%,…"):
                // resolve it first, then expand %vars%, exactly like pserv shows it.
                var displayName = key.GetValue("DisplayName") as string ?? name;
                if (string.IsNullOrEmpty(displayName)) displayName = name;
                else
                {
                    try
                    {
                        displayName = MuiHelper.Resolve(displayName!);
                        displayName = Environment.ExpandEnvironmentVariables(displayName!);
                    }
                    catch { }
                    if (string.IsNullOrEmpty(displayName)) displayName = name;
                }

                // (o) Log-on account.
                var objectName = key.GetValue("ObjectName") as string;
                var logOn = NormalizeLogOn(objectName);

                // Expand %SystemRoot%, %ProgramFiles% etc. AND resolve the driver-style
                // forms services actually store (\??\..., \SystemRoot\..., relative paths)
                // BEFORE any downstream signature check, hash or File-Exists check (m).
                imagePath = NormalizeServiceImagePath(imagePath);

                bool enabled = start is 0 or 1 or 2;

                results.Add(new StartupItem
                {
                    Name = displayName,
                    Command = imagePath,          // image path drives enrichment (publisher/icon/hash)
                    Description = description,
                    StartMode = mode,
                    LogOnUser = logOn,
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

    // ---- (m) Image-path resolution ----
    // Services store images in forms that need Windows-style resolution before any
    // existence check: "\??\C:\..." (native device path), "\SystemRoot\system32\drivers\
    // x.sys" (no drive letter), and windir-relative paths like "system32\...\x.dll".

    internal static string NormalizeServiceImagePath(string p)
    {
        if (string.IsNullOrEmpty(p)) return p;
        p = p.Trim();

        // Quoted image path: drop the quotes, keep the args behind them.
        if (p.StartsWith("\""))
        {
            int end = p.IndexOf('"', 1);
            if (end > 1) p = p[1..end] + p[(end + 1)..];
        }

        var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if (p.StartsWith(@"\??\", StringComparison.OrdinalIgnoreCase)) p = p[4..];
        else if (p.StartsWith(@"\SystemRoot\", StringComparison.OrdinalIgnoreCase)) p = win + "\\" + p[12..];
        else if (p.StartsWith(@"\Windows\", StringComparison.OrdinalIgnoreCase)) p = win + p[8..];
        try { p = Environment.ExpandEnvironmentVariables(p); } catch { }

        if (!Path.IsPathRooted(p))
        {
            // Bare or windir-relative image, usually followed by arguments:
            //   "svchost.exe -k netsvcs -p", "system32\drivers\x.sys".
            // Resolve the IMAGE token (up to the first space) against the standard
            // system dirs — exactly how the service controller does it (m).
            string head = p, tail = "";
            int sp = p.IndexOfAny(new[] { ' ', '\t' });
            if (sp > 0) { head = p[..sp]; tail = p[sp..]; }
            string[] bases =
            {
                win,
                Path.Combine(win, "system32"),
                Path.Combine(win, "SysWOW64"),
            };
            foreach (var b in bases)
            {
                try
                {
                    var cand = Path.Combine(b, head.TrimStart('\\'));
                    if (File.Exists(cand)) { p = cand + tail; break; }
                }
                catch { }
            }
        }
        return p;
    }

    private static string NormalizeLogOn(string? objectName)
    {
        if (string.IsNullOrWhiteSpace(objectName)) return "LocalSystem";
        var o = objectName.Trim();
        if (o.Equals("LocalSystem", StringComparison.OrdinalIgnoreCase)) return "LocalSystem";
        if (o.Equals(@".\", StringComparison.Ordinal) || o.Equals(".", StringComparison.Ordinal)) return "Interactive user";
        if (o.StartsWith(@"NT AUTHORITY\", StringComparison.OrdinalIgnoreCase)) return o[13..];
        return o;
    }

    // ---- (p) pserv-style control (sc.exe; elevation surfaces as an error message) ----

    private static int RunSc(string args)
    {
        try
        {
            using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("sc.exe", args)
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true });
            if (p == null) return -1;
            p.WaitForExit(15000);
            return p.HasExited ? p.ExitCode : -1;
        }
        catch { return -1; }
    }

    private static string ScName(StartupItem item) => "\"" + (item.ServiceName ?? "") + "\"";

    public void Start(StartupItem item)
    {
        if (!item.IsService) return;
        var rc = RunSc($"start {ScName(item)}");
        if (rc != 0 && rc != 1056 /* already running */) throw new Exception($"sc start failed (exit {rc}). The service may require elevation or cannot accept start requests.");
    }

    public void Stop(StartupItem item)
    {
        if (!item.IsService) return;
        var rc = RunSc($"stop {ScName(item)}");
        if (rc != 0 && rc != 1062 /* already stopped */) throw new Exception($"sc stop failed (exit {rc}). The service may require elevation.");
    }

    public void Restart(StartupItem item)
    {
        if (!item.IsService) return;
        var name = ScName(item);
        // Wait until STOPPED (max ~10 s), then start.
        for (int i = 0; i < 20; i++)
        {
            var rc = RunSc($"stop {name}");
            if (rc == 1062) break; // already stopped
            System.Threading.Thread.Sleep(500);
            if (QueryState(item) != "RUNNING") break;
        }
        var startRc = RunSc($"start {name}");
        if (startRc != 0 && startRc != 1056) throw new Exception($"restart: sc start failed (exit {startRc}).");
    }

    public void Pause(StartupItem item)
    {
        if (!item.IsService) return;
        var rc = RunSc($"pause {ScName(item)}");
        if (rc != 0) throw new Exception($"sc pause failed (exit {rc}). This service may not support pause.");
    }

    public void Continue(StartupItem item)
    {
        if (!item.IsService) return;
        var rc = RunSc($"continue {ScName(item)}");
        if (rc != 0) throw new Exception($"sc continue failed (exit {rc}). This service may not support continue.");
    }

    public void SetStartType(StartupItem item, string kind)
    {
        if (!item.IsService) return;
        var sc = kind switch
        {
            "boot" => "boot", "system" => "system", "auto" => "auto", "manual" => "demand", "disabled" => "disabled",
            _ => throw new ArgumentException("Invalid start type"),
        };
        var rc = RunSc($"config {ScName(item)} start={sc}");
        if (rc != 0) throw new Exception($"sc config failed (exit {rc}). Changing a service's startup type requires administrator rights.");
    }

    /// <summary>Current state via sc query ("RUNNING","STOPPED",...); "" on failure.</summary>
    public string QueryState(StartupItem item)
    {
        if (!item.IsService) return "";
        try
        {
            using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("sc.exe", $"query {ScName(item)}")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true });
            if (p == null) return "";
            var outp = p.StandardOutput.ReadToEnd();
            p.WaitForExit(8000);
            foreach (var line in outp.Split('\n'))
            {
                var t = line.Trim();
                if (t.StartsWith("STATE", StringComparison.OrdinalIgnoreCase))
                {
                    // "STATE : 4  RUNNING"
                    var parts = t.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 3) return parts[^1];
                }
            }
        }
        catch { }
        return "";
    }
}
