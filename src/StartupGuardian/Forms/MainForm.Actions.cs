using HectorBravo.StartupGuardian.Helpers;
using HectorBravo.StartupGuardian.Models;
using HectorBravo.StartupGuardian.Providers;

namespace HectorBravo.StartupGuardian.Forms;

public sealed partial class MainForm
{
    private void RefreshItems()
    {
        _lv.BeginUpdate();
        _lv.Items.Clear();
        _items.Clear();
        foreach (var provider in _providers)
        {
            try { foreach (var item in provider.Scan()) { _items.Add(item); AddListViewItem(item); } }
            catch { }
        }
        _lv.EndUpdate();
        int enabled = _items.Count(x => x.IsEnabled);
        ((ToolStripStatusLabel)_status.Items["lblStatus"]!).Text =
            $"{_items.Count} items | {enabled} enabled | {_items.Count - enabled} disabled | Scanned {DateTime.Now:HH:mm:ss}";
    }

    private void AddListViewItem(StartupItem item)
    {
        var lvi = new ListViewItem(item.IsEnabled ? "Enabled" : "Disabled");
        lvi.SubItems.Add(item.Name);
        lvi.SubItems.Add(item.Command.Length > 120 ? item.Command[..120] + "..." : item.Command);
        lvi.SubItems.Add(item.LocationDisplay);
        var sig = (item.IsRegistry || item.IsFolder) ? SignatureHelper.Check(SignatureHelper.ExtractExePath(item.Command)) : "N/A";
        lvi.SubItems.Add(sig);
        lvi.ForeColor = item.IsEnabled ? Color.Black : Color.Gray;
        lvi.Tag = item;
        _lv.Items.Add(lvi);
    }

    private void ToggleSelected(bool enable)
    {
        if (_lv.SelectedItems.Count == 0) return;
        var item = (StartupItem)_lv.SelectedItems[0].Tag!;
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
        if (_lv.SelectedItems.Count == 0) return;
        var item = (StartupItem)_lv.SelectedItems[0].Tag!;
        var result = MessageBox.Show($"Delete '{item.Name}' from {item.LocationDisplay}?", "Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (result != DialogResult.Yes) return;
        var provider = GetProvider(item);
        if (provider == null) return;
        try { provider.Delete(item); _monitor.UpdateBaseline(); RefreshItems(); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    private void ShowAddDialog()
    {
        using var dlg = new AddEditDialog();
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                var provider = dlg.SelectedLocation switch
                {
                    LocationKind.StartupFolderUser or LocationKind.StartupFolderCommon => (IStartupProvider)_providers.OfType<StartupFolderProvider>().First(),
                    LocationKind.ScheduledTask or LocationKind.Service => _providers.OfType<ScheduledTaskProvider>().First(),
                    _ => (IStartupProvider)_providers.OfType<RegistryProvider>().First(),
                };
                provider.Add(dlg.ItemName, dlg.ItemCommand, dlg.ItemComment, dlg.SelectedLocation);
                _monitor.UpdateBaseline();
                RefreshItems();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Add", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
    }
}
