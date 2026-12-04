using HectorBravo.StartupGuardian.Helpers;
using HectorBravo.StartupGuardian.Models;

namespace HectorBravo.StartupGuardian.Forms;

/// <summary>
/// One tab: a TabPage hosting a ListView with an icon ImageList, persisted columns,
/// Autoruns row colors, and text filtering. MainForm wires the actions.
/// </summary>
public sealed class TabView
{
    public string Key { get; }
    public TabPage Page { get; }
    public ListView Lv { get; }
    private readonly ImageList _images;
    private readonly IconHelper _icons;
    private List<StartupItem> _items = new();
    private List<ColumnDef> _cols = new();
    private string _filter = "";

    /// <summary>Raised on double-click of a row (Edit).</summary>
    public event Action<StartupItem>? EditRequested;

    public IReadOnlyList<StartupItem> Items => _items;
    public List<ColumnDef> Columns => _cols;

    public TabView(string key, string title)
    {
        Key = key;
        Page = new TabPage(title);
        _images = new ImageList { ImageSize = new Size(16, 16), ColorDepth = ColorDepth.Depth32Bit };
        Lv = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            MultiSelect = false,
            HideSelection = false,
            SmallImageList = _images,
            OwnerDraw = false,
        };
        _icons = new IconHelper(_images);
        Lv.DoubleClick += (_, _) => { var it = SelectedItem; if (it != null) EditRequested?.Invoke(it); };
        Page.Controls.Add(Lv);
    }

    /// <summary>Build ListView columns from persisted defs (order + visibility).</summary>
    public void BuildColumns(List<ColumnDef> cols)
    {
        _cols = cols;
        Lv.Columns.Clear();
        foreach (var c in cols.Where(c => c.Visible))
            Lv.Columns.Add(c.Header, c.Width);
    }

    public StartupItem? SelectedItem => Lv.SelectedItems.Count > 0 ? Lv.SelectedItems[0].Tag as StartupItem : null;

    public void SetItems(List<StartupItem> items)
    {
        _items = items;
        Populate();
    }

    public void ApplyFilter(string text)
    {
        _filter = text ?? "";
        Populate();
    }

    private bool Matches(StartupItem it)
    {
        if (string.IsNullOrEmpty(_filter)) return true;
        var f = _filter;
        return Contains(it.Name, f) || Contains(it.Command, f) || Contains(it.Description, f)
            || Contains(it.Publisher, f) || Contains(it.ImagePath, f) || Contains(it.Arguments, f)
            || Contains(it.LocationDisplay, f) || Contains(it.Comment, f) || Contains(it.ServiceName, f);
    }

    private static bool Contains(string? hay, string needle) =>
        hay != null && hay.Contains(needle, StringComparison.OrdinalIgnoreCase);

    /// <summary>Rebuild rows honoring filter, column order, colors, and icons.</summary>
    public void Populate()
    {
        var headers = _cols.Where(c => c.Visible).ToList();
        Lv.BeginUpdate();
        Lv.Items.Clear();
        foreach (var it in _items)
        {
            if (!Matches(it)) continue;
            var lvi = new ListViewItem
            {
                ImageIndex = _icons.GetIndex(it.IconPath),
                BackColor = RowColor(it),
                Tag = it,
            };
            foreach (var c in headers)
                lvi.SubItems.Add(Cell(it, c.Id));
            Lv.Items.Add(lvi);
        }
        Lv.EndUpdate();
    }

    /// <summary>Autoruns row color by publisher state.</summary>
    public static Color RowColor(StartupItem it) => it.Kind switch
    {
        PublisherKind.FileNotFound => Color.FromArgb(255, 244, 204), // yellow
        PublisherKind.NotVerified => Color.FromArgb(255, 220, 220),  // red/salmon
        PublisherKind.Microsoft => Color.FromArgb(220, 233, 255),    // blue
        PublisherKind.Other => Color.FromArgb(223, 245, 223),        // green
        _ => it.IsEnabled ? Color.White : Color.FromArgb(238, 238, 238),
    };

    private static string Cell(StartupItem it, string id) => id switch
    {
        "status" => it.IsEnabled ? "Enabled" : "Disabled",
        "title" => it.Name,
        "description" => it.Description,
        "publisher" => it.FileNotFound ? "" : (it.IsVerified ? $"(Verified) {it.Publisher}" : "(Not Verified)"),
        "command" => it.Command,
        "imagepath" => it.FileNotFound ? $"File not found: {it.ImagePath}" : it.ImagePath,
        "arguments" => it.Arguments,
        "location" => it.LocationDisplay,
        "comment" => it.Comment,
        "lastchange" => it.LastChange?.ToString("yyyy-MM-dd HH:mm") ?? "",
        "virus" => it.VtScore,
        "service" => it.ServiceName ?? "",
        "taskpath" => it.TaskPath ?? "",
        "lastrun" => FormatTime(it.LastTaskRun),
        "lastresult" => it.LastTaskResult,
        _ => "",
    };

    private static string FormatTime(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return "";
        return DateTime.TryParse(raw, out var dt) ? dt.ToString("yyyy-MM-dd HH:mm") : raw;
    }
}
