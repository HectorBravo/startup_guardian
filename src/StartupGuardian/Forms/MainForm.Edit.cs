using HectorBravo.StartupGuardian.Models;
using HectorBravo.StartupGuardian.Providers;

namespace HectorBravo.StartupGuardian.Forms;

public sealed partial class MainForm
{
    private void EditSelected()
    {
        var item = ActiveView.SelectedItem;
        if (item != null) EditItem(item);
    }

    private void EditItem(StartupItem item)
    {
        // (p) double-clicking a service opens the pserv-style properties editor.
        if (item.IsService) { ShowServiceProperties(item); return; }
        if (!item.IsRegistry)
        {
            MessageBox.Show("Editing is supported for registry startup entries and services.", "Edit",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        using var dlg = new AddEditDialog(item.Name, item.ImagePath, item.Arguments, item.Location);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            var provider = _providers.OfType<RegistryProvider>().First();
            provider.Delete(item); // remove old value (may be disabled-prefixed)
            var command = BuildValue(dlg.ItemCommand, dlg.ItemParameters);
            provider.Add(dlg.ItemName, command, "", dlg.SelectedLocation);
            _state.Baseline.Remove(item.Key);
            _monitor.UpdateBaseline();
            RefreshItems();
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Edit", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    /// <summary>Build the stored registry value. The command is ALWAYS stored wrapped in
    /// quotation marks (task a) so image paths with spaces never get flagged "needs
    /// quotes" afterwards. Already-quoted commands are kept as typed.</summary>
    private static string BuildValue(string command, string parameters)
    {
        var c = command.Trim();
        if (c.Length > 0 && !c.StartsWith("\"")) c = "\"" + c + "\"";
        return string.IsNullOrEmpty(parameters) ? c : c + " " + parameters;
    }

    private void ShowAddDialog()
    {
        using var dlg = new AddEditDialog("", "", "", LocationKind.RegistryUserRun);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            var command = BuildValue(dlg.ItemCommand, dlg.ItemParameters);
            IStartupProvider provider = dlg.SelectedLocation switch
            {
                LocationKind.StartupFolderUser or LocationKind.StartupFolderCommon => _providers.OfType<StartupFolderProvider>().First(),
                LocationKind.ScheduledTask or LocationKind.Service => _providers.OfType<ScheduledTaskProvider>().First(),
                _ => _providers.OfType<RegistryProvider>().First(),
            };
            provider.Add(dlg.ItemName, command, "", dlg.SelectedLocation);
            _monitor.UpdateBaseline();
            RefreshItems();
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Add", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private void JumpToImage(StartupItem? item)
    {
        if (item == null || string.IsNullOrEmpty(item.ImagePath)) return;
        var path = item.ImagePath;
        if (File.Exists(path))
            System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{path}\"");
        else
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                System.Diagnostics.Process.Start("explorer.exe", $"\"{dir}\"");
            else
                MessageBox.Show($"Image not found:\n{path}", "Jump to image", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ShowSettings()
    {
        using var dlg = new SettingsDialog(_state);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _state.Save();
            ApplyVtCache(_appsView.Items);
            _appsView.Populate();
            UpdateStatus();
        }
    }
}