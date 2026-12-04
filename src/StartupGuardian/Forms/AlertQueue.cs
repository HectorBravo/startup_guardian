using HectorBravo.StartupGuardian.Helpers;
using HectorBravo.StartupGuardian.Models;

namespace HectorBravo.StartupGuardian.Forms;

public enum AlertAction { Allow, Disable, Delete }

public sealed record AlertDecision(StartupItem Item, AlertAction Action);

/// <summary>
/// Manages multiple detection alerts as compact, non-modal cards stacked at the
/// bottom-right. No sound. New alerts do not mask pending ones — they stack. Each
/// is resolved independently (Allow/Disable/Delete).
/// </summary>
public sealed class AlertQueue
{
    private readonly List<AlertCard> _cards = new();
    private const int CardW = 430;
    private const int CardH = 178;
    private const int Gap = 10;

    public event EventHandler<AlertDecision>? ItemResolved;

    public int Count => _cards.Count;

    public void Enqueue(Form owner, StartupItem item)
    {
        var card = new AlertCard(item);
        card.Resolved += (s, decision) => Resolve(card, decision);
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
            // newest at the bottom; older stack upward
            int fromBottom = _cards.Count - i;
            var c = _cards[i];
            c.Location = new Point(
                area.Right - CardW - Gap,
                area.Bottom - CardH - Gap - (fromBottom - 1) * (CardH + Gap));
            c.SetPendingCount(_cards.Count);
        }
    }
}

/// <summary>A single compact alert card (non-modal, small).</summary>
public sealed class AlertCard : Form
{
    public event EventHandler<AlertDecision>? Resolved;

    public AlertCard(StartupItem item)
    {
        Text = "Startup Guardian";
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        StartPosition = FormStartPosition.Manual;
        Size = new Size(430, 178);
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = RowBg(item);

        var colorKind = item.Kind;
        string kindText = colorKind switch
        {
            PublisherKind.FileNotFound => "image not found",
            PublisherKind.NotVerified => "not verified",
            PublisherKind.Microsoft => "Microsoft",
            PublisherKind.Other => item.Publisher,
            _ => ""
        };

        var header = new Panel { Dock = DockStyle.Top, Height = 24, BackColor = Color.FromArgb(180, 30, 30) };
        var banner = new Label { Text = "New startup item detected", Dock = DockStyle.Fill, ForeColor = Color.White, Font = new Font("Segoe UI", 9, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter };
        header.Controls.Add(banner);

        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(10, 4, 10, 2) };
        body.Controls.Add(Line("Location:", item.LocationDisplay, 0), 0, 0);
        body.Controls.Add(Line("Name:", item.Name, 1), 0, 1);
        var cmd = Line("Value:", item.Command, 2);
        ((Label)cmd.Controls[1]).MaximumSize = new Size(410, 34);
        body.Controls.Add(cmd, 0, 2);
        body.Controls.Add(Line("Publisher:", kindText, 3), 0, 3);

        var btns = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6, 4, 8, 6) };
        var bDel = new Button { Text = "Delete", Width = 82 };
        var bDis = new Button { Text = "Disable", Width = 82 };
        var bAll = new Button { Text = "Allow", Width = 82 };
        bDel.Click += (_, _) => Resolved?.Invoke(this, new AlertDecision(item, AlertAction.Delete));
        bDis.Click += (_, _) => Resolved?.Invoke(this, new AlertDecision(item, AlertAction.Disable));
        bAll.Click += (_, _) => Resolved?.Invoke(this, new AlertDecision(item, AlertAction.Allow));
        btns.Controls.AddRange(new Control[] { bDel, bDis, bAll });

        Controls.Add(body);
        Controls.Add(header);
        Controls.Add(btns);
    }

    private static Panel Line(string label, string value, int _)
    {
        var p = new Panel { Dock = DockStyle.Fill, Height = 22 };
        var l = new Label { Text = label, AutoSize = true, Font = new Font("Segoe UI", 8, FontStyle.Bold), Location = new Point(0, 3) };
        var v = new Label { Text = value, AutoEllipsis = true, Location = new Point(66, 3), Width = 340, Font = new Font("Segoe UI", 8), Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top };
        p.Controls.Add(l);
        p.Controls.Add(v);
        return p;
    }

    public void SetPendingCount(int count)
    {
        Text = count > 1 ? $"Startup Guardian ({count} pending)" : "Startup Guardian";
    }

    private static Color RowBg(StartupItem it) => it.Kind switch
    {
        PublisherKind.FileNotFound => Color.FromArgb(255, 244, 204),
        PublisherKind.NotVerified => Color.FromArgb(255, 220, 220),
        PublisherKind.Microsoft => Color.FromArgb(220, 233, 255),
        PublisherKind.Other => Color.FromArgb(223, 245, 223),
        _ => Color.White,
    };
}
