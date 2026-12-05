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