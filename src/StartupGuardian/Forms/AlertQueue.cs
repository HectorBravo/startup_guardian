using HectorBravo.StartupGuardian.Models;
using HectorBravo.StartupGuardian.Monitors;

namespace HectorBravo.StartupGuardian.Forms;

public enum AlertAction { Allow, Disable, Delete, Reenable, Dismiss, Whitelist }

public sealed record AlertDecision(StartupItem Item, AlertAction Action, DateTime DetectedAt);

/// <summary>
/// SterJo-style alert queue: ONE card visible at a time; when the user resolves the
/// current one the next queued alert appears automatically (task g). White, roomy and
/// readable: app icon, section, name, value, signature status, detection time,
/// old-vs-new value for modifications, and a Whitelist button for tasks/services.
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
    }

    /// <summary>Show the next queued alert, if any and none is currently visible.</summary>
    public void Pump()
    {
        if (_owner == null || _owner.IsDisposed) return;
        ShowNext();
    }

    private void ShowNext()
    {
        if (_owner == null || _owner.IsDisposed || _current != null || _queue.Count == 0) return;
        var p = _queue.Dequeue();
        var card = new AlertCard(p, Resolve);
        _current = card;
        card.Show(_owner);
        card.BringToFront();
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

/// <summary>A single SterJo-style alert card: white background, readable rows, timestamp.</summary>
public sealed class AlertCard : Form
{
    private const string TsFormat = "dd MMMM yyyy HH:mm:ss"; // task h format

    public AlertCard(AlertQueue.PendingAlert p, Action<AlertCard, AlertDecision> onResolve)
    {
        Text = "Startup Guardian";
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(580, 330);
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Color.White;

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

        var header = new Panel { Dock = DockStyle.Top, Height = 34, BackColor = headerColor };
        header.Controls.Add(new Label
        {
            Text = title,
            Dock = DockStyle.Fill,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 11, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
        });

        var tsLabel = new Label
        {
            Text = "Detected: " + p.DetectedAt.ToString(TsFormat),
            Dock = DockStyle.Top,
            Height = 26,
            ForeColor = Color.FromArgb(90, 90, 90),
            Font = new Font("Segoe UI", 8.25f),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(16, 4, 0, 0),
        };

        var body = new Panel { Dock = DockStyle.Fill };

        // App icon, top-right (SterJo style).
        var pic = new PictureBox
        {
            Size = new Size(40, 40),
            SizeMode = PictureBoxSizeMode.Zoom,
            Location = new Point(ClientSize.Width - 60, 10),
        };
        try
        {
            var iconPath = item.IconPath ?? item.ImagePath;
            if (!string.IsNullOrEmpty(iconPath) && File.Exists(iconPath))
                pic.Image = Icon.ExtractAssociatedIcon(iconPath)?.ToBitmap();
        }
        catch { }
        body.Controls.Add(pic);

        string section = item.LocationDisplay;
        if (item.IsTask && item.TaskPath != null) section += "  (" + item.TaskPath + ")";
        else if (item.IsService && item.ServiceName != null) section += "  (" + item.ServiceName + ")";

        int y = 12;
        y = AddRow(body, "Section:", section, ref y);
        y = AddRow(body, "Name:", item.Name, ref y);
        if (p.Kind == MonitorChange.Modified && !string.IsNullOrEmpty(p.PreviousValue))
        {
            y = AddRow(body, "Previous:", p.PreviousValue, ref y, Color.FromArgb(160, 60, 0));
            y = AddRow(body, "Current:", item.Command, ref y, Color.FromArgb(0, 90, 0));
        }
        else
        {
            y = AddRow(body, "Value:", item.Command, ref y);
        }
        if (!string.IsNullOrEmpty(item.Description))
            y = AddRow(body, "Description:", item.Description, ref y);


        string sigText; Color sigColor;
        if (item.FileNotFound) { sigText = "File not found"; sigColor = Color.FromArgb(150, 120, 0); }
        else if (item.IsVerified) { sigText = "Trusted" + (item.Kind == PublisherKind.Microsoft ? " (Microsoft)" : ""); sigColor = Color.FromArgb(0, 140, 0); }
        else { sigText = "Not verified"; sigColor = Color.FromArgb(190, 30, 30); }

        body.Controls.Add(new Label
        {
            Text = "Digital Signature:  " + sigText,
            AutoSize = true,
            Location = new Point(92, y + 6),
            Font = new Font("Segoe UI", 9, FontStyle.Bold),
            ForeColor = sigColor,
        });

        var btns = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 54,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(6, 8, 16, 10),
        };
        Button MakeBtn(string text, AlertAction action, Color? color = null)
        {
            var b = new Button { Text = text, Width = 100, Height = 30, Margin = new Padding(4, 0, 0, 0) };
            if (color != null) { b.BackColor = color.Value; b.ForeColor = Color.White; b.FlatStyle = FlatStyle.Flat; }
            b.Click += (_, _) => onResolve(this, new AlertDecision(item, action, p.DetectedAt));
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

        Controls.Add(body);
        Controls.Add(tsLabel);
        Controls.Add(header);
        Controls.Add(btns);

        var area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 1024);
        Location = new Point(area.Right - Width - 12, area.Bottom - Height - 12);
    }

    private static int AddRow(Panel parent, string label, string value, ref int y, Color? valueColor = null)
    {
        parent.Controls.Add(new Label
        {
            Text = label,
            AutoSize = true,
            Location = new Point(16, y + 2),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(40, 40, 40),
        });
        parent.Controls.Add(new Label
        {
            Text = value,
            Location = new Point(92, y),
            AutoSize = true,
            MaximumSize = new Size(410, 0), // wrap long values instead of clipping
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = valueColor ?? Color.FromArgb(10, 10, 10),
        });
        y += 26;
        return y;
    }
}
