using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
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
    private int _statusColIndex = -1;
    private int _titleColIndex = -1;
    private List<string> _visibleIds = new();
    // Header-click sorting state (task g): null = unsorted, else column Id + direction.
    private string? _sortColId;
    private bool _sortAsc = true;
    private readonly ToolTip _hoverTip = new() { InitialDelay = 350, ReshowDelay = 80, AutoPopDelay = 6000 };
    private readonly GuardianListView _list;

    /// <summary>Raised on double-click of a row (Edit).</summary>
    public event Action<StartupItem>? EditRequested;

    /// <summary>User clicked the status checkbox cell: (item, newEnabledState).
    /// MainForm applies the change (registry '!' prefix / service / task) and refreshes.</summary>
    public event Action<StartupItem, bool>? StatusToggleRequested;

    /// <summary>Column widths / order / visibility changed by the user — persist state.</summary>
    public event Action? LayoutChanged;

    // Legend swatch colors — identical to RowColor() values (MainForm's legend uses these).
    public static readonly Color LgMicrosoft = Color.FromArgb(220, 233, 255);
    public static readonly Color LgVerified = Color.FromArgb(223, 245, 223);
    public static readonly Color LgNotVerified = Color.FromArgb(255, 220, 220);
    public static readonly Color LgNotFound = Color.FromArgb(255, 244, 204);
    public static readonly Color LgQuotes = Color.FromArgb(255, 224, 178);

    public IReadOnlyList<StartupItem> Items => _items;
    public List<ColumnDef> Columns => _cols;

    public TabView(string key, string title)
    {
        Key = key;
        Page = new TabPage(title);
        _images = new ImageList { ImageSize = new Size(16, 16), ColorDepth = ColorDepth.Depth32Bit };
        _list = new GuardianListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            MultiSelect = false,
            HideSelection = false,
            OwnerDraw = true,
            AllowColumnReorder = true, // header drag-and-drop reorder (task h)
        };
        Lv = _list;
        // Owner-draw (DrawSubItem) needs the image list attached to the control; without
        // it the title icons never render (g).
        Lv.SmallImageList = _images;
        _icons = new IconHelper(_images);
        _list.HeaderRightClicked += ShowColumnMenu;
        _list.DoubleClick += (_, _) => { var it = SelectedItem; if (it != null) EditRequested?.Invoke(it); };
        _list.DrawColumnHeader += OnDrawColumnHeader;
        _list.ColumnClick += OnHeaderClicked;
        // IMPORTANT: do NOT subscribe DrawItem here. In Details+OwnerDraw mode a
        // DrawItem handler (even with DrawDefault=true) makes the control render
        // whole rows itself and suppresses every DrawSubItem event.
        _list.DrawSubItem += OnDrawSubItem;
        _list.MouseMove += OnMouseMove;
        _list.MouseDown += OnMouseDown;
        _list.MouseUp += (_, e) => { if (e.Button == MouseButtons.Left) SyncLayout(); };
        Page.Controls.Add(Lv);
    }

    /// <summary>Build ListView columns from persisted defs (order + visibility).</summary>
    public void BuildColumns(List<ColumnDef> cols)
    {
        _cols = cols;
        Lv.Columns.Clear();
        _vtColIndex = -1;
        _statusColIndex = -1;
        _titleColIndex = -1;
        _visibleIds = new List<string>();
        int idx = 0;
        foreach (var c in cols.Where(c => c.Visible))
        {
            Lv.Columns.Add(c.Header, c.Width);
            _visibleIds.Add(c.Id);
            if (c.Id == "virus") _vtColIndex = idx;
            if (c.Id == "status") _statusColIndex = idx;
            if (c.Id == "title") _titleColIndex = idx;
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

    /// <summary>Rebuild rows honoring filter, sort, column order, colors, and icons.</summary>
    public void Populate()
    {
        var visible = _cols.Where(c => c.Visible).ToList();
        if (visible.Count == 0) return;

        IEnumerable<StartupItem> rows = _items.Where(Matches);
        if (!string.IsNullOrEmpty(_sortColId))
        {
            var sid = _sortColId!;
            rows = _sortAsc
                ? rows.OrderBy(x => Cell(x, sid), StringComparer.OrdinalIgnoreCase)
                : rows.OrderByDescending(x => Cell(x, sid), StringComparer.OrdinalIgnoreCase);
        }

        Lv.BeginUpdate();
        Lv.Items.Clear();
        foreach (var it in rows)
        {
            // Icons are owner-drawn inside the Title cell (DrawTitleCell), so the
            // ListView's built-in column-0 image is NOT used — the icon follows the
            // Title column wherever the user places it (task d).
            var lvi = new ListViewItem(Cell(it, visible[0].Id))
            {
                BackColor = RowColor(it),
                Tag = it,
            };
            for (int i = 1; i < visible.Count; i++)
                lvi.SubItems.Add(Cell(it, visible[i].Id));
            Lv.Items.Add(lvi);
        }
        Lv.EndUpdate();
        ApplyWidthPolicy(visible);
    }

    /// <summary>
    /// First run (WidthSet=false): auto-fit the column to its widest cell (capped),
    /// then store the measured width. Later runs: apply the stored width verbatim so
    /// user resizes survive restarts (task g).
    /// </summary>
    private void ApplyWidthPolicy(List<ColumnDef> visible)
    {
        // Never auto-fit against an EMPTY list — that would lock every column to
        // header-only width (the "columns shrink" bug) until items arrive.
        if (Lv.Items.Count == 0) return;
        for (int i = 0; i < Lv.Columns.Count && i < visible.Count; i++)
        {
            var def = visible[i];
            var col = Lv.Columns[i];
            if (def.WidthSet)
            {
                col.Width = def.Width;
                continue;
            }
            col.AutoResize(ColumnHeaderAutoResizeStyle.ColumnContent);
            int minHeader = def.Header.Length * 7 + 24; // keep the header caption visible
            col.Width = Math.Min(620, Math.Max(col.Width, minHeader));
            if (def.Id == "title") col.Width += 22; // room for the owner-drawn icon
            def.Width = col.Width;
            def.WidthSet = true;
        }
    }

    /// <summary>
    /// Autoruns row color by publisher state, in priority order (task d):
    /// File not found > Not verified > Needs quotes > Microsoft > Verified.
    /// </summary>
    public static Color RowColor(StartupItem it) => it.Kind switch
    {
        PublisherKind.FileNotFound => Color.FromArgb(255, 244, 204), // yellow
        PublisherKind.NotVerified => Color.FromArgb(255, 220, 220),  // red/salmon
        _ when it.NeedsQuotes => Color.FromArgb(255, 224, 178),      // orange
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
        "whitelist" => it.Whitelisted ? "Yes" : "",
        "startmode" => it.StartMode,
        "user" => it.LogOnUser,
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
        if (e.ColumnIndex == _statusColIndex) { DrawStatusCell(e); return; }
        if (e.ColumnIndex == _titleColIndex) { DrawTitleCell(e); return; }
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
    {
        if (IsOverVtLink(e.Location))
        {
            Lv.Cursor = Cursors.Hand;
            SetHoverTip("Opens VirusTotal in your external browser to verify this file hash");
            return;
        }
        Lv.Cursor = Cursors.Default;
        var it = Lv.HitTest(e.Location).Item?.Tag as StartupItem;
        // The color legend was removed: explain the hovered row's color here (a/d).
        // The tooltip is only re-set when the TEXT changes — re-calling SetToolTip on
        // every mouse move re-arms the initial delay and the tip never appears (a).
        string? tip = it switch
        {
            null => null,
            _ when it.Kind == PublisherKind.FileNotFound => "File not found: the referenced image file no longer exists on disk.",
            _ when it.Kind == PublisherKind.NotVerified => "Not verified: the publisher signature could not be verified. Review before enabling.",
            _ when it.NeedsQuotes => "Needs quotes: image path contains spaces but is NOT quoted in the command. Edit the entry and wrap the path in quotation marks.",
            _ when it.Kind == PublisherKind.Microsoft => "Signed by Microsoft: publisher signature verified as Microsoft.",
            _ when it.Kind == PublisherKind.Other => "Signed: valid digital signature from a verified third-party publisher.",
            _ => null,
        };
        if (it?.Whitelisted == true)
            tip = (tip == null ? "" : tip + " ") + "Whitelisted: change alerts for this item are suppressed.";
        SetHoverTip(tip);
    }

    private string? _lastTipText;
    private void SetHoverTip(string? text)
    {
        if (string.Equals(text ?? "", _lastTipText ?? "", StringComparison.Ordinal)) return; // keep the pending show-timer
        _lastTipText = text;
        _hoverTip.SetToolTip(Lv, string.IsNullOrEmpty(text) ? null : text);
    }

    /// <summary>Value of the sub-item under the last right-click (h: "Copy cell value").</summary>
    public string? LastRightClickCellValue { get; private set; }

    private void OnMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right)
        {
            // (h) remember the exact cell under the cursor for Copy cell value.
            var info = Lv.HitTest(e.Location);
            LastRightClickCellValue = info.Item != null ? info.SubItem?.Text : null;
            return;
        }
        if (e.Button != MouseButtons.Left) return;
        if (IsOverStatusCell(e.Location, out var sItem))
        {
            StatusToggleRequested?.Invoke(sItem, !sItem.IsEnabled);
            return;
        }
        if (!IsOverVtLink(e.Location, out var item) || item == null) return;
        var url = !string.IsNullOrEmpty(item.VtReportUrl)
            ? item.VtReportUrl
            : $"https://www.virustotal.com/gui/file/{item.FileHash}";
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }

    private bool IsOverStatusCell(Point p, out StartupItem item)
    {
        item = null!;
        if (_statusColIndex < 0) return false;
        var info = Lv.HitTest(p);
        if (info.Item == null) return false;
        if (info.Item.SubItems.IndexOf(info.SubItem) != _statusColIndex) return false;
        item = info.Item.Tag as StartupItem ?? null!;
        return item != null;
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

    // ---- Layout persistence: widths + header drag reorder (tasks g, h) ----

    /// <summary>Copy the ListView's current widths/order back into the persisted defs.</summary>
    private void SyncLayout()
    {
        var visible = _cols.Where(c => c.Visible).ToList();
        if (Lv.Columns.Count != visible.Count) return;
        bool changed = false;
        for (int i = 0; i < Lv.Columns.Count; i++)
        {
            var def = visible.FirstOrDefault(d => d.Header == Lv.Columns[i].Text);
            if (def == null) continue;
            if (def.Width != Lv.Columns[i].Width)
            {
                def.Width = Lv.Columns[i].Width;
                def.WidthSet = true;
                changed = true;
            }
        }
        var reordered = new List<ColumnDef>();
        for (int i = 0; i < Lv.Columns.Count; i++)
        {
            var def = visible.FirstOrDefault(d => d.Header == Lv.Columns[i].Text);
            if (def != null) reordered.Add(def);
        }
        if (reordered.Count == visible.Count &&
            !reordered.Select(d => d.Id).SequenceEqual(visible.Select(d => d.Id)))
        {
            var hidden = _cols.Where(c => !c.Visible).ToList();
            _cols.Clear();          // in-place: same List instance stored in AppState
            _cols.AddRange(reordered);
            _cols.AddRange(hidden);
            changed = true;
        }
        if (changed) LayoutChanged?.Invoke();
    }

    /// <summary>Column show/hide menu, opened by right-clicking the header band.</summary>
    private void ShowColumnMenu(Point clientPt)
    {
        var menu = new ContextMenuStrip();
        foreach (var def in _cols)
        {
            var mi = new ToolStripMenuItem(def.Header) { Checked = def.Visible, CheckOnClick = true };
            mi.Click += (_, _) =>
            {
                // Capture the user's live widths/order BEFORE rebuilding, so
                // toggling a column never shrinks the others (task a).
                SyncLayout();
                def.Visible = mi.Checked;
                if (_cols.All(c => !c.Visible)) { def.Visible = true; mi.Checked = true; }
                BuildColumns(_cols);
                Populate();
                LayoutChanged?.Invoke();
            };
            menu.Items.Add(mi);
        }
        menu.Show(Lv, clientPt);
    }

    // ---- Header sorting (task g): click cycles asc -> desc -> unsorted ----

    private void OnHeaderClicked(object? sender, ColumnClickEventArgs e)
    {
        if (e.Column < 0 || e.Column >= _visibleIds.Count) return;
        var id = _visibleIds[e.Column];
        if (_sortColId != id) { _sortColId = id; _sortAsc = true; }
        else if (_sortAsc) _sortAsc = false;
        else _sortColId = null;
        Populate();
    }

    private void OnDrawColumnHeader(object? sender, DrawListViewColumnHeaderEventArgs e)
    {
        e.DrawDefault = false;
        var g = e.Graphics;
        using (var b = new SolidBrush(SystemColors.Control)) g.FillRectangle(b, e.Bounds);
        using (var p = new Pen(SystemColors.ControlDark))
            g.DrawLine(p, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right - 1, e.Bounds.Bottom - 1);

        int tx = e.Bounds.Left + 4;
        bool sorted = e.ColumnIndex >= 0 && e.ColumnIndex < _visibleIds.Count
                      && _visibleIds[e.ColumnIndex] == _sortColId;
        if (sorted)
        {
            DrawSortArrow(g, new Rectangle(e.Bounds.Left + 3, e.Bounds.Top + (e.Bounds.Height - 9) / 2, 9, 9), _sortAsc);
            tx += 14;
        }
        string headerText = e.ColumnIndex >= 0 && e.ColumnIndex < Lv.Columns.Count
            ? Lv.Columns[e.ColumnIndex].Text
            : "";
        TextRenderer.DrawText(g, headerText, e.Font ?? Lv.Font,
            new Rectangle(tx, e.Bounds.Top, Math.Max(1, e.Bounds.Width - (tx - e.Bounds.Left) - 4), e.Bounds.Height),
            SystemColors.ControlText,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
    }

    private static void DrawSortArrow(Graphics g, Rectangle r, bool asc)
    {
        using var b = new SolidBrush(Color.FromArgb(70, 70, 70));
        PointF[] pts = asc
            ? new[] { new PointF(r.Left + r.Width / 2f, r.Top), new PointF(r.Right, r.Bottom), new PointF(r.Left, r.Bottom) }
            : new[] { new PointF(r.Left, r.Top), new PointF(r.Right, r.Top), new PointF(r.Left + r.Width / 2f, r.Bottom) };
        g.FillPolygon(b, pts);
    }

    // ---- Owner-drawn cells: status checkbox + title icon (tasks c, d) ----

    /// <summary>Status cell (e): a real ON/OFF toggle icon — green pill with the knob
    /// right when enabled, grey pill with the knob left when disabled. Clicking toggles.</summary>
    private void DrawStatusCell(DrawListViewSubItemEventArgs e)
    {
        e.DrawDefault = false;
        e.DrawBackground();
        var it = e.Item.Tag as StartupItem;
        if (it == null) return;
        var g = e.Graphics;
        const int w = 28, h = 15;
        var r = new Rectangle(e.Bounds.Left + 8, e.Bounds.Top + (e.Bounds.Height - h) / 2, w, h);
        var sm = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = RoundedRect(r, h / 2))
        using (var b = new SolidBrush(it.IsEnabled ? Color.FromArgb(34, 158, 74) : Color.FromArgb(176, 176, 176)))
            g.FillPath(b, path);
        int knob = h - 5;
        int kx = it.IsEnabled ? r.Right - knob - 2 : r.X + 2;
        using (var kb = new SolidBrush(Color.White))
            g.FillEllipse(kb, kx, r.Y + 2, knob, knob);
        g.SmoothingMode = sm;
    }

    /// <summary>Title cell: the process icon drawn immediately before the name text.</summary>
    private void DrawTitleCell(DrawListViewSubItemEventArgs e)
    {
        e.DrawDefault = false;
        e.DrawBackground();
        var it = e.Item.Tag as StartupItem;
        if (it == null) { e.DrawDefault = true; return; }
        var g = e.Graphics;
        var r = e.Bounds;
        int iconW = 0;
        int idx = _icons.GetIndex(it.IconPath);
        if (idx >= 0 && idx < _images.Images.Count)
        {
            var img = _images.Images[idx];
            g.DrawImage(img, r.Left + 4, r.Top + (r.Height - img.Height) / 2, img.Width, img.Height);
            iconW = img.Width + 10; // (g) clear gap between the icon and the title text
        }
        var font = e.Item.UseItemStyleForSubItems ? e.Item.Font : e.SubItem.Font;
        var fore = e.Item.Selected ? SystemColors.HighlightText : SystemColors.WindowText;
        TextRenderer.DrawText(g, it.Name, font,
            new Rectangle(r.Left + iconW, r.Top, Math.Max(1, r.Width - iconW), r.Height),
            fore, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
    }

    private static GraphicsPath RoundedRect(Rectangle r, int radius)
    {
        int d = radius * 2;
        var p = new GraphicsPath();
        p.AddArc(r.Left, r.Top, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    /// <summary>
    /// ListView subclass that intercepts WM_CONTEXTMENU when the right-click lands on the
    /// column-header band, so the column menu opens there instead of the row menu.
    /// The band is measured from the REAL header control (LVM_GETHEADER) so it stays
    /// correct even when the list is empty (task f). Double buffering kills the
    /// resize/repaint flicker (task h).
    /// </summary>
    private sealed class GuardianListView : ListView
    {
        private const int LVM_GETHEADER = 0x101F;
        private const int WM_CONTEXTMENU = 0x007B;

        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wp, IntPtr lp);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT r);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        public event Action<Point>? HeaderRightClicked;

        public GuardianListView()
        {
            // Smooth repaint while resizing columns / hovering (task h).
            typeof(Control).GetProperty("DoubleBuffered",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .SetValue(this, true);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_CONTEXTMENU)
            {
                long lp = m.LParam;
                int x = unchecked((short)(lp & 0xFFFF));
                int y = unchecked((short)((lp >> 16) & 0xFFFF));
                if (x != -1 || y != -1)
                {
                    var pt = PointToClient(new Point(x, y));
                    if (pt.Y < HeaderBand())
                    {
                        HeaderRightClicked?.Invoke(pt);
                        return; // swallow — no row menu on the header
                    }
                }
            }
            base.WndProc(ref m);
        }

        /// <summary>Header band height in client coords, from the real header control.</summary>
        private int HeaderBand()
        {
            try
            {
                IntPtr hHeader = SendMessage(Handle, LVM_GETHEADER, IntPtr.Zero, IntPtr.Zero);
                if (hHeader != IntPtr.Zero && GetWindowRect(hHeader, out RECT hr) && GetWindowRect(Handle, out RECT lr))
                {
                    int h = hr.Bottom - hr.Top;
                    if (h > 4) return h;
                }
            }
            catch { }
            return Items.Count > 0 ? Items[0].Bounds.Top : (int)(Font.Height * 1.6);
        }
    }
}
