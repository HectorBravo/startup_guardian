using HectorBravo.StartupGuardian.State;

namespace HectorBravo.StartupGuardian.Forms;

/// <summary>App settings: VirusTotal API key. Stored in state.json.</summary>
public sealed class SettingsDialog : Form
{
    private readonly TextBox _txtKey = new() { UseSystemPasswordChar = true };
    private readonly AppState _state;

    public SettingsDialog(AppState state)
    {
        _state = state;
        Text = "Settings";
        Size = new Size(560, 240);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(12) };

        layout.Controls.Add(new Label { Text = "VirusTotal API key (optional)", AutoSize = true, Font = new Font("Segoe UI", 9, FontStyle.Bold) }, 0, 0);
        _txtKey.Dock = DockStyle.Fill;
        _txtKey.Text = state.VtApiKey;
        layout.Controls.Add(_txtKey, 0, 1);
        layout.Controls.Add(new Label
        {
            Text = "With a key, the VirusTotal column checks each file by SHA256 (rate-limited). Score resets when the file changes.\nGet a key at virustotal.com. Leave blank to disable VT checks.",
            AutoSize = true, ForeColor = Color.Gray, Font = new Font("Segoe UI", 8)
        }, 0, 2);

        var btns = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 45, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 5, 12, 8) };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 80 };
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Width = 80 };
        ok.Click += (_, _) => { _state.VtApiKey = _txtKey.Text.Trim(); };
        btns.Controls.AddRange(new Control[] { cancel, ok });

        Controls.Add(layout);
        Controls.Add(btns);
        AcceptButton = ok;
        CancelButton = cancel;
    }
}
