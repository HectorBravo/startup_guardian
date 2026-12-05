using HectorBravo.StartupGuardian.Helpers;
using HectorBravo.StartupGuardian.Models;

namespace HectorBravo.StartupGuardian.Forms;

public sealed class AddEditDialog : Form
{
    private readonly TextBox _txtName = new();
    private readonly TextBox _txtCommand = new();
    private readonly TextBox _txtParams = new();
    private readonly ComboBox _cmbLocation = new();
    private readonly CheckBox _chkEnabled = new() { Text = "Enabled", Checked = true, AutoSize = true, Margin = new Padding(2, 8, 0, 0) };
    private string? _lastDir;

    public string ItemName => _txtName.Text.Trim();
    public string ItemCommand => _txtCommand.Text.Trim();
    public string ItemParameters => _txtParams.Text.Trim();
    public bool ItemEnabled => _chkEnabled.Checked;
    public LocationKind SelectedLocation
    {
        get
        {
            if (_cmbLocation.SelectedItem is KeyValuePair<string, LocationKind> kvp) return kvp.Value;
            return LocationKind.RegistryUserRun;
        }
    }

    public AddEditDialog(string name, string command, string parameters, LocationKind location)
    {
        Text = string.IsNullOrEmpty(name) ? "Add Startup Program" : "Edit Startup Program";
        ClientSize = new Size(580, 214);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;

        // Edit: remember the existing image's folder so Browse opens where the image is.
        try
        {
            if (!string.IsNullOrEmpty(command))
            {
                var dir = Path.GetDirectoryName(PublisherHelper.SplitCommand(command).Image);
                if (dir != null && Directory.Exists(dir)) _lastDir = dir;
            }
        }
        catch { }

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 5, Padding = new Padding(14, 12, 14, 4) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 82));

        layout.Controls.Add(MakeLabel("Title:"), 0, 0);
        layout.Controls.Add(_txtName, 1, 0);
        layout.SetColumnSpan(_txtName, 2);

        layout.Controls.Add(MakeLabel("Command:"), 0, 1);
        layout.Controls.Add(_txtCommand, 1, 1);
        var btnBrowse = new Button { Text = "Browse...", Dock = DockStyle.Fill };
        btnBrowse.Click += (_, _) => DoBrowse();
        layout.Controls.Add(btnBrowse, 2, 1);

        layout.Controls.Add(MakeLabel("Parameters:"), 0, 2);
        layout.Controls.Add(_txtParams, 1, 2);
        layout.SetColumnSpan(_txtParams, 2);

        layout.Controls.Add(MakeLabel("Location:"), 0, 3);
        layout.Controls.Add(_cmbLocation, 1, 3);
        layout.SetColumnSpan(_cmbLocation, 2);

        layout.Controls.Add(_chkEnabled, 1, 4);

        _txtCommand.Dock = _txtName.Dock = _txtParams.Dock = _cmbLocation.Dock = DockStyle.Fill;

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
        SelectLocation(location);

        var btnPanel = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 45, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 5, 14, 8) };
        var btnCancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 80 };
        var btnOk = new Button { Text = "OK", DialogResult = DialogResult.OK, Width = 80 };
        btnPanel.Controls.AddRange(new Control[] { btnCancel, btnOk });

        Controls.Add(layout);
        Controls.Add(btnPanel);
        AcceptButton = btnOk;
        CancelButton = btnCancel;

        _txtName.Text = name;
        _txtCommand.Text = command;
        _txtParams.Text = parameters;
    }

    private void SelectLocation(LocationKind loc)
    {
        for (int i = 0; i < _cmbLocation.Items.Count; i++)
            if (_cmbLocation.Items[i] is KeyValuePair<string, LocationKind> kvp && kvp.Value == loc)
            { _cmbLocation.SelectedIndex = i; return; }
        _cmbLocation.SelectedIndex = 2; // User Run
    }

    private void DoBrowse()
    {
        using var ofd = new OpenFileDialog { Filter = "Programs (*.exe;*.bat;*.cmd)|*.exe;*.bat;*.cmd|All files (*.*)|*.*" };
        if (!string.IsNullOrEmpty(_lastDir) && Directory.Exists(_lastDir)) ofd.InitialDirectory = _lastDir;
        if (ofd.ShowDialog(this) == DialogResult.OK)
        {
            _txtCommand.Text = ofd.FileName;
            _lastDir = Path.GetDirectoryName(ofd.FileName); // remember for a second browse in this dialog
            if (string.IsNullOrEmpty(_txtName.Text))
                _txtName.Text = Path.GetFileNameWithoutExtension(ofd.FileName);
        }
    }

    private static Label MakeLabel(string text) => new() { Text = text, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
}