using HectorBravo.StartupGuardian.Models;
using HectorBravo.StartupGuardian.Providers;

namespace HectorBravo.StartupGuardian.Forms;

public sealed partial class MainForm
{
    private ContextMenuStrip BuildRowMenu(string tabKey)
    {
        var m = new ContextMenuStrip();
        var miEdit = m.Items.Add("Edit", null, (_, _) => EditSelected());
        var miEnable = m.Items.Add("Enable", null, (_, _) => ToggleSelected(true));
        var miDisable = m.Items.Add("Disable", null, (_, _) => ToggleSelected(false));
        var miRun = m.Items.Add("Run", null, (_, _) => RunSelected());
        var miVt = m.Items.Add("Check on VirusTotal", null, async (_, _) => await CheckVirusTotalRowAsync(ActiveView.SelectedItem!));
        m.Items.Add("-");
        var miJumpImage = m.Items.Add("Jump to image", null, (_, _) => JumpToImage(ActiveView.SelectedItem));
        var miGoogle = m.Items.Add("Search image on Google", null, (_, _) => SearchImageOnGoogle(ActiveView.SelectedItem));
        // (h) copy the exact cell under the right-click to the clipboard.
        var miCopy = m.Items.Add("Copy cell value", null, (_, _) =>
        {
            var v = ActiveView.LastRightClickCellValue;
            if (!string.IsNullOrEmpty(v)) try { Clipboard.SetText(v); } catch { }
        });
        // (i) jump to the item's registry entry (or a service's Services key).
        var miReg = m.Items.Add("Open in Registry Editor", null, (_, _) => OpenInRegedit(ActiveView.SelectedItem));
        if (tabKey == "services")
        {
            // (p) pserv-style service control.
            m.Items.Add("-");
            m.Items.Add("Start the service", null, (_, _) => ServiceAction(ActiveView.SelectedItem, (sp, it) => sp.Start(it), "Start"));
            m.Items.Add("Stop the service", null, (_, _) => ServiceAction(ActiveView.SelectedItem, (sp, it) => sp.Stop(it), "Stop"));
            m.Items.Add("Restart the service", null, (_, _) => ServiceAction(ActiveView.SelectedItem, (sp, it) => sp.Restart(it), "Restart"));
            m.Items.Add("Pause the service", null, (_, _) => ServiceAction(ActiveView.SelectedItem, (sp, it) => sp.Pause(it), "Pause"));
            m.Items.Add("Continue the service", null, (_, _) => ServiceAction(ActiveView.SelectedItem, (sp, it) => sp.Continue(it), "Continue"));
            m.Items.Add("-");
            foreach (var (label, kind) in new[] { ("Startup: Automatic", "auto"), ("Startup: Manual", "manual"), ("Startup: Disabled", "disabled") })
            {
                var k = kind;
                m.Items.Add(label, null, (_, _) => ServiceAction(ActiveView.SelectedItem, (sp, it) => sp.SetStartType(it, k), "Startup type"));
            }
            m.Items.Add("-");
            m.Items.Add("Explorer: installation path", null, (_, _) => JumpToImage(ActiveView.SelectedItem));
            m.Items.Add("CMD: installation path", null, (_, _) => CmdInInstallPath(ActiveView.SelectedItem));
            m.Items.Add("Properties", null, (_, _) => ShowServiceProperties(ActiveView.SelectedItem));
        }
        ToolStripMenuItem? miJumpTask = null;
        ToolStripMenuItem? miWhitelist = null;
        if (tabKey == "tasks")
        {
            m.Items.Add("-");
            miJumpTask = (ToolStripMenuItem)m.Items.Add("Jump to entry in Task Scheduler", null,
                (_, _) => JumpToTaskInScheduler(ActiveView.SelectedItem));
        }
        if (tabKey is "tasks" or "services") // task j: whitelist/un-whitelist from the menu
        {
            miWhitelist = (ToolStripMenuItem)m.Items.Add("Whitelist", null, (_, _) => ToggleWhitelist(ActiveView.SelectedItem));
        }
        m.Items.Add("Delete", null, (_, _) => DeleteSelected());
        m.Opening += (_, _) =>
        {
            var it = ActiveView.SelectedItem;
            miEdit.Enabled = it != null && it.IsRegistry;
            // Task k: you can only enable a disabled item and disable an enabled one.
            miEnable.Enabled = it != null && !it.IsEnabled;
            miDisable.Enabled = it != null && it.IsEnabled;
            miRun.Enabled = it != null && !it.FileNotFound && !string.IsNullOrEmpty(it.ImagePath);
            miVt.Enabled = it != null && it.Kind != PublisherKind.FileNotFound && !string.IsNullOrEmpty(it.FileHash);
            // Task (j): enabled for tasks only when the image file actually exists.
            miJumpImage.Enabled = it != null && !string.IsNullOrEmpty(it.ImagePath)
                && (!it.IsTask || File.Exists(it.ImagePath));
            miGoogle.Enabled = it != null;
            miCopy.Enabled = !string.IsNullOrEmpty(ActiveView.LastRightClickCellValue);
            miReg.Enabled = it != null && (it.IsRegistry || (it.IsService && it.ServiceName != null));
            if (miJumpTask != null)
                miJumpTask.Enabled = it != null && it.IsTask && !string.IsNullOrEmpty(it.TaskPath);
            if (miWhitelist != null)
            {
                miWhitelist.Enabled = it != null;
                miWhitelist.Text = it != null && it.Whitelisted ? "Un-whitelist" : "Whitelist";
            }
        };
        return m;
    }

    /// <summary>(p) Run a service control (Start/Stop/Restart/…) off the UI thread,
    /// surface sc.exe errors, then refresh the services tab.</summary>
    private void ServiceAction(StartupItem? it, Action<ServiceProvider, StartupItem> act, string label)
    {
        if (it == null || !it.IsService) return;
        var sp = _providers.OfType<ServiceProvider>().First();
        Task.Run(() =>
        {
            try { act(sp, it); }
            catch (Exception ex)
            {
                try { BeginInvoke(() => MessageBox.Show(ex.Message, label, MessageBoxButtons.OK, MessageBoxIcon.Warning)); } catch { }
            }
            try { BeginInvoke(() => { _monitor.UpdateBaseline(); _loadedAsync.Add("services"); LoadTabAsync(_servicesView); }); } catch { }
        });
    }

    /// <summary>(i) Open regedit with the item's key selected. Services jump to their
    /// HKLM\SYSTEM\CurrentControlSet\Services\<name> key.</summary>
    private void OpenInRegedit(StartupItem? item)
    {
        if (item == null) return;
        var key = item.IsService && item.ServiceName != null
            ? @"HKLM\SYSTEM\CurrentControlSet\Services\" + item.ServiceName
            : item.RegistryPath;
        if (string.IsNullOrEmpty(key)) return;
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                "regedit.exe", "/select \"" + key + "\"") { UseShellExecute = true });
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Registry Editor", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    /// <summary>(p) cmd.exe starting in the service image's folder.</summary>
    private void CmdInInstallPath(StartupItem? item)
    {
        if (item == null || string.IsNullOrEmpty(item.ImagePath)) return;
        var dir = Path.GetDirectoryName(item.ImagePath);
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
        {
            MessageBox.Show("Installation path does not exist:\n" + item.ImagePath, "CMD", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", "/k cd /d \"" + dir + "\"") { UseShellExecute = true, WorkingDirectory = dir }); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "CMD", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    /// <summary>(p) pserv-style service editor; reloads the tab after changes.</summary>
    private void ShowServiceProperties(StartupItem? item)
    {
        if (item == null || !item.IsService) return;
        using var dlg = new ServicePropertiesDialog(item);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _monitor.UpdateBaseline();
            _loadedAsync.Add("services");
            LoadTabAsync(_servicesView);
        }
    }

    /// <summary>Toggle whitelist state for a task/service: whitelisted items never
    /// raise change alerts and show as whitelisted in the Whitelist column (task j).</summary>
    private void ToggleWhitelist(StartupItem? item)
    {
        if (item == null) return;
        if (!_state.Whitelisted.Remove(item.Key))
            _state.Whitelisted[item.Key] = DateTime.Now.ToString("o");
        item.Whitelisted = !_state.Whitelisted.ContainsKey(item.Key);
        _state.Save();
        ActiveView.Populate();
    }

    /// <summary>Task (l): Google-search the image file name (falls back to the entry title).</summary>
    private void SearchImageOnGoogle(StartupItem? item)
    {
        if (item == null) return;
        var query = !string.IsNullOrEmpty(item.ImagePath) ? Path.GetFileName(item.ImagePath) : item.Name;
        if (string.IsNullOrEmpty(query)) return;
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                "https://www.google.com/search?q=" + Uri.EscapeDataString(query))
            { UseShellExecute = true });
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Search image on Google", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    /// <summary>Task (k): select the task's XML file under %SystemRoot%\System32\Tasks\ in
    /// Explorer; fall back to opening taskschd.msc when the file is missing.</summary>
    private void JumpToTaskInScheduler(StartupItem? item)
    {
        if (item == null || string.IsNullOrEmpty(item.TaskPath)) return;
        try
        {
            var windowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            var rel = item.TaskPath.TrimStart('\\');
            var file = Path.Combine(windowsDir, "System32", "Tasks", rel);
            if (File.Exists(file))
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                    "explorer.exe", $"/select,\"{file}\"") { UseShellExecute = true });
            else
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                    "taskschd.msc") { UseShellExecute = true });
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Jump to entry in Task Scheduler", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    private IStartupProvider? GetProvider(StartupItem item)
    {
        if (item.IsRegistry) return _providers.OfType<RegistryProvider>().FirstOrDefault();
        if (item.IsFolder) return _providers.OfType<StartupFolderProvider>().FirstOrDefault();
        if (item.IsTask) return _providers.OfType<ScheduledTaskProvider>().FirstOrDefault();
        if (item.IsService) return _providers.OfType<ServiceProvider>().FirstOrDefault();
        return null;
    }

    private void ToggleSelected(bool enable)
    {
        var item = ActiveView.SelectedItem;
        if (item != null) ToggleItem(item, enable);
    }

    /// <summary>Enable/disable one specific item (also used by TabView's
    /// StatusToggleRequested checkbox-cell event).</summary>
    private void ToggleItem(StartupItem item, bool enable)
    {
        if (item == null) return;
        var provider = GetProvider(item);
        if (provider == null) return;
        try
        {
            if (enable) provider.Enable(item); else provider.Disable(item);
            // Task l: update the row IN PLACE immediately instead of waiting for a
            // full rescan cycle — the checkbox/menu takes effect instantly.
            item.IsEnabled = enable;
            _monitor.UpdateBaseline();
            ActiveView.Populate();
            UpdateStatus();
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    private void DeleteSelected()
    {
        var item = ActiveView.SelectedItem;
        if (item == null) return;
        var r = MessageBox.Show($"Delete '{item.Name}' from {item.LocationDisplay}?", "Delete",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (r != DialogResult.Yes) return;
        var provider = GetProvider(item);
        if (provider == null) return;
        try
        {
            provider.Delete(item);
            _state.Baseline.Remove(item.Key);
            _monitor.UpdateBaseline();
            RefreshItems();
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    private void RunSelected()
    {
        var item = ActiveView.SelectedItem;
        if (item == null) return;
        try
        {
            var file = !string.IsNullOrEmpty(item.ImagePath) && !item.FileNotFound ? item.ImagePath : item.Command;
            var args = item.ImagePath == null ? "" : item.Arguments;
            var workDir = System.IO.Path.GetDirectoryName(item.ImagePath) ?? "";
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = file,
                Arguments = args,
                UseShellExecute = true,
                WorkingDirectory = workDir,
            };
            System.Diagnostics.Process.Start(psi);
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Run", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
}