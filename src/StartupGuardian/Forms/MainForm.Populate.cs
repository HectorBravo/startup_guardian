using HectorBravo.StartupGuardian.Helpers;
using HectorBravo.StartupGuardian.Models;
using HectorBravo.StartupGuardian.State;

namespace HectorBravo.StartupGuardian.Forms;

public sealed partial class MainForm
{
    private readonly VirusTotalClient _vt = new();

    // NOTE: the FIRST column in each set hosts the row icon (ListView draws the icon
    // in column 0), so "Title" leads every tab. Widths are fallbacks (AutoWidth on).
    private static List<ColumnDef> AppsDefaults() => new()
    {
        new() { Id = "title", Header = "Title", Width = 220 },
        new() { Id = "status", Header = "Status", Width = 60 },
        new() { Id = "description", Header = "Description", Width = 180 },
        new() { Id = "publisher", Header = "Publisher", Width = 200 },
        new() { Id = "imagepath", Header = "Image Path", Width = 340 },
        new() { Id = "arguments", Header = "Parameters", Width = 160 },
        new() { Id = "command", Header = "Command", Width = 360, Visible = false },
        new() { Id = "location", Header = "Location", Width = 160 },
        new() { Id = "lastchange", Header = "Last change", Width = 130 },
        new() { Id = "virus", Header = "VirusTotal", Width = 90 },
    };

    private static List<ColumnDef> ServicesDefaults() => new()
    {
        new() { Id = "title", Header = "Title", Width = 240 },
        new() { Id = "status", Header = "Status", Width = 60 },
        new() { Id = "description", Header = "Description", Width = 260 },
        new() { Id = "publisher", Header = "Publisher", Width = 200 },
        new() { Id = "imagepath", Header = "Image Path", Width = 360 },
        new() { Id = "service", Header = "Service Name", Width = 200 },
        new() { Id = "lastchange", Header = "Last change", Width = 130 },
        new() { Id = "virus", Header = "VirusTotal", Width = 90 },
    };

    private static List<ColumnDef> TasksDefaults() => new()
    {
        new() { Id = "title", Header = "Title", Width = 220 },
        new() { Id = "status", Header = "Status", Width = 60 },
        new() { Id = "description", Header = "Description", Width = 200 },
        new() { Id = "publisher", Header = "Publisher", Width = 200 },
        new() { Id = "imagepath", Header = "Image Path", Width = 340 },
        new() { Id = "arguments", Header = "Parameters", Width = 160 },
        new() { Id = "taskpath", Header = "Task Path", Width = 260 },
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
        view.Lv.ContextMenuStrip = BuildRowMenu();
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
                foreach (var it in p.Scan())
                    if (it.Category == cat)
                    {
                        try { PublisherHelper.Enrich(it); } catch { }
                        list.Add(it);
                    }
            }
            catch { }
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
            var items = ScanCategory(cat);
            ApplyLastChanges(items);
            ApplyVtCache(items);
            view.Page.BeginInvoke(() =>
            {
                view.SetItems(items);
                UpdateStatus();
            });
        });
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
        int a = _appsView.Items.Count, s = _servicesView.Items.Count, t = _tasksView.Items.Count;
        var vt = string.IsNullOrEmpty(_state.VtApiKey) ? "VT: off" : "VT: on";
        lbl.Text = $"Apps: {a} | Services: {s} | Tasks: {t} | {vt} | {DateTime.Now:HH:mm:ss}";
    }

    private void ShowColumnMenu()
    {
        var menu = new ContextMenuStrip();
        foreach (var c in ActiveView.Columns)
        {
            var item = new ToolStripMenuItem(c.Header) { Checked = c.Visible, CheckOnClick = true, Tag = c };
            item.Click += (_, __) =>
            {
                c.Visible = item.Checked;
                _state.Save();
                ActiveView.BuildColumns(ActiveView.Columns);
                ActiveView.Populate();
            };
            menu.Items.Add(item);
        }
        menu.Show(_toolbar, _toolbar.Width - 160, _toolbar.Bottom);
    }
}
