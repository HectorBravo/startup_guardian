using HectorBravo.StartupGuardian.Helpers;
using HectorBravo.StartupGuardian.Models;

namespace HectorBravo.StartupGuardian.Forms;

public sealed partial class MainForm
{
    private void OnNewItemDetected(StartupItem item)
    {
        if (InvokeRequired) { BeginInvoke(() => ShowAlert(item)); return; }
        ShowAlert(item);
    }

    private void ShowAlert(StartupItem item)
    {
        // Refresh enrichment (publisher/hash/icon) for the alert card.
        try { PublisherHelper.Enrich(item); } catch { }
        if (item.Category == ItemCategory.Apps) _appsView.SetItems(BuildLiveApps());
        _alerts.Enqueue(this, item);
    }

    /// <summary>Re-scan apps for the live list after a new item (keeps the visible tab fresh).</summary>
    private List<StartupItem> BuildLiveApps()
    {
        var apps = ScanCategory(ItemCategory.Apps);
        ApplyLastChanges(apps);
        return apps;
    }

    private void OnAlertResolved(object? sender, AlertDecision e)
    {
        switch (e.Action)
        {
            case AlertAction.Allow:
                _monitor.UpdateBaseline();
                break;
            case AlertAction.Disable:
                try { GetProvider(e.Item)?.Disable(e.Item); } catch { }
                _monitor.UpdateBaseline();
                break;
            case AlertAction.Delete:
                try { GetProvider(e.Item)?.Delete(e.Item); } catch { }
                _state.Baseline.Remove(e.Item.Key);
                _monitor.UpdateBaseline();
                break;
        }
        RefreshItems();
    }

    private async void CheckForUpdate()
    {
        try
        {
            var info = await _updateSvc.CheckAsync();
            if (info != null)
            {
                var r = MessageBox.Show(this, $"New version available: {info.Tag}\n\nUpdate now?",
                    "Startup Guardian Update", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                if (r == DialogResult.Yes)
                    await _updateSvc.DownloadAndApplyAsync(info);
            }
        }
        catch { /* never disturb startup over an update-check failure */ }
    }
}
