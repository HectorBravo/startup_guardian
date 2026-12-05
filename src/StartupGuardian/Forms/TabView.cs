using System.Diagnostics;
using System.Drawing.Drawing2D;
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
    private int _vtColIndex = -1;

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
            OwnerDraw = true,
            ShowItemToolTips = true,
        };
        _icons = new IconHelper(_images);
        Lv.DoubleClick += (_, _) => { var it = SelectedItem; if (it != null) EditRequested?.Invoke(it); };
        Lv.DrawColumnHeader += (_, e) => { e.DrawDefault = true; };
        Lv.DrawItem += (_, e) => { e.DrawDefault = true; };
        Lv.DrawSubItem += OnDrawSubItem;
        Lv.MouseMove += OnMouseMove;
        Lv.MouseDown += OnMouseDown;
        Page.Controls.Add(Lv);
    }

    /// <summary>Build ListView columns from persisted defs (order + visibility).</summary>
    public void BuildColumns(List<ColumnDef> cols)
    {
        _cols = cols;
        Lv.Columns.Clear();
        _vtColIndex = -1;
        int idx = 0;
        foreach (var c in cols.Where(c => c.Visible))
        {
            Lv.Columns.Add(c.Header, c.Width);
            if (c.Id == "virus") _vtColIndex = idx;
            idx++;
        }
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
        var visible = _cols.Where(c => c.Visible).ToList();
        if (visible.Count == 0) return;

        Lv.BeginUpdate();
        Lv.Items.Clear();
        foreach (var it in _items)
        {
            if (!Matches(it)) continue;

            // The FIRST visible column hosts the item's main text — and therefore the
            // icon (ListView always draws SmallImageList in column 0). By default that
            // column is "Title", so the icon precedes the name with no extra column.
            var lvi = new ListViewItem(Cell(it, visible[0].Id))
            {
                ImageIndex = _icons.GetIndex(it.IconPath),
                BackColor = RowColor(it),
                Tag = it,
            };
            if (it.NeedsQuotes)
                lvi.ToolTipText = "The image path contains spaces but is NOT quoted in the command. Edit the entry and wrap the path in quotation marks.";
            for (int i = 1; i < visible.Count; i++)
                lvi.SubItems.Add(Cell(it, visible[i].Id));
            Lv.Items.Add(lvi);
        }
        Lv.EndUpdate();
        ApplyAutoWidth(visible);
    }

    /// <summary>Size columns to their widest cell (capped), when AutoWidth is on.</summary>
    private void ApplyAutoWidth(List<ColumnDef> visible)
    {
        for (int i = 0; i < Lv.Columns.Count && i < visible.Count; i++)
        {
            if (!visible[i].AutoWidth) continue;
            var col = Lv.Columns[i];
            col.AutoResize(ColumnHeaderAutoResizeStyle.ColumnContent);
            int minHeader = visible[i].Header.Length * 7 + 24; // keep the header caption visible
            col.Width = Math.Min(620, Math.Max(col.Width, minHeader));
        }
    }

    /// <summary>Autoruns row color by publisher state (needs-quotes orange takes priority).</summary>
    public static Color RowColor(StartupItem it) => it.NeedsQuotes
        ? Color.FromArgb(255, 224, 178) // orange: image path should be quoted
        : it.Kind switch
        {
            PublisherKind.FileNotFound => Color.FromArgb(255, 244, 204), // yellow
            PublisherKind.NotVerified => Color.FromArgb(255, 220, 220),  // red/salmon
            PublisherKind.Microsoft => Color.FromArgb(220, 233, 255),    // blue
            PublisherKind.Other => Color.FromArgb(223, 245, 223),        // green
            _ => it.IsEnabled ? Color.White : Color.FromArgb(238, 238, 238),
        };

    private static string Cell(StartupItem it, string id) => id switch
    {
        "status" => it.IsEnabled ? "\u2713" : "\u2717", // tick / cross
        "title" => it.Name,
        "description" => it.Description,
        "publisher" => it.FileNotFound ? "" :
            it.IsVerified ? $"(Verified) {it.Publisher}"
                          : (string.IsNullOrEmpty(it.Publisher) ? "(Not Verified)" : $"(Not Verified) {it.Publisher}"),
        "command" => it.Command,
        "imagepath" => it.FileNotFound ? $"File not found: {it.ImagePath}" : it.ImagePath,
        "arguments" => it.Arguments,
        "location" => it.LocationDisplay,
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

    // ---- VirusTotal owner-draw (good/bug badge + clickable report link) ----

    private void OnDrawSubItem(object? sender, DrawListViewSubItemEventArgs e)
    {
        if (e.ColumnIndex != _vtColIndex)
        {
            e.DrawDefault = true;
            return;
        }
        e.DrawDefault = false;
        e.DrawBackground();

        var g = e.Graphics;
        var r = e.Bounds;
        var it = e.Item.Tag as StartupItem;
        var text = it?.VtScore ?? e.SubItem.Text;
        var font = e.Item.UseItemStyleForSubItems ? e.Item.Font : e.SubItem.Font;
        bool hasResult = it != null && HasVtResult(text);
        int x = r.Left + 4;

        if (hasResult)
        {
            var badge = new Rectangle(r.Left + 4, r.Top + (r.Height - 15) / 2, 15, 15);
            DrawBadge(g, badge, Detected(text) == 0);
            x += 15 + 6;
        }

        Color textColor = e.Item.Selected ? SystemColors.HighlightText
            : hasResult ? (Detected(text) == 0 ? Color.FromArgb(0, 100, 0) : Color.FromArgb(170, 0, 0))
            : SystemColors.WindowText;

        if (hasResult)
        {
            TextRenderer.DrawText(g, text, font, new Point(x, r.Top + 1), textColor,
                TextFormatFlags.Left | TextFormatFlags.NoPrefix);
            var size = TextRenderer.MeasureText(g, text, font);
            int uy = r.Top + (r.Height + size.Height) / 2 - 3;
            using var pen = new Pen(textColor);
            g.DrawLine(pen, x, uy, x + size.Width - 4, uy);
        }
        else if (!string.IsNullOrEmpty(text))
        {
            TextRenderer.DrawText(g, text, font, r, textColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    private void OnMouseMove(object? sender, MouseEventArgs e)
        => Lv.Cursor = IsOverVtLink(e.Location) ? Cursors.Hand : Cursors.Default;

    private void OnMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        if (!IsOverVtLink(e.Location, out var item) || item == null) return;
        var url = $"https://www.virustotal.com/gui/file/{item.FileHash}";
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }

    private bool IsOverVtLink(Point p) => IsOverVtLink(p, out _);

    private bool IsOverVtLink(Point p, out StartupItem? item)
    {
        item = null;
        if (_vtColIndex < 0) return false;
        var info = Lv.HitTest(p);
        if (info.Item == null) return false;
        int col = info.Item.SubItems.IndexOf(info.SubItem);
        if (col != _vtColIndex) return false;
        var it = info.Item.Tag as StartupItem;
        if (it == null || !HasVtResult(it.VtScore)) return false;
        item = it;
        return true;
    }

    private static bool HasVtResult(string s)
    {
        if (string.IsNullOrEmpty(s) || !s.Contains('/')) return false;
        return int.TryParse(s.Split('/')[0].Trim(), out _);
    }

    private static int Detected(string s)
        => int.TryParse(s.Split('/')[0].Trim(), out var n) ? n : 0;

    /// <summary>Draws a green "all clear" badge or a red "flagged" bug badge.</summary>
    private static void DrawBadge(Graphics g, Rectangle r, bool clean)
    {
        var sm = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var b = new SolidBrush(clean ? Color.FromArgb(40, 167, 69) : Color.FromArgb(220, 53, 69)))
            g.FillEllipse(b, r);

        if (clean)
        {
            using var p = new Pen(Color.White, 2f);
            g.DrawLines(p, new[]
            {
                new PointF(r.Left + r.Width * 0.28f, r.Top + r.Height * 0.55f),
                new PointF(r.Left + r.Width * 0.45f, r.Top + r.Height * 0.72f),
                new PointF(r.Left + r.Width * 0.74f, r.Top + r.Height * 0.34f),
            });
        }
        else
        {
            DrawBug(g, r);
        }
        g.SmoothingMode = sm;
    }

    private static void DrawBug(Graphics g, Rectangle r)
    {
        float cx = r.Left + r.Width / 2f;
        float cy = r.Top + r.Height / 2f;
        var body = new RectangleF(cx - 2.5f, cy - 3f, 5f, 7f);
        var head = new RectangleF(cx - 1.5f, cy - 4.5f, 3f, 2.2f);
        using var white = new SolidBrush(Color.White);
        g.FillEllipse(white, body);
        g.FillEllipse(white, head);
        using var pen = new Pen(Color.White, 1f);
        for (int i = -1; i <= 1; i++)
        {
            float yy = cy + i * 2f;
            g.DrawLine(pen, body.Left, yy, r.Left + 2f, yy - 1.5f);
            g.DrawLine(pen, body.Right, yy, r.Right - 2f, yy - 1.5f);
        }
        g.DrawLine(pen, cx - 1f, head.Top, cx - 2.2f, head.Top - 2f);
        g.DrawLine(pen, cx + 1f, head.Top, cx + 2.2f, head.Top - 2f);
    }
}
