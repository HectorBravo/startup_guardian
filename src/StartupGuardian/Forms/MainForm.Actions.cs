using HectorBravo.StartupGuardian.Models;
using HectorBravo.StartupGuardian.Providers;

namespace HectorBravo.StartupGuardian.Forms;

public sealed partial class MainForm
{
    private ContextMenuStrip BuildRowMenu()
    {
        var m = new ContextMenuStrip();
        m.Items.Add("Edit", null, (_, _) => EditSelected());
        m.Items.Add("Enable", null, (_, _) => ToggleSelected(true));
        m.Items.Add("Disable", null, (_, _) => ToggleSelected(false));
        m.Items.Add("Run", null, (_, _) => RunSelected());
        m.Items.Add("Check on VirusTotal", null, async (_, _) => await CheckVirusTotalRowAsync(ActiveView.SelectedItem!));
        m.Items.Add("-");
        m.Items.Add("Jump to image", null, (_, _) => JumpToImage(ActiveView.SelectedItem));
        m.Items.Add("Delete", null, (_, _) => DeleteSelected());
        m.Opening += (_, _) =>
        {
            var it = ActiveView.SelectedItem;
            m.Items[0].Enabled = it != null && it.IsRegistry;
            m.Items[3].Enabled = it != null && !it.FileNotFound && !string.IsNullOrEmpty(it.ImagePath);
            m.Items[4].Enabled = it != null && it.Kind != PublisherKind.FileNotFound && !string.IsNullOrEmpty(it.FileHash);
            m.Items[6].Enabled = it != null && !string.IsNullOrEmpty(it.ImagePath);
        };
        return m;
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
        if (item == null) return;
        var provider = GetProvider(item);
        if (provider == null) return;
        try
        {
            if (enable) provider.Enable(item); else provider.Disable(item);
            _monitor.UpdateBaseline();
            RefreshItems();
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