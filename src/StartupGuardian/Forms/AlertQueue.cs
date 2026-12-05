using HectorBravo.StartupGuardian.Models;
using HectorBravo.StartupGuardian.Monitors;

namespace HectorBravo.StartupGuardian.Forms;

public enum AlertAction { Allow, Disable, Delete, Reenable, Dismiss }

public sealed record AlertDecision(StartupItem Item, AlertAction Action);

/// <summary>
/// Manages multiple detection alerts as compact, non-modal WHITE cards stacked at the
/// bottom-right (no sound, no masking). New/Enabled cards offer Allow/Disable/Delete;
/// Disabled cards offer Re-enable/Dismiss. Each is resolved independently.
/// </summary>
public sealed class AlertQueue
{
    private readonly List<AlertCard> _cards = new();
    private const int CardW = 460;
    private const int CardH = 244;
    private const int Gap = 10;

    public event EventHandler<AlertDecision>? ItemResolved;
    public int Count => _cards.Count;

    public void Enqueue(Form owner, StartupItem item, MonitorChange kind)
    {
        var card = new AlertCard(item, kind);
        card.Resolved += (_, decision) => Resolve(card, decision);
        _cards.Add(card);
        Relayout();
        card.Show(owner);
        card.BringToFront();
    }

    private void Resolve(AlertCard card, AlertDecision decision)
    {
        _cards.Remove(card);
        try { card.Close(); card.Dispose(); } catch { }
        ItemResolved?.Invoke(this, decision);
        Relayout();
    }

    private void Relayout()
    {
        var area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 1024);
        for (int i = 0; i < _cards.Count; i++)
        {
            int fromBottom = _cards.Count - i; // newest at bottom; older stack upward
            var c = _cards[i];
            c.Location = new Point(
                area.Right - CardW - Gap,
                area.Bottom - CardH - Gap - (fromBottom - 1) * (CardH + Gap));
            c.SetPendingCount(_cards.Count);
        }
    }
}

/// <summary>A single compact, readable, white-background alert card (non-modal).</summary>
public sealed class AlertCard : Form
{
    public event EventHandler<AlertDecision>? Resolved;

    public AlertCard(StartupItem item, MonitorChange kind)
    {
        Text = "Startup Guardian";
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        StartPosition = FormStartPosition.Manual;
        Size = new Size(460, 244);
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Color.White;

        string title = kind switch
        {
            MonitorChange.New => "New startup item detected",
            MonitorChange.Enabled => "Startup item enabled",
            MonitorChange.Disabled => "Startup item disabled",
            _ => "Startup change detected",
        };
        Color header = kind switch
        {
            MonitorChange.Enabled => Color.FromArgb(46, 140, 67),
            MonitorChange.Disabled => Color.FromArgb(196, 138, 34),
            _ => Color.FromArgb(176, 32, 32),
        };

        var headerPanel = new Panel { Dock = DockStyle.Top, Height = 30, BackColor = header };
        headerPanel.Controls.Add(new Label
        {
            Text = title,
            Dock = DockStyle.Fill,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 10, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
        });

        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(14, 10, 14, 4) };
        body.Controls.Add(Row("Location:", item.LocationDisplay, 20), 0, 0);
        body.Controls.Add(Row("Name:", item.Name, 20), 0, 1);
        body.Controls.Add(Row("Description:", item.Description, 34), 0, 2);
        body.Controls.Add(Row("Command:", item.Command, 54), 0, 3);
        body.Controls.Add(Row("Image:", item.FileNotFound ? "not found" : item.ImagePath, 20), 0, 4);

        var btns = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6, 4, 12, 6) };
        if (kind == MonitorChange.Disabled)
        {
            var dismiss = new Button { Text = "Dismiss", Width = 96 };
            var reenable = new Button { Text = "Re-enable", Width = 96 };
            dismiss.Click += (_, _) => Resolved?.Invoke(this, new AlertDecision(item, AlertAction.Dismiss));
            reenable.Click += (_, _) => Resolved?.Invoke(this, new AlertDecision(item, AlertAction.Reenable));
            btns.Controls.AddRange(new Control[] { dismiss, reenable });
        }
        else
        {
            var del = new Button { Text = "Delete", Width = 84 };
            var disable = new Button { Text = "Disable", Width = 84 };
            var allow = new Button { Text = "Allow", Width = 84 };
            del.Click += (_, _) => Resolved?.Invoke(this, new AlertDecision(item, AlertAction.Delete));
            disable.Click += (_, _) => Resolved?.Invoke(this, new AlertDecision(item, AlertAction.Disable));
            allow.Click += (_, _) => Resolved?.Invoke(this, new AlertDecision(item, AlertAction.Allow));
            btns.Controls.AddRange(new Control[] { del, disable, allow });
        }

        Controls.Add(body);
        Controls.Add(headerPanel);
        Controls.Add(btns);
    }

    private static Panel Row(string label, string value, int h)
    {
        var p = new Panel { Dock = DockStyle.Fill, Height = h };
        p.Controls.Add(new Label { Text = label, AutoSize = true, Font = new Font("Segoe UI", 9, FontStyle.Bold), Location = new Point(0, 2) });
        p.Controls.Add(new Label
        {
            Text = value,
            Location = new Point(74, 2),
            Width = 360,
            Height = h - 4,
            Font = new Font("Segoe UI", 9),
            ForeColor = Color.FromArgb(20, 20, 20),
            Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right,
            AutoEllipsis = false,
        });
        return p;
    }

    public void SetPendingCount(int count)
        => Text = count > 1 ? $"Startup Guardian ({count} pending)" : "Startup Guardian";
}