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

    public MainForm()
    {
        Text = "Startup Guardian";
        Size = new Size(1180, 700);
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(820, 420);

        _state = AppState.Load();

        _providers = new List<IStartupProvider>
        {
            new RegistryProvider(),
            new StartupFolderProvider(),
            new ScheduledTaskProvider(),
            new ServiceProvider(),
        };
        _monitor = new RealtimeMonitor(_providers);
        _monitor.NewItemDetected += OnNewItemDetected;
        _alerts = new AlertQueue();
        _alerts.ItemResolved += OnAlertResolved;

        SetupToolbar();
        SetupTabs();
        SetupStatusBar();
        SetupTrayIcon();

        Controls.Add(_tabs);
        Controls.Add(_toolbar);
        Controls.Add(_status);

        Load += (_, _) =>
        {
            _tabs.SelectedIndexChanged += (_, _) => OnTabChanged();
            RefreshItems();
            _monitor.Start();
            CheckForUpdate();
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
        var btnAdd = new ToolStripButton("âž• Add") { Name = "btnAdd" };
        var btnEdit = new ToolStripButton("âœï¸ Edit") { Name = "btnEdit" };
        var btnRemove = new ToolStripButton("âž– Remove") { Name = "btnRemove" };
        var btnEnable = new ToolStripButton("âœ… Enable") { Name = "btnEnable" };
        var btnDisable = new ToolStripButton("â›” Disable") { Name = "btnDisable" };
        var btnRefresh = new ToolStripButton("ðŸ”„ Refresh") { Name = "btnRefresh" };
        var btnCols = new ToolStripButton("ðŸ”§ Columns") { Name = "btnColumns" };
        var btnSettings = new ToolStripButton("âš™ï¸ Settings") { Name = "btnSettings" };
        var searchLbl = new ToolStripLabel("Filter");
        var searchBox = new ToolStripControlHost(_search) { AutoSize = false, Width = 280, Name = "search" };
        _search.PlaceholderText = "Search name, command, publisher, pathâ€¦";
        _search.TextChanged += (_, _) => ActiveView.ApplyFilter(_search.Text);

        _toolbar.Items.AddRange(new ToolStripItem[]
        {
            btnAdd, btnEdit, btnRemove, new ToolStripSeparator(),
            btnEnable, btnDisable, new ToolStripSeparator(),
            btnRefresh, btnCols, btnSettings, new ToolStripSeparator(),
            searchLbl, searchBox,
        });

        btnAdd.Click += (_, _) => ShowAddDialog();
        btnEdit.Click += (_, _) => EditSelected();
        btnRemove.Click += (_, _) => DeleteSelected();
        btnEnable.Click += (_, _) => ToggleSelected(true);
        btnDisable.Click += (_, _) => ToggleSelected(false);
        btnRefresh.Click += (_, _) => RefreshItems();
        btnCols.Click += (_, _) => ShowColumnMenu();
        btnSettings.Click += (_, _) => ShowSettings();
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

        _views["apps"] = _appsView;
        _views["services"] = _servicesView;
        _views["tasks"] = _tasksView;
    }

    private void SetupStatusBar()
    {
        _status.Items.Add(new ToolStripStatusLabel("Ready") { Name = "lblStatus" });
    }

    private void SetupTrayIcon()
    {
        _tray.Icon = SystemIcons.Shield;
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
        _monitor.Dispose();
        _tray.Visible = false;
        Application.Exit();
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            ShowInTaskbar = false; // hide from taskbar, keep in tray
        }
        else
        {
            _state.Save();
            _monitor.Dispose();
            _tray.Dispose();
        }
    }
}
