using HectorBravo.StartupGuardian.Helpers;
using HectorBravo.StartupGuardian.Models;
using HectorBravo.StartupGuardian.Monitors;

namespace HectorBravo.StartupGuardian.Forms;

public sealed partial class MainForm
{
    private void OnItemChanged(StartupItem item, MonitorChange kind)
    {
        if (InvokeRequired) { BeginInvoke(() => ShowAlert(item, kind)); return; }
        ShowAlert(item, kind);
    }

    private void ShowAlert(StartupItem item, MonitorChange kind)
    {
        // Refresh enrichment (publisher/hash/icon) for the alert card.
        try { PublisherHelper.Enrich(item); } catch { }
        if (item.Category == ItemCategory.Apps) _appsView.SetItems(BuildLiveApps());
        _alerts.Enqueue(this, item, kind);
    }

    /// <summary>Re-scan apps for the live list after a change (keeps the visible tab fresh).</summary>
    private List<StartupItem> BuildLiveApps()
    {
        var apps = ScanCategory(ItemCategory.Apps);
        ApplyLastChanges(apps);
        ApplyVtCache(apps);
        return apps;
    }

    private void OnAlertResolved(object? sender, AlertDecision e)
    {
        var provider = GetProvider(e.Item);
        switch (e.Action)
        {
            case AlertAction.Disable:
                try { provider?.Disable(e.Item); } catch { }
                break;
            case AlertAction.Reenable:
                try { provider?.Enable(e.Item); } catch { }
                break;
            case AlertAction.Delete:
                try { provider?.Delete(e.Item); } catch { }
                _state.Baseline.Remove(e.Item.Key);
                break;
            case AlertAction.Allow:
            case AlertAction.Dismiss:
            default:
                break;
        }
        _monitor.UpdateBaseline();
        RefreshItems();
    }
}