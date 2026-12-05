using System.Diagnostics;
using HectorBravo.StartupGuardian.State;

namespace HectorBravo.StartupGuardian.Forms;

/// <summary>App settings: general behavior + VirusTotal API key. Stored in state.json.</summary>
public sealed class SettingsDialog : Form
{
    private const string GetKeyUrl = "https://www.virustotal.com/gui/my-apikey";
    private readonly TextBox _txtKey = new() { UseSystemPasswordChar = true };
    private readonly CheckBox _startMin = new()
    {
        Text = "Start minimized to the system tray (no visible window on launch)",
        AutoSize = true,
        Font = new Font("Segoe UI", 9),
    };

    public SettingsDialog(AppState state)
    {
        Text = "Settings";
        ClientSize = new Size(560, 380);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;

        Controls.Add(new Label
        {
            Text = "General",
            AutoSize = true,
            Font = new Font("Segoe UI", 9, FontStyle.Bold),
            Location = new Point(14, 12),
        });
        _startMin.SetBounds(20, 34, 520, 24);
        _startMin.Checked = state.StartMinimized;
        Controls.Add(_startMin);

        Controls.Add(new Label
        {
            Text = "VirusTotal API key (optional)",
            AutoSize = true,
            Font = new Font("Segoe UI", 9, FontStyle.Bold),
            Location = new Point(14, 74),
        });

        _txtKey.SetBounds(14, 98, 532, 24);
        _txtKey.Text = state.VtApiKey;
        Controls.Add(_txtKey);

        Controls.Add(new Label
        {
            Text = "With a key you can run VirusTotal lookups on individual files. Lookups are NEVER automatic - " +
                   "right-click an item and choose \"Check on VirusTotal\". Each result is cached per file and " +
                   "reused until that file's SHA256 changes.\r\n\r\n" +
                   "Free API keys are limited to:\r\n" +
                   "    -  4 lookups per minute\r\n" +
                   "    -  500 lookups per day\r\n" +
                   "    -  15,500 lookups per month\r\n\r\n" +
                   "Get or reset your key using the link below.",
            AutoSize = false,
            ForeColor = Color.Gray,
            Font = new Font("Segoe UI", 8.5f),
            Bounds = new Rectangle(14, 134, 532, 168),
        });

        var link = new LinkLabel
        {
            Text = GetKeyUrl,
            AutoSize = true,
            Font = new Font("Segoe UI", 9),
            Location = new Point(14, 308),
        };
        link.LinkClicked += (_, _) => { try { Process.Start(new ProcessStartInfo(GetKeyUrl) { UseShellExecute = true }); } catch { } };
        Controls.Add(link);

        var btns = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 45, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 5, 14, 8) };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 80 };
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Width = 80 };
        ok.Click += (_, _) => { state.VtApiKey = _txtKey.Text.Trim(); state.StartMinimized = _startMin.Checked; };
        btns.Controls.AddRange(new Control[] { cancel, ok });
        Controls.Add(btns);
        AcceptButton = ok;
        CancelButton = cancel;
    }
}
