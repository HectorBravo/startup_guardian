using HectorBravo.StartupGuardian.Helpers;
using HectorBravo.StartupGuardian.Models;
using HectorBravo.StartupGuardian.Monitors;
using HectorBravo.StartupGuardian.State;

using HistoryEntry = HectorBravo.StartupGuardian.State.AppState.HistoryEntry;

namespace HectorBravo.StartupGuardian.Forms;

public sealed partial class MainForm
{
    private void OnItemChanged(StartupItem item, MonitorChange kind, string? prevCommand)
    {
        if (InvokeRequired) { BeginInvoke(() => ShowAlert(item, kind, prevCommand)); return; }
        ShowAlert(item, kind, prevCommand);
    }

    private void ShowAlert(StartupItem item, MonitorChange kind, string? prevCommand)
    {
        // Whitelisted tasks/services never alert (task j).
        if (_state.Whitelisted.ContainsKey(item.Key)) { _monitor.UpdateBaseline(); return; }

        // Refresh enrichment (publisher/hash/icon) for the alert card.
        try { PublisherHelper.Enrich(item); } catch { }
        // Show the card FIRST: the user must see the alert immediately —
        // the heavy apps rescan happens afterwards, off the UI thread.
        _alerts.Enqueue(this, item, kind, prevCommand);
        if (item.Category == ItemCategory.Apps)
        {
            Task.Run(() =>
            {
                try
                {
                    var apps = BuildLiveApps();
                    try { BeginInvoke(() => _appsView.SetItems(apps)); } catch { }
                }
                catch { }
            });
        }
    }

    /// <summary>Re-scan apps for the live list after a change (keeps the visible tab fresh).</summary>
    private List<StartupItem> BuildLiveApps()
    {
        var apps = ScanCategory(ItemCategory.Apps);
        ApplyLastChanges(apps);
        ApplyVtCache(apps);
        StabilizeOrder(apps);
        return apps;
    }

    private void OnAlertResolved(object? sender, AlertDecision e)
    {
        var provider = GetProvider(e.Item);
        switch (e.Action)
        {
            case AlertAction.Disable:
                try { provider?.Disable(e.Item); } catch { }
                LogHistory("Disable", e.Item);
                break;
            case AlertAction.Reenable:
                try { provider?.Enable(e.Item); } catch { }
                LogHistory("Enable", e.Item);
                break;
            case AlertAction.Delete:
                try { provider?.Delete(e.Item); } catch { }
                _state.Baseline.Remove(e.Item.Key);
                LogHistory("Delete", e.Item);
                break;
            case AlertAction.Whitelist:
                _state.Whitelisted[e.Item.Key] = DateTime.Now.ToString("o");
                e.Item.Whitelisted = true;
                LogHistory("Whitelist", e.Item);
                break;
            case AlertAction.Allow:
                LogHistory("Allow", e.Item);
                break;
            case AlertAction.Dismiss:
            default:
                break;
        }
        _state.Save();
        _monitor.UpdateBaseline();
        RefreshItems();
    }

    // ---- Action history (task i) ----

    private void LogHistory(string action, StartupItem item)
    {
        _state.History.Insert(0, new HistoryEntry
        {
            Time = DateTime.Now.ToString("o"),
            Action = action,
            Name = item.Name,
            ItemKey = item.Key,
            Command = item.Command,
            LocationDisplay = item.LocationDisplay,
            LocationKind = item.Location,
            IsRegistry = item.IsRegistry,
            IsFolder = item.IsFolder,
            Whitelisted = action == "Whitelist" || _state.Whitelisted.ContainsKey(item.Key), // task v
        });
        while (_state.History.Count > 500) _state.History.RemoveAt(_state.History.Count - 1);
        _state.Save();
    }

    private void ShowHistory()
    {
        using var dlg = new HistoryDialog(_state);
        dlg.UndoRequested += entry => UndoHistory(entry);
        dlg.ShowDialog(this);
    }

    private void UndoHistory(HistoryEntry entry)
    {
        var item = FindByKey(entry.ItemKey);
        var provider = item != null ? GetProvider(item)
            : entry.IsRegistry ? _providers.OfType<Providers.RegistryProvider>().FirstOrDefault()
            : entry.IsFolder ? _providers.OfType<Providers.StartupFolderProvider>().FirstOrDefault()
            : null;
        try
        {
            switch (entry.Action)
            {
                case "Disable":
                    if (item == null) return;
                    provider?.Enable(item);
                    break;
                case "Enable":
                    if (item == null) return;
                    provider?.Disable(item);
                    break;
                case "Delete":
                    provider?.Add(entry.Name, entry.Command, "", entry.LocationKind);
                    _state.Baseline.Remove(entry.ItemKey);
                    break;
                case "Whitelist":
                    _state.Whitelisted.Remove(entry.ItemKey);
                    break;
                default:
                    return; // Allow/Dismiss are not reversible
            }
            entry.Action = "Undone (" + entry.Action + ")";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Undo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        _state.Save();
        _monitor.UpdateBaseline();
        RefreshItems();
    }

    private StartupItem? FindByKey(string key)
    {
        foreach (var p in _providers)
        {
            try
            {
                foreach (var it in p.Scan())
                    if (string.Equals(it.Key, key, StringComparison.OrdinalIgnoreCase)) return it;
            }
            catch { }
        }
        return null;
    }
}
