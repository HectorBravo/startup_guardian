using HectorBravo.StartupGuardian.Models;
using HectorBravo.StartupGuardian.Providers;

namespace HectorBravo.StartupGuardian.Forms;

public sealed partial class MainForm
{
    private IStartupProvider? GetProvider(StartupItem item)
    {
        if (item.IsRegistry) return _providers.OfType<RegistryProvider>().FirstOrDefault();
        if (item.IsFolder) return _providers.OfType<StartupFolderProvider>().FirstOrDefault();
        if (item.IsTask) return _providers.OfType<ScheduledTaskProvider>().FirstOrDefault();
        if (item.IsService) return _providers.OfType<ServiceProvider>().FirstOrDefault();
        return null;
    }

    private void OpenFileLocation()
    {
        if (_lv.SelectedItems.Count == 0) return;
        var item = (StartupItem)_lv.SelectedItems[0].Tag!;
        var path = Helpers.SignatureHelper.ExtractExePath(item.Command);
        if (!string.IsNullOrEmpty(path) && File.Exists(path))
            System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{path}\"");
    }

    private void OnNewItemDetected(StartupItem item)
    {
        if (InvokeRequired) { BeginInvoke(() => ShowAlert(item)); return; }
        ShowAlert(item);
    }

    private void ShowAlert(StartupItem item)
    {
        using var alert = new AlertForm(item);
        var result = alert.ShowDialog(this);
        switch (result)
        {
            case DialogResult.Yes: _monitor.UpdateBaseline(); RefreshItems(); break;
            case DialogResult.No:
                try { GetProvider(item)?.Disable(item); } catch { }
                _monitor.UpdateBaseline(); RefreshItems(); break;
            case DialogResult.Abort:
                try { GetProvider(item)?.Delete(item); } catch { }
                _monitor.UpdateBaseline(); RefreshItems(); break;
        }
    }

    private async void CheckForUpdate()
    {
        try
        {
            var info = await _updateSvc.CheckAsync();
            if (info != null)
            {
                var r = MessageBox.Show($"New version available: {info.Tag}\n\nUpdate now?",
                    "Startup Guardian Update", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                if (r == DialogResult.Yes)
                    await _updateSvc.DownloadAndApplyAsync(info);
            }
        }
        catch { }
    }
}
