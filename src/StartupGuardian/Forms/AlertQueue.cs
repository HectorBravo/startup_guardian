using HectorBravo.StartupGuardian.Models;
using HectorBravo.StartupGuardian.Monitors;

namespace HectorBravo.StartupGuardian.Forms;

public enum AlertAction { Allow, Disable, Delete, Reenable, Dismiss, Whitelist }

public sealed record AlertDecision(StartupItem Item, AlertAction Action, DateTime DetectedAt);

/// <summary>
/// SterJo-style alert queue: ONE card visible at a time; when the user resolves the
/// current one the next queued alert appears automatically (task g). The header badge
/// shows how many alerts are pending (task r).
/// </summary>
public sealed class AlertQueue
{
    private readonly Queue<PendingAlert> _queue = new();
    private AlertCard? _current;
    private Form? _owner;

    public event EventHandler<AlertDecision>? ItemResolved;
    public int Count => _queue.Count + (_current == null ? 0 : 1);

    public void Enqueue(Form owner, StartupItem item, MonitorChange kind, string? previousValue = null)
    {
        _owner = owner;
        _queue.Enqueue(new PendingAlert(item, kind, previousValue, DateTime.Now));
        ShowNext();
        _current?.SetPending(_queue.Count);
    }

    /// <summary>Show the next queued alert, if any and none is currently visible.</summary>
    public void Pump() => ShowNext();

    private void ShowNext()
    {
        if (_owner == null || _owner.IsDisposed || _current != null || _queue.Count == 0) return;
        var p = _queue.Dequeue();
        var card = new AlertCard(p, Resolve);
        _current = card;
        card.Show(_owner);
        card.BringToFront();
        card.SetPending(_queue.Count);
    }

    private void Resolve(AlertCard card, AlertDecision decision)
    {
        if (_current == card) _current = null;
        try { card.Close(); card.Dispose(); } catch { }
        ItemResolved?.Invoke(this, decision);
        ShowNext(); // task g: next alert only after the current one is resolved
    }

    public sealed record PendingAlert(StartupItem Item, MonitorChange Kind, string? PreviousValue, DateTime DetectedAt);
}

/// <summary>A compact SterJo-style alert card: readable rows, signature right-aligned
/// above a gray button strip, pending badge in the title bar (k, l, q, r).</summary>
public sealed partial class AlertCard : Form
{
    private const string TsFormat = "dd MMMM yyyy HH:mm:ss"; // task h format
    private const int W = 520;

    private readonly Label _badge = new();

    public AlertCard(AlertQueue.PendingAlert p, Action<AlertCard, AlertDecision> onResolve)
    {
        var item = p.Item;
        string title = p.Kind switch
        {
            MonitorChange.New => "New startup item detected!",
            MonitorChange.Enabled => "Startup item enabled!",
            MonitorChange.Disabled => "Startup item disabled!",
            MonitorChange.Modified => "Startup item modified!",
            _ => "Startup change detected!",
        };
        Color headerColor = p.Kind switch
        {
            MonitorChange.Enabled => Color.FromArgb(46, 140, 67),
            MonitorChange.Disabled => Color.FromArgb(196, 138, 34),
            MonitorChange.Modified => Color.FromArgb(180, 90, 20),
            _ => Color.FromArgb(190, 30, 30),
        };

        Text = "Startup Guardian";
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Color.White;

        var header = new Panel { Dock = DockStyle.Top, Height = 32, BackColor = headerColor };
        header.Controls.Add(new Label
        {
            Text = title,
            Dock = DockStyle.Fill,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
        });
        // (r) pending badge over the header's right edge.
        _badge.Dock = DockStyle.Right;
        _badge.Width = 92;
        _badge.TextAlign = ContentAlignment.MiddleRight;
        _badge.ForeColor = Color.White;
        _badge.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        _badge.Padding = new Padding(0, 0, 10, 0);
        header.Controls.Add(_badge);

        var tsLabel = new Label
        {
            Text = "Detected: " + p.DetectedAt.ToString(TsFormat),
            Dock = DockStyle.Top,
            Height = 22,
            ForeColor = Color.FromArgb(90, 90, 90),
            Font = new Font("Segoe UI", 8.25f),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(14, 3, 0, 0),
        };

        var btns = BuildButtons(p, item, onResolve);   // gray SterJo-style strip (l)
        var sigPanel = BuildSignatureRow(item);        // (k) right-aligned above the buttons
        var body = new Panel { Dock = DockStyle.Fill };

        int y = 6;
        string section = item.LocationDisplay;
        if (item.IsTask && item.TaskPath != null) section += "  (" + item.TaskPath + ")";
        else if (item.IsService && item.ServiceName != null) section += "  (" + item.ServiceName + ")";

        y = AddRow(body, "Section:", section, ref y);
        y = AddRow(body, "Name:", item.Name, ref y);
        if (p.Kind == MonitorChange.Modified && !string.IsNullOrEmpty(p.PreviousValue))
        {
            y = AddRow(body, "Previous:", p.PreviousValue!, ref y, Color.FromArgb(160, 60, 0));
            y = AddRow(body, "Current:", item.Command, ref y, Color.FromArgb(0, 90, 0));
        }
        else
        {
            y = AddRow(body, "Value:", item.Command, ref y);
        }
        if (!string.IsNullOrEmpty(item.Description))
            y = AddRow(body, "Description:", item.Description, ref y);

        // App icon top-right, clear of the wrapped text column.
        var pic = new PictureBox
        {
            Size = new Size(34, 34),
            SizeMode = PictureBoxSizeMode.Zoom,
            Location = new Point(W - 50, 4),
        };
        try
        {
            var iconPath = item.IconPath ?? item.ImagePath;
            if (!string.IsNullOrEmpty(iconPath) && File.Exists(iconPath))
                pic.Image = Icon.ExtractAssociatedIcon(iconPath)?.ToBitmap();
        }
        catch { }
        body.Controls.Add(pic);

        // (k) height follows content — no fixed dead space.
        int needed = y + 2 + sigPanel.Height + btns.Height + header.Height + tsLabel.Height + 8;
        ClientSize = new Size(W, Math.Min(needed, 340));

        Controls.Add(body);
        Controls.Add(sigPanel);
        Controls.Add(tsLabel);
        Controls.Add(header);
        Controls.Add(btns);

        var area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 1024);
        Location = new Point(area.Right - Width - 12, area.Bottom - Height - 12);
    }

    /// <summary>(r) Show how many further alerts are queued.</summary>
    public void SetPending(int count)
    {
        _badge.Text = count > 0 ? "+" + count + " pending" : "";
        Text = count > 0 ? $"Startup Guardian (+{count})" : "Startup Guardian";
    }

    /// <summary>(l) Gray SterJo-style bottom strip with the action buttons.</summary>
    private static FlowLayoutPanel BuildButtons(AlertQueue.PendingAlert p, StartupItem item, Action<AlertCard, AlertDecision> onResolve)
    {
        var btns = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 48,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(6, 8, 14, 8),
            BackColor = Color.FromArgb(240, 240, 240),
        };
        Button MakeBtn(string text, AlertAction action, Color? color = null)
        {
            var b = new Button { Text = text, Width = 92, Height = 28, Margin = new Padding(4, 0, 0, 0) };
            if (color != null) { b.BackColor = color.Value; b.ForeColor = Color.White; b.FlatStyle = FlatStyle.Flat; }
            b.Click += (_, _) => onResolve((AlertCard)b.FindForm()!, new AlertDecision(item, action, p.DetectedAt));
            return b;
        }
        if (p.Kind == MonitorChange.Disabled)
        {
            btns.Controls.Add(MakeBtn("Dismiss", AlertAction.Dismiss));
            btns.Controls.Add(MakeBtn("Re-enable", AlertAction.Reenable, Color.FromArgb(46, 140, 67)));
        }
        else
        {
            btns.Controls.Add(MakeBtn("Delete", AlertAction.Delete));
            btns.Controls.Add(MakeBtn("Disable", AlertAction.Disable));
            btns.Controls.Add(MakeBtn("Allow", AlertAction.Allow, Color.FromArgb(46, 140, 67)));
            if (item.IsTask || item.IsService) // task j: whitelist from the alert itself
                btns.Controls.Add(MakeBtn("Whitelist", AlertAction.Whitelist, Color.FromArgb(90, 110, 190)));
        }
        return btns;
    }

    /// <summary>(k) Digital signature status, right-aligned, just above the buttons.</summary>
    private static Panel BuildSignatureRow(StartupItem item)
    {
        string sigText; Color sigColor;
        if (item.FileNotFound) { sigText = "File not found"; sigColor = Color.FromArgb(150, 120, 0); }
        else if (item.IsVerified) { sigText = "Trusted" + (item.Kind == PublisherKind.Microsoft ? " (Microsoft)" : ""); sigColor = Color.FromArgb(0, 140, 0); }
        else { sigText = "Not verified"; sigColor = Color.FromArgb(190, 30, 30); }

        var p = new Panel { Dock = DockStyle.Bottom, Height = 26, BackColor = Color.White };
        p.Controls.Add(new Label
        {
            Text = "Digital Signature:  " + sigText,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            Font = new Font("Segoe UI", 9, FontStyle.Bold),
            ForeColor = sigColor,
            Padding = new Padding(0, 0, 16, 0),
        });
        return p;
    }

    /// <summary>(q) Row height follows the wrapped text so nothing overlaps or clips.</summary>
    private static int AddRow(Panel parent, string label, string value, ref int y, Color? valueColor = null)
    {
        var font = new Font("Segoe UI", 9f);
        parent.Controls.Add(new Label
        {
            Text = label,
            AutoSize = true,
            Location = new Point(14, y + 1),
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = Color.FromArgb(40, 40, 40),
        });
        const int valueW = 396;
        int textH = TextRenderer.MeasureText(value, font, new Size(valueW, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
        parent.Controls.Add(new Label
        {
            Text = value,
            Location = new Point(90, y),
            Size = new Size(valueW, textH),
            Font = font,
            ForeColor = valueColor ?? Color.FromArgb(10, 10, 10),
        });
        y += textH + 5;
        return y;
    }
}
