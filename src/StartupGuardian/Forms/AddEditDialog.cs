using HectorBravo.StartupGuardian.Models;

namespace HectorBravo.StartupGuardian.Forms;

public sealed class AddEditDialog : Form
{
    private readonly TextBox _txtName = new();
    private readonly TextBox _txtCommand = new();
    private readonly ComboBox _cmbLocation = new();
    private readonly TextBox _txtComment = new();
    private readonly CheckBox _chkEnabled = new() { Text = "Enabled", Checked = true, Dock = DockStyle.Left };

    public string ItemName => _txtName.Text.Trim();
    public string ItemCommand => _txtCommand.Text.Trim();
    public string ItemComment => _txtComment.Text.Trim();
    public LocationKind SelectedLocation
    {
        get
        {
            if (_cmbLocation.SelectedItem is KeyValuePair<string, LocationKind> kvp)
                return kvp.Value;
            return LocationKind.RegistryUserRun;
        }
    }

    public AddEditDialog()
    {
        Text = "Add Startup Program";
        Size = new Size(550, 260);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 6, Padding = new Padding(12) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        layout.Controls.Add(MakeLabel("Title:"), 0, 0);
        layout.Controls.Add(_txtName, 1, 0);
        layout.Controls.Add(MakeLabel("Command:"), 0, 1);
        layout.Controls.Add(_txtCommand, 1, 1);
        layout.Controls.Add(MakeLabel("Location:"), 0, 2);
        layout.Controls.Add(_cmbLocation, 1, 2);
        layout.Controls.Add(MakeLabel("Comment:"), 0, 3);
        layout.Controls.Add(_txtComment, 1, 3);
        layout.Controls.Add(new Label(), 0, 4);
        layout.Controls.Add(_chkEnabled, 1, 4);

        _txtCommand.Dock = DockStyle.Fill;
        _txtName.Dock = DockStyle.Fill;
        _txtComment.Dock = DockStyle.Fill;
        _cmbLocation.Dock = DockStyle.Fill;

        _cmbLocation.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbLocation.DisplayMember = "Key";
        _cmbLocation.Items.AddRange(new object[]
        {
            new KeyValuePair<string, LocationKind>("Startup Folder (User)", LocationKind.StartupFolderUser),
            new KeyValuePair<string, LocationKind>("Startup Folder (Common)", LocationKind.StartupFolderCommon),
            new KeyValuePair<string, LocationKind>("[REG] User - Run", LocationKind.RegistryUserRun),
            new KeyValuePair<string, LocationKind>("[REG] User - RunOnce", LocationKind.RegistryUserRunOnce),
            new KeyValuePair<string, LocationKind>("[REG] Machine - Run", LocationKind.RegistryMachineRun),
            new KeyValuePair<string, LocationKind>("[REG] Machine - RunOnce", LocationKind.RegistryMachineRunOnce),
            new KeyValuePair<string, LocationKind>("[REG] Machine - RunOnce32", LocationKind.RegistryMachineRunOnce32),
        });
        _cmbLocation.SelectedIndex = 2;

        var btnPanel = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 45, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 5, 12, 8) };
        var btnCancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 80 };
        var btnOk = new Button { Text = "OK", DialogResult = DialogResult.OK, Width = 80 };
        btnPanel.Controls.AddRange(new Control[] { btnCancel, btnOk });

        Controls.Add(layout);
        Controls.Add(btnPanel);
        AcceptButton = btnOk;
        CancelButton = btnCancel;
    }

    private static Label MakeLabel(string text) => new() { Text = text, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
}
