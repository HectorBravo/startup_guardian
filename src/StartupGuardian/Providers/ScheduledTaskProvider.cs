using HectorBravo.StartupGuardian.Helpers;
using HectorBravo.StartupGuardian.Models;
using System.Diagnostics;
using System.Xml;

namespace HectorBravo.StartupGuardian.Providers;

/// <summary>Handles scheduled tasks using schtasks CLI (no COM - avoids native crashes).</summary>
public sealed class ScheduledTaskProvider : IStartupProvider
{
    public IEnumerable<StartupItem> Scan()
    {
        var results = new List<StartupItem>();
        try
        {
            var psi = new ProcessStartInfo("schtasks.exe", "/query /xml")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using var proc = Process.Start(psi);
            if (proc == null) return results;

            var output = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit(15000);

            if (proc.ExitCode != 0 || string.IsNullOrEmpty(output)) return results;

            // schtasks /query /xml emits one <?xml?> declaration per task inside a single
            // <Tasks> wrapper, which is not valid XML. Strip every XML prolog so the
            // remaining <Tasks>root</Tasks> parses as one document.
            output = System.Text.RegularExpressions.Regex.Replace(output, "<\\?xml[^>]*\\?>", "");

            var doc = new XmlDocument();
            doc.LoadXml(output);
            var nsmgr = new XmlNamespaceManager(doc.NameTable);
            nsmgr.AddNamespace("t", "http://schemas.microsoft.com/windows/2004/02/mit/task");

            foreach (XmlNode taskNode in doc.SelectNodes("//t:Task", nsmgr)!)
            {
                try
                {
                    var taskName = taskNode.SelectSingleNode("t:RegistrationInfo/t:URI", nsmgr)?.InnerText ?? "";
                    if (string.IsNullOrEmpty(taskName)) continue;

                    var taskDesc = MuiHelper.Resolve(taskNode.SelectSingleNode("t:RegistrationInfo/t:Description", nsmgr)?.InnerText ?? "");

                    // Get action
                    var actions = taskNode.SelectNodes("t:Actions/*", nsmgr);
                    string command = "";
                    string imagePath = "";
                    if (actions != null && actions.Count > 0)
                    {
                        var exec = actions[0];
                        var prog = exec.SelectSingleNode("t:Command", nsmgr)?.InnerText ?? "";
                        var args = exec.SelectSingleNode("t:Arguments", nsmgr)?.InnerText ?? "";

                        // Strip surrounding quotes from the program path, then expand
                        // %SystemRoot%, %ProgramFiles% etc. BEFORE enrichment runs any
                        // signature check, hash computation or File-Exists check.
                        prog = prog.Trim();
                        if (prog.StartsWith('"'))
                        {
                            int end = prog.IndexOf('"', 1);
                            prog = end > 0 ? prog[1..end].Trim() : prog.Trim('"').Trim();
                        }
                        try { prog = Environment.ExpandEnvironmentVariables(prog); } catch { }
                        try { args = Environment.ExpandEnvironmentVariables(args); } catch { }
                        imagePath = prog;

                        command = !string.IsNullOrEmpty(args) ? $"\"{prog}\" {args}" : $"\"{prog}\"";
                    }

                    // Check enabled state
                    var stateNode = taskNode.SelectSingleNode("t:Settings/t:Enabled", nsmgr);
                    bool enabled = stateNode == null || stateNode.InnerText.Equals("true", StringComparison.OrdinalIgnoreCase);

                    // Execution history (present when the task persists history).
                    var lastRun = taskNode.SelectSingleNode("t:Settings/t:ExecutionHistory/t:LastRunTime", nsmgr)?.InnerText ?? "";
                    var lastRes = taskNode.SelectSingleNode("t:Settings/t:ExecutionHistory/t:LastTaskResult", nsmgr)?.InnerText ?? "";

                    results.Add(new StartupItem
                    {
                        Name = Path.GetFileName(taskName),
                        Command = command,
                        // Always publish the expanded, quote-stripped image path so the
                        // UI's Jump-to-image / Run menu items enable even before (or
                        // without) enrichment.
                        ImagePath = imagePath,
                        Description = taskDesc,
                        Location = LocationKind.ScheduledTask,
                        LocationDisplay = "Scheduled Task",
                        Category = ItemCategory.Tasks,
                        IsEnabled = enabled,
                        IsTask = true,
                        TaskPath = taskName,
                        LastTaskRun = lastRun,
                        LastTaskResult = lastRes,
                    });
                }
                catch { }
            }
        }
        catch { }
        return results;
    }

    public void Disable(StartupItem item)
    {
        if (!item.IsTask || item.TaskPath == null) return;
        try
        {
            var psi = new ProcessStartInfo("schtasks.exe", $"/change /tn \"{item.TaskPath}\" /disable")
            { UseShellExecute = false, CreateNoWindow = true };
            Process.Start(psi)?.WaitForExit(5000);
        }
        catch { }
    }

    public void Enable(StartupItem item)
    {
        if (!item.IsTask || item.TaskPath == null) return;
        try
        {
            var psi = new ProcessStartInfo("schtasks.exe", $"/change /tn \"{item.TaskPath}\" /enable")
            { UseShellExecute = false, CreateNoWindow = true };
            Process.Start(psi)?.WaitForExit(5000);
        }
        catch { }
    }

    public void Delete(StartupItem item)
    {
        if (!item.IsTask || item.TaskPath == null) return;
        try
        {
            var psi = new ProcessStartInfo("schtasks.exe", $"/delete /tn \"{item.TaskPath}\" /f")
            { UseShellExecute = false, CreateNoWindow = true };
            Process.Start(psi)?.WaitForExit(5000);
        }
        catch { }
    }

    public void Add(string name, string command, string comment, LocationKind location)
        => throw new NotImplementedException("Adding scheduled tasks from GUI not supported yet.");
}

