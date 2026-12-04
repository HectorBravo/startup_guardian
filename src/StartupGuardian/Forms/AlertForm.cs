using HectorBravo.StartupGuardian.Helpers;
using HectorBravo.StartupGuardian.Models;

namespace HectorBravo.StartupGuardian.Forms;

public sealed class AlertForm : Form
{
    public AlertForm(StartupItem item)
    {
        Text = "Startup Guardian — New Item Detected";
        Size = new Size(550, 320);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;

        var panel = new Panel { Dock = DockStyle.Top, Height = 35, BackColor = Color.FromArgb(180, 30, 30) };
        var lblBanner = new Label { Text = "⚠ New startup item detected!", Dock = DockStyle.Fill, ForeColor = Color.White, Font = new Font("Segoe UI", 12, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter };
        panel.Controls.Add(lblBanner);

        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, Padding = new Padding(15, 10, 15, 5) };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var exePath = SignatureHelper.ExtractExePath(item.Command);
        var sig = SignatureHelper.Check(exePath);

        grid.Controls.Add(MakeLabel("Section:"), 0, 0);
        grid.Controls.Add(MakeValue(item.LocationDisplay), 1, 0);
        grid.Controls.Add(MakeLabel("Name:"), 0, 1);
        grid.Controls.Add(MakeValue(item.Name), 1, 1);
        grid.Controls.Add(MakeLabel("Value:"), 0, 2);
        var cmdBox = MakeValue(item.Command);
        cmdBox.AutoSize = false;
        cmdBox.Height = 50;
        grid.Controls.Add(cmdBox, 1, 2);
        grid.Controls.Add(MakeLabel("Signature:"), 0, 3);
        var sigLabel = new Label { Text = sig, AutoSize = true, ForeColor = sig == "Trusted" ? Color.Green : Color.DarkOrange };
        grid.Controls.Add(sigLabel, 1, 3);

        var btnPanel = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 50, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(10, 5, 10, 10) };
        var btnDelete = new Button { Text = "Delete", DialogResult = DialogResult.Abort, Width = 90 };
        var btnDisable = new Button { Text = "Disable", DialogResult = DialogResult.No, Width = 90 };
        var btnAllow = new Button { Text = "Allow", DialogResult = DialogResult.Yes, Width = 90 };
        btnPanel.Controls.AddRange(new Control[] { btnDelete, btnDisable, btnAllow });

        Controls.Add(grid);
        Controls.Add(panel);
        Controls.Add(btnPanel);
    }

    private static Label MakeLabel(string text) => new() { Text = text, Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft };
    private static Label MakeValue(string text) => new() { Text = text, Dock = DockStyle.Fill, AutoEllipsis = true, Font = new Font("Segoe UI", 9), TextAlign = ContentAlignment.MiddleLeft };
}
