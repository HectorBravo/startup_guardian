using HectorBravo.StartupGuardian.Helpers;
using HectorBravo.StartupGuardian.Models;
using HectorBravo.StartupGuardian.State;

namespace HectorBravo.StartupGuardian.Forms;

public sealed partial class MainForm
{
    private readonly VirusTotalClient _vt = new();

    // NOTE: the FIRST column in each set hosts the row icon (ListView draws the icon
    // in column 0), so "Title" leads every tab. Widths are fallbacks (AutoWidth on).
    // Status leads by user request (task e, round 3) — icons live in Title.
    private static List<ColumnDef> AppsDefaults() => new()
    {
        new() { Id = "status", Header = "Status", Width = 60 },
        new() { Id = "title", Header = "Title", Width = 220 },
        new() { Id = "description", Header = "Description", Width = 180 },
        new() { Id = "publisher", Header = "Publisher", Width = 200 },
        new() { Id = "imagepath", Header = "Image Path", Width = 340 },
        new() { Id = "arguments", Header = "Parameters", Width = 160 },
        new() { Id = "location", Header = "Location", Width = 160 },
        new() { Id = "lastchange", Header = "Last change", Width = 130 },
        new() { Id = "virus", Header = "VirusTotal", Width = 90 },
    };

    private static List<ColumnDef> ServicesDefaults() => new()
    {
        new() { Id = "status", Header = "Status", Width = 60 },
        new() { Id = "title", Header = "Title", Width = 240 },
        new() { Id = "description", Header = "Description", Width = 260 },
        new() { Id = "publisher", Header = "Publisher", Width = 200 },
        new() { Id = "startmode", Header = "Startup", Width = 140, AutoWidth = true },
        new() { Id = "imagepath", Header = "Image Path", Width = 360 },
        new() { Id = "service", Header = "Service Name", Width = 200 },
        new() { Id = "whitelist", Header = "Whitelist", Width = 80 },
        new() { Id = "lastchange", Header = "Last change", Width = 130 },
        new() { Id = "virus", Header = "VirusTotal", Width = 90 },
    };

    private static List<ColumnDef> TasksDefaults() => new()
    {
        new() { Id = "status", Header = "Status", Width = 60 },
        new() { Id = "title", Header = "Title", Width = 220 },
        new() { Id = "description", Header = "Description", Width = 200 },
        new() { Id = "publisher", Header = "Publisher", Width = 200 },
        new() { Id = "imagepath", Header = "Image Path", Width = 340 },
        new() { Id = "arguments", Header = "Parameters", Width = 160 },
        new() { Id = "taskpath", Header = "Task Path", Width = 260 },
        new() { Id = "whitelist", Header = "Whitelist", Width = 80 },
        new() { Id = "lastrun", Header = "Last Run", Width = 130 },
        new() { Id = "lastresult", Header = "Last Result", Width = 100 },
        new() { Id = "lastchange", Header = "Last change", Width = 130 },
        new() { Id = "virus", Header = "VirusTotal", Width = 90 },
    };

    private void InitView(TabView view, List<ColumnDef> defaults)
    {
        var cols = _state.GetColumns(view.Key, defaults);
        view.BuildColumns(cols);
        view.EditRequested += it => EditItem(it);
        // Status-checkbox cell click (mailbox contract): apply enable/disable for THAT item.
        view.StatusToggleRequested += (it, enable) => ToggleItem(it, enable);
        // Column resize / header drag reorder / show-hide: persist the new layout.
        view.LayoutChanged += () => _state.Save();
        view.Lv.ContextMenuStrip = BuildRowMenu(view.Key);
        view.ApplyFilter(_state.GetSearch(view.Key));
    }
    private void OnTabChanged()
    {
        _search.TextChanged -= null; // no-op guard
        var v = ActiveView;
        // restore per-tab filter text into the shared box
        _search.Text = _state.GetSearch(v.Key);
        if (!_loadedAsync.Contains(v.Key))
        {
            _loadedAsync.Add(v.Key);
            LoadTabAsync(v);
        }
    }

    private void RefreshItems()
    {
        // Apps: scan synchronously so the visible tab fills immediately.
        var apps = ScanCategory(ItemCategory.Apps);
        ApplyLastChanges(apps);
        ApplyVtCache(apps);
        StabilizeOrder(apps);
        _appsView.SetItems(apps);

        // Services + Tasks: (re)load in the background so the UI stays responsive.
        LoadTabAsync(_servicesView);
        LoadTabAsync(_tasksView);
    }

    private List<StartupItem> ScanCategory(ItemCategory cat)
    {
        var list = new List<StartupItem>();
        foreach (var p in _providers)
        {
            try
            {
                int n = 0;
                foreach (var it in p.Scan())
                    if (it.Category == cat)
                    {
                        try { PublisherHelper.Enrich(it); } catch { }
                        list.Add(it);
                        n++;
                    }
                Dbg($"scan {p.GetType().Name} cat={cat} matched={n} total={list.Count}");
            }
            catch (Exception ex) { Dbg($"scan {p.GetType().Name} THREW: {ex.Message}"); }
        }
        return list;
    }

    private void LoadTabAsync(TabView view)
    {
        var cat = view.Key switch
        {
            "services" => ItemCategory.Services,
            "tasks" => ItemCategory.Tasks,
            _ => ItemCategory.Apps,
        };
        Task.Run(() =>
        {
            try
            {
                var items = ScanCategory(cat);
                Dbg($"[{view.Key}] scan returned {items.Count}");
                ApplyLastChanges(items);
                ApplyVtCache(items);
                if (cat == ItemCategory.Tasks) items = ApplyTaskFilters(items);
                Dbg($"[{view.Key}] post-filter {items.Count}");
                view.Page.BeginInvoke(() =>
                {
                    view.SetItems(items);
                    UpdateStatus();
                });
            }
            catch (Exception ex)
            {
                Dbg($"[{view.Key}] FAULT: {ex}");
            }
        });
    }

    private static void Dbg(string s)
    {
        try { System.IO.File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "sg_dbg.log"), $"[{DateTime.Now:HH:mm:ss}] {s}{Environment.NewLine}"); } catch { }
    }

    /// <summary>Autoruns-style task filters (task f): drop tasks whose TaskPath starts
    /// with \Microsoft\Windows\ ("Hide Windows entries") or \Microsoft\ ("Hide Microsoft
    /// entries"). Both filters can be active; no-op when both are off.</summary>
    private List<StartupItem> ApplyTaskFilters(List<StartupItem> items)
    {
        if (!_state.TaskFilterWindows && !_state.TaskFilterMicrosoft) return items;
        var filtered = items.Where(it =>
        {
            var p = it.TaskPath ?? "";
            if (_state.TaskFilterWindows && p.StartsWith(@"\Microsoft\Windows\", StringComparison.OrdinalIgnoreCase)) return false;
            if (_state.TaskFilterMicrosoft && p.StartsWith(@"\Microsoft\", StringComparison.OrdinalIgnoreCase)) return false;
            return true;
        }).ToList();
        Dbg($"[tasks] filter win={_state.TaskFilterWindows} ms={_state.TaskFilterMicrosoft}: {items.Count} -> {filtered.Count}");
        return filtered;
    }

    /// <summary>Detect changed/new items vs the persisted baseline; stamp LastChange.</summary>
    private void ApplyLastChanges(List<StartupItem> items)
    {
        var now = DateTime.Now;
        bool dirty = false;
        foreach (var it in items)
        {
            var sig = it.ChangeSig;
            if (!string.IsNullOrEmpty(it.FileHash)) _state.Hashes[it.Key] = it.FileHash;
            if (_state.Baseline.TryGetValue(it.Key, out var prev))
            {
                if (prev != sig)
                {
                    _state.Baseline[it.Key] = sig;
                    _state.LastChange[it.Key] = now.ToString("o");
                    dirty = true;
                }
            }
            else
            {
                _state.Baseline[it.Key] = sig;
                _state.LastChange[it.Key] = now.ToString("o");
                dirty = true;
            }
            if (_state.LastChange.TryGetValue(it.Key, out var iso) && DateTime.TryParse(iso, out var dt))
                it.LastChange = dt;
            it.Whitelisted = _state.Whitelisted.ContainsKey(it.Key); // task j
        }
        if (dirty) _state.Save();
    }

    /// <summary>Fill VirusTotal scores from the persisted cache only. Live lookups are
    /// never automatic - the user triggers them per row (right-click, Check VirusTotal).</summary>
    private void ApplyVtCache(IReadOnlyList<StartupItem> items)
    {
        foreach (var it in items)
        {
            if (it.Kind == PublisherKind.FileNotFound || string.IsNullOrEmpty(it.FileHash))
            {
                it.VtScore = "";
                continue;
            }
            it.VtScore = _state.Vt.TryGetValue(it.FileHash, out var c) ? c.Score : "";
        }
    }

    /// <summary>Manual, user-initiated VirusTotal lookup for a single row. Result cached
    /// keyed by the image SHA256, so it is reused until the binary hash changes.</summary>
    private async Task CheckVirusTotalRowAsync(StartupItem item)
    {
        if (item == null) return;
        if (string.IsNullOrEmpty(_state.VtApiKey))
        {
            MessageBox.Show(this, "Set a VirusTotal API key in Settings first.", "VirusTotal",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (item.Kind == PublisherKind.FileNotFound || string.IsNullOrEmpty(item.FileHash))
        {
            MessageBox.Show(this, "This item has no image file to scan.", "VirusTotal",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (_state.Vt.TryGetValue(item.FileHash, out var cached))
        {
            item.VtScore = cached.Score;
            ActiveView.Populate();
            return;
        }
        var view = ActiveView;
        item.VtScore = "\u2026";
        view.Populate();
        var score = await _vt.GetScoreAsync(item.FileHash, _state.VtApiKey);
        item.VtScore = score ?? "not found";
        _state.Vt[item.FileHash] = new AppState.VtEntry { Score = item.VtScore, CheckedAt = DateTime.Now.ToString("o") };
        _state.Save();
        view.Populate();
    }

    /// <summary>Re-hash all images now: clears stored hashes + baseline and rescans, so
    /// change detection re-evaluates against fresh SHA256 values.</summary>
    public void RecalculateHashes()
    {
        _state.Hashes.Clear();
        _state.Baseline.Clear();
        _state.Save();
        RefreshItems();
    }

    private void UpdateStatus()
    {
        var lbl = (ToolStripStatusLabel)_status.Items["lblStatus"]!;
        // Visible row counts (after filter/sort), not raw totals (task i).
        int a = _appsView.Lv.Items.Count, s = _servicesView.Lv.Items.Count, t = _tasksView.Lv.Items.Count;
        var vt = string.IsNullOrEmpty(_state.VtApiKey) ? "VT: off" : "VT: on";
        lbl.Text = $"Apps: {a} | Services: {s} | Tasks: {t} | {vt} | {DateTime.Now:HH:mm:ss}";
    }
}
