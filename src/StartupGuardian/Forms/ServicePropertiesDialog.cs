using System.Runtime.InteropServices;
using HectorBravo.StartupGuardian.Models;
using Microsoft.Win32;

namespace HectorBravo.StartupGuardian.Forms;

/// <summary>
/// pserv-style service editor (p): display name, description, image path, startup type
/// and log-on account (with password via ChangeServiceConfig). Double-clicking a
/// service on the Services tab opens this dialog.
/// </summary>
public sealed class ServicePropertiesDialog : Form
{
    private readonly string _serviceName;
    private readonly TextBox _displayName = new();
    private readonly TextBox _description = new() { Multiline = true, ScrollBars = ScrollBars.Vertical };
    private readonly TextBox _imagePath = new();
    private readonly ComboBox _startType = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly RadioButton _sysAccount = new() { Text = "System Account", AutoSize = true };
    private readonly RadioButton _thisAccount = new() { Text = "This Account:", AutoSize = true };
    private readonly TextBox _account = new();
    private readonly TextBox _pwd = new() { UseSystemPasswordChar = true };
    private readonly TextBox _pwdConfirm = new() { UseSystemPasswordChar = true };
    private readonly Label _pwdLabel = new() { Text = "Password:", AutoSize = true };
    private readonly Label _pwdConfLabel = new() { Text = "Confirm:", AutoSize = true };

    private static readonly (string Display, string Sc)[] StartTypes =
    {
        ("Boot", "boot"), ("System", "system"), ("Automatic", "auto"), ("Manual", "demand"), ("Disabled", "disabled"),
    };

    public ServicePropertiesDialog(StartupItem item)
    {
        _serviceName = item.ServiceName ?? throw new ArgumentException("Not a service");
        Text = "Properties - " + _serviceName;
        ClientSize = new Size(560, 430);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 9, Padding = new Padding(12, 10, 12, 4) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _startType.Items.AddRange(StartTypes.Select(t => (object)t.Display).ToArray());
        _displayName.Dock = _imagePath.Dock = _account.Dock = _pwd.Dock = _pwdConfirm.Dock = _description.Dock = DockStyle.Fill;

        layout.Controls.Add(L("Display Name:"), 0, 0); layout.Controls.Add(_displayName, 1, 0);
        layout.Controls.Add(L("Description:"), 0, 1); layout.Controls.Add(_description, 1, 1);
        layout.SetRowSpan(_description, 2);
        layout.Controls.Add(L("Image Path:"), 0, 3); layout.Controls.Add(_imagePath, 1, 3);
        layout.Controls.Add(L("Startup Type:"), 0, 4); layout.Controls.Add(_startType, 1, 4);
        layout.Controls.Add(L("Log on as:"), 0, 5);
        var logonPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false };
        logonPanel.Controls.Add(_sysAccount);
        logonPanel.Controls.Add(_thisAccount);
        layout.Controls.Add(logonPanel, 1, 5);
        layout.Controls.Add(L("Account:"), 0, 6); layout.Controls.Add(_account, 1, 6);
        layout.Controls.Add(_pwdLabel, 0, 7); layout.Controls.Add(_pwd, 1, 7);
        layout.Controls.Add(_pwdConfLabel, 0, 8); layout.Controls.Add(_pwdConfirm, 1, 8);

        void SetPwdEnabled()
        {
            var on = _thisAccount.Checked;
            _pwd.Enabled = _pwdConfirm.Enabled = _account.Enabled = on;
        }
        _sysAccount.CheckedChanged += (_, _) => SetPwdEnabled();
        _thisAccount.CheckedChanged += (_, _) => SetPwdEnabled();
        _sysAccount.Checked = true;

        var btnPanel = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 48, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 6, 12, 10) };
        var btnCancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 92 };
        var btnOk = new Button { Text = "OK", Width = 92 };
        var btnRevert = new Button { Text = "Revert", Width = 92 };
        btnPanel.Controls.AddRange(new Control[] { btnCancel, btnOk, btnRevert });

        btnOk.Click += (_, _) => Apply();
        btnRevert.Click += (_, _) => LoadValues();

        Controls.Add(layout);
        Controls.Add(btnPanel);
        AcceptButton = btnOk;
        CancelButton = btnCancel;

        LoadValues();
    }

    private void LoadValues()
    {
        try
        {
            using var root = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + _serviceName, false);
            if (root == null) return;
            _displayName.Text = Expand(root.GetValue("DisplayName") as string) ?? "";
            _description.Text = Expand(MuiResolve(root.GetValue("Description") as string)) ?? "";
            _imagePath.Text = Providers.ServiceProvider.NormalizeServiceImagePath(root.GetValue("ImagePath") as string ?? "");
            int start = root.GetValue("Start") is int s ? s : 3;
            string sc = start switch { 0 => "boot", 1 => "system", 2 => "auto", 4 => "disabled", _ => "demand" };
            var idx = Array.FindIndex(StartTypes, t => t.Sc == sc);
            _startType.SelectedIndex = Math.Max(0, idx);
            var obj = root.GetValue("ObjectName") as string;
            if (string.IsNullOrWhiteSpace(obj) || obj.Equals("LocalSystem", StringComparison.OrdinalIgnoreCase))
                _sysAccount.Checked = true;
            else { _thisAccount.Checked = true; _account.Text = obj; }
        }
        catch { }
    }

    private void Apply()
    {
        if (_thisAccount.Checked && _pwd.Text != _pwdConfirm.Text)
        {
            MessageBox.Show("Password and confirmation do not match.", "Service Properties", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + _serviceName, writable: true)
                ?? throw new InvalidOperationException("Service key is not writable (administrator rights required).");
            key.SetValue("DisplayName", _displayName.Text, RegistryValueKind.String);
            if (string.IsNullOrEmpty(_description.Text)) key.DeleteValue("Description", throwOnMissingValue: false);
            else key.SetValue("Description", _description.Text, RegistryValueKind.String);
            if (!string.IsNullOrEmpty(_imagePath.Text))
                key.SetValue("ImagePath", _imagePath.Text, RegistryValueKind.ExpandString);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Service Properties", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        var scKind = StartTypes[Math.Max(0, _startType.SelectedIndex)].Sc;
        try
        {
            var item = new StartupItem { Name = _serviceName, Command = "", Location = LocationKind.Service, IsService = true, ServiceName = _serviceName };
            new Providers.ServiceProvider().SetStartType(item, scKind);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Startup type could not be changed: " + ex.Message, "Service Properties", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        // Log-on identity (passwords are not plain registry values — ChangeServiceConfig).
        try
        {
            if (_sysAccount.Checked)
            {
                if (!ChangeLogOn(_serviceName, "LocalSystem", null))
                    throw new Exception(Marshal.GetLastWin32Error().ToString());
            }
            else if (_thisAccount.Checked && !string.IsNullOrWhiteSpace(_account.Text))
            {
                if (!ChangeLogOn(_serviceName, _account.Text.Trim(), _pwd.Text))
                    throw new Exception(Marshal.GetLastWin32Error().ToString());
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show("Log-on account could not be changed (Win32 error " + ex.Message + "). Administrator rights are required.",
                "Service Properties", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        DialogResult = DialogResult.OK;
        Close();
    }

    // ---- advapi32 ChangeServiceConfig for the log-on pair ----

    private const uint SC_MANAGER_CONNECT = 0x0001;
    private const uint SERVICE_CHANGE_CONFIG = 0x0002;
    private const uint SERVICE_NO_CHANGE = 0xFFFFFFFF;

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr OpenSCManager(string? machineName, string? databaseName, uint access);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr OpenService(IntPtr hScManager, string serviceName, uint access);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool ChangeServiceConfig(IntPtr hService, uint serviceType, uint startType, uint errorControl,
        string? binaryPathName, string? loadOrderGroup, IntPtr tagId, string? dependencies,
        string? serviceStartName, string? password, string? displayName);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool CloseServiceHandle(IntPtr handle);

    private static bool ChangeLogOn(string serviceName, string startName, string? password)
    {
        IntPtr scm = OpenSCManager(null, null, SC_MANAGER_CONNECT);
        if (scm == IntPtr.Zero) return false;
        try
        {
            IntPtr svc = OpenService(scm, serviceName, SERVICE_CHANGE_CONFIG);
            if (svc == IntPtr.Zero) return false;
            try
            {
                return ChangeServiceConfig(svc, SERVICE_NO_CHANGE, SERVICE_NO_CHANGE, SERVICE_NO_CHANGE,
                    null, null, IntPtr.Zero, null, startName, password, null);
            }
            finally { CloseServiceHandle(svc); }
        }
        finally { CloseServiceHandle(scm); }
    }

    private static string? Expand(string? s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        try { return Environment.ExpandEnvironmentVariables(s); } catch { return s; }
    }

    private static string? MuiResolve(string? s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        try { return Helpers.MuiHelper.Resolve(s); } catch { return s; }
    }

    private static Label L(string t) => new() { Text = t, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
}
