using HectorBravo.StartupGuardian.Helpers;
using HectorBravo.StartupGuardian.Models;
using HectorBravo.StartupGuardian.State;

namespace HectorBravo.StartupGuardian.Forms;

public sealed partial class MainForm
{
    private readonly VirusTotalClient _vt = new();
    private CancellationTokenSource? _vtCts;

    private static List<ColumnDef> AppsDefaults() => new()
    {
        new() { Id = "status", Header = "Status", Width = 80 },
        new() { Id = "title", Header = "Title", Width = 200 },
        new() { Id = "description", Header = "Description", Width = 180 },
        new() { Id = "publisher", Header = "Publisher", Width = 180 },
        new() { Id = "command", Header = "Command", Width = 360 },
        new() { Id = "imagepath", Header = "Image Path", Width = 320 },
        new() { Id = "arguments", Header = "Arguments", Width = 200 },
        new() { Id = "location", Header = "Location", Width = 160 },
        new() { Id = "comment", Header = "Comment", Width = 120, Visible = false },
        new() { Id = "lastchange", Header = "Last change", Width = 130 },
        new() { Id = "virus", Header = "VirusTotal", Width = 90 },
    };

    private static List<ColumnDef> ServicesDefaults() => new()
    {
        new() { Id = "status", Header = "Status", Width = 80 },
        new() { Id = "title", Header = "Title", Width = 220 },
        new() { Id = "description", Header = "Description", Width = 260 },
        new() { Id = "publisher", Header = "Publisher", Width = 200 },
        new() { Id = "imagepath", Header = "Image Path", Width = 360 },
        new() { Id = "service", Header = "Service Name", Width = 200 },
        new() { Id = "lastchange", Header = "Last change", Width = 130 },
        new() { Id = "virus", Header = "VirusTotal", Width = 90 },
    };

    private static List<ColumnDef> TasksDefaults() => new()
    {
        new() { Id = "status", Header = "Status", Width = 80 },
        new() { Id = "title", Header = "Title", Width = 220 },
        new() { Id = "description", Header = "Description", Width = 220 },
        new() { Id = "publisher", Header = "Publisher", Width = 200 },
        new() { Id = "imagepath", Header = "Image Path", Width = 340 },
        new() { Id = "arguments", Header = "Arguments", Width = 200 },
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
        _appsView.SetItems(apps);
        KickVirusTotal(_appsView);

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
            view.Page.BeginInvoke(() =>
            {
                view.SetItems(items);
                UpdateStatus();
            });
            KickVirusTotal(view);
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

    /// <summary>Fill VirusTotal scores from cache; queue live checks when a key is set.</summary>
    private void KickVirusTotal(TabView view)
    {
        if (string.IsNullOrEmpty(_state.VtApiKey))
        {
            foreach (var it in view.Items)
                if (it.Kind != PublisherKind.FileNotFound && !string.IsNullOrEmpty(it.FileHash))
                    it.VtScore = "N/A";
            view.Populate();
            return;
        }

        var pending = new List<StartupItem>();
        foreach (var it in view.Items)
        {
            if (it.Kind == PublisherKind.FileNotFound || string.IsNullOrEmpty(it.FileHash)) continue;
            if (_state.Vt.TryGetValue(it.FileHash, out var cached))
                it.VtScore = cached.Score;
            else { it.VtScore = "â€¦"; pending.Add(it); }
        }
        view.Populate();
        if (pending.Count == 0) return;

        _ = Task.Run(async () =>
        {
            var token = _vtCts?.Token ?? CancellationToken.None;
            foreach (var it in pending)
            {
                var score = await _vt.GetScoreAsync(it.FileHash, _state.VtApiKey, token).ConfigureAwait(false);
                var result = score ?? "n/a";
                it.VtScore = result;
                _state.Vt[it.FileHash] = new AppState.VtEntry { Score = result, CheckedAt = DateTime.Now.ToString("o") };
                try { view.Page.BeginInvoke(() => view.Populate()); } catch { }
            }
            _state.Save();
        });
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
