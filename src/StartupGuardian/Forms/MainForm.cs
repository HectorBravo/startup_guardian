using HectorBravo.StartupGuardian.Helpers;
using HectorBravo.StartupGuardian.Models;
using HectorBravo.StartupGuardian.Monitors;
using HectorBravo.StartupGuardian.Providers;
using HectorBravo.StartupGuardian.State;

namespace HectorBravo.StartupGuardian.Forms;

public sealed partial class MainForm : Form
{
    private readonly TabControl _tabs = new();
    private readonly ToolStrip _toolbar = new();
    private readonly TextBox _search = new();
    private readonly StatusStrip _status = new();
    private readonly NotifyIcon _tray = new();
    private readonly ContextMenuStrip _trayMenu = new();
    private readonly RealtimeMonitor _monitor;
    private readonly List<IStartupProvider> _providers;
    private readonly UpdateService _updateSvc = new();
    private readonly AppState _state;
    private readonly Dictionary<string, TabView> _views = new();
    private readonly AlertQueue _alerts;
    private readonly HashSet<string> _loadedAsync = new();

    private readonly TabView _appsView = new("apps", "Startup Apps");
    private readonly TabView _servicesView = new("services", "Services");
    private readonly TabView _tasksView = new("tasks", "Scheduled Tasks");

    // Update banner (right of the search, blinking blue) + manual check + full refresh.
    private readonly ToolStripButton _btnRecalc = new() { Text = "Refresh", ToolTipText = "Full refresh: re-scan all tabs, recompute image hashes, refresh signatures and publisher colors." };
    private readonly ToolStripLabel _updateLabel = new() { Alignment = ToolStripItemAlignment.Right, Visible = false, IsLink = true, ToolTipText = "New version available - click to update." };
    private readonly ToolStripButton _checkUpdateBtn = new() { Text = "Check updates", Alignment = ToolStripItemAlignment.Right };
    private readonly System.Windows.Forms.Timer _blink = new() { Interval = 600 };
    private System.Threading.Timer? _hourly;
    private UpdateService.UpdateInfo? _updateInfo;
    private bool _blinkOn;
    private bool _exiting;
    private readonly Icon? _appIcon = LoadAppIcon();
    private static readonly Color UpdateBlue = Color.FromArgb(0, 90, 200);

    /// <summary>Load the icon embedded in our own exe via &lt;ApplicationIcon&gt;app.ico&lt;/ApplicationIcon&gt;.
    /// Returns null if unavailable (falls back to the system shield).</summary>
    private static Icon? LoadAppIcon()
    {
        try { return Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
        catch { return null; }
    }

    public MainForm()
    {
        Text = "Startup Guardian";
        Size = new Size(1220, 720);
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(880, 460);
        if (_appIcon != null) Icon = _appIcon;

        _state = AppState.Load();
        _providers = new List<IStartupProvider>
        {
            new RegistryProvider(), new StartupFolderProvider(),
            new ScheduledTaskProvider(), new ServiceProvider(),
        };
        _monitor = new RealtimeMonitor(_providers);
        _monitor.ItemChanged += OnItemChanged;
        _alerts = new AlertQueue();
        _alerts.ItemResolved += OnAlertResolved;

        SetupToolbar();
        SetupTabs();
        SetupStatusBar();
        SetupTrayIcon();
        Controls.Add(_tabs);
        Controls.Add(_toolbar);
        Controls.Add(_status);

        _blink.Tick += (_, _) => ToggleBlink();
        Load += (_, _) =>
        {
            _tabs.SelectedIndexChanged += (_, _) => OnTabChanged();
            _search.Text = _state.GetSearch("apps");
            RefreshItems();
            _monitor.Start();
            StartUpdateMonitor();
            if (_state.StartMinimized)
            {
                // Open straight to the tray on startup (no visible window, no taskbar entry).
                Hide();
                ShowInTaskbar = false;
            }
        };
        FormClosing += OnFormClosing;
        KeyPreview = true;
        KeyDown += (_, e) => { if (e.KeyCode == Keys.F5) RefreshItems(); };
    }

    private TabView ActiveView => _tabs.SelectedTab?.Tag as TabView ?? _appsView;

    private void SetupToolbar()
    {
        _toolbar.GripStyle = ToolStripGripStyle.Hidden;
        _toolbar.ImageScalingSize = new Size(16, 16);
        var btnAdd = new ToolStripButton("Add") { Name = "btnAdd" };
        var btnEdit = new ToolStripButton("Edit") { Name = "btnEdit" };
        var btnRemove = new ToolStripButton("Remove") { Name = "btnRemove" };
        var btnEnable = new ToolStripButton("Enable") { Name = "btnEnable" };
        var btnDisable = new ToolStripButton("Disable") { Name = "btnDisable" };
        var btnCols = new ToolStripButton("Columns") { Name = "btnColumns" };
        var btnSettings = new ToolStripButton("Settings") { Name = "btnSettings" };
        var searchLbl = new ToolStripLabel("Filter");
        var searchBox = new ToolStripControlHost(_search) { AutoSize = false, Width = 300, Name = "search" };
        _search.PlaceholderText = "Search name, command, publisher, path...";
        _search.TextChanged += (_, _) => ActiveView.ApplyFilter(_search.Text);

        _toolbar.Items.AddRange(new ToolStripItem[]
        {
            btnAdd, btnEdit, btnRemove, new ToolStripSeparator(),
            btnEnable, btnDisable, new ToolStripSeparator(),
            _btnRecalc, btnCols, btnSettings, new ToolStripSeparator(),
            _checkUpdateBtn, _updateLabel, searchLbl, searchBox,
        });

        btnAdd.Click += (_, _) => ShowAddDialog();
        btnEdit.Click += (_, _) => EditSelected();
        btnRemove.Click += (_, _) => DeleteSelected();
        btnEnable.Click += (_, _) => ToggleSelected(true);
        btnDisable.Click += (_, _) => ToggleSelected(false);
        _btnRecalc.Click += (_, _) => { _monitor.UpdateBaseline(); RecalculateHashes(); };
        btnCols.Click += (_, _) => ShowColumnMenu();
        btnSettings.Click += (_, _) => ShowSettings();
        _checkUpdateBtn.Click += (_, _) => ForceUpdateCheck();
        _updateLabel.Click += (_, _) => PromptInstallUpdate();
    }

    private void SetupTabs()
    {
        _tabs.Dock = DockStyle.Fill;
        _tabs.Font = new Font("Segoe UI", 9f);
        InitView(_appsView, AppsDefaults());
        InitView(_servicesView, ServicesDefaults());
        InitView(_tasksView, TasksDefaults());
        _tabs.TabPages.Add(_appsView.Page);
        _tabs.TabPages.Add(_servicesView.Page);
        _tabs.TabPages.Add(_tasksView.Page);
        _views["apps"] = _appsView; _views["services"] = _servicesView; _views["tasks"] = _tasksView;
    }

    private void SetupStatusBar() => _status.Items.Add(new ToolStripStatusLabel("Ready") { Name = "lblStatus" });

    private void SetupTrayIcon()
    {
        _tray.Icon = _appIcon ?? SystemIcons.Shield;
        _tray.Text = "Startup Guardian";
        _tray.Visible = true;
        _trayMenu.Items.Add("Show", null, (_, _) => RestoreFromTray());
        _trayMenu.Items.Add("Exit", null, (_, _) => DoExit());
        _tray.ContextMenuStrip = _trayMenu;
        _tray.DoubleClick += (_, _) => RestoreFromTray();
    }

    private void RestoreFromTray()
    {
        Show();
        ShowInTaskbar = true;
        WindowState = FormWindowState.Normal;
        Activate();
    }

    private void DoExit()
    {
        _exiting = true;
        _monitor.Dispose();
        _hourly?.Dispose();
        _blink.Stop();
        _tray.Visible = false;
        Application.Exit();
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing && !_exiting)
        {
            e.Cancel = true;
            Hide();
            ShowInTaskbar = false; // hide from taskbar, keep monitoring in the tray
        }
        else
        {
            _state.Save();
            _monitor.Dispose();
            _hourly?.Dispose();
            _blink.Stop();
            _tray.Dispose();
        }
    }

    // ---- Update banner ----

    private void StartUpdateMonitor()
    {
        _ = DoCheckAsync(); // once on startup
        _hourly = new System.Threading.Timer(_ => { try { BeginInvoke(() => _ = DoCheckAsync()); } catch { } }, null, TimeSpan.FromHours(1), TimeSpan.FromHours(1));
    }

    private void ForceUpdateCheck()
    {
        _checkUpdateBtn.Enabled = false;
        _checkUpdateBtn.Text = "Checking...";
        _ = DoCheckAsync(manual: true);
    }

    private async Task DoCheckAsync(bool manual = false)
    {
        UpdateService.UpdateInfo? info = null;
        try { info = await _updateSvc.CheckAsync(); } catch { }
        if (IsDisposed) return;
        try
        {
            BeginInvoke(() =>
            {
                _checkUpdateBtn.Enabled = true;
                _checkUpdateBtn.Text = "Check updates";
                if (info != null) ShowUpdateBanner(info);
                else if (manual) FlashUpToDate();
            });
        }
        catch { }
    }

    private void ShowUpdateBanner(UpdateService.UpdateInfo info)
    {
        _updateInfo = info;
        _updateLabel.Text = "Update available: " + info.Tag;
        _updateLabel.Visible = true;
        _blinkOn = true;
        _updateLabel.ForeColor = UpdateBlue;
        _blink.Start();
    }

    private void FlashUpToDate()
    {
        _updateLabel.Text = "You are up to date";
        _updateLabel.ForeColor = SystemColors.ControlText;
        _updateLabel.Visible = true;
        _blink.Stop();
        var t = new System.Windows.Forms.Timer { Interval = 2500 };
        t.Tick += (_, _) => { t.Stop(); t.Dispose(); if (_updateInfo == null) _updateLabel.Visible = false; };
        t.Start();
    }

    private void ToggleBlink()
    {
        _blinkOn = !_blinkOn;
        _updateLabel.ForeColor = _blinkOn ? UpdateBlue : SystemColors.Control;
    }

    private void PromptInstallUpdate()
    {
        if (_updateInfo == null) return;
        _blink.Stop();
        var r = MessageBox.Show(this, $"New version available: {_updateInfo.Tag}\n\nDownload and install now?",
            "Startup Guardian Update", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
        if (r == DialogResult.Yes) _ = InstallUpdateAsync();
        else _blink.Start();
    }

    private async Task InstallUpdateAsync()
    {
        if (_updateInfo == null) return;
        _updateLabel.Visible = false;
        _blink.Stop();
        await _updateSvc.DownloadAndApplyAsync(_updateInfo);
    }
}