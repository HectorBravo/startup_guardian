using HectorBravo.StartupGuardian.Forms;
using HectorBravo.StartupGuardian.Helpers;
using HectorBravo.StartupGuardian.Models;
using HectorBravo.StartupGuardian.Monitors;
using HectorBravo.StartupGuardian.Providers;

namespace HectorBravo.StartupGuardian.Forms;

public sealed partial class MainForm : Form
{
    private readonly ListView _lv = new();
    private readonly StatusStrip _status = new();
    private readonly ToolStrip _toolbar = new();
    private readonly NotifyIcon _tray = new();
    private readonly ContextMenuStrip _trayMenu = new();
    private readonly RealtimeMonitor _monitor;
    private readonly List<IStartupProvider> _providers;
    private readonly UpdateService _updateSvc = new();
    private List<StartupItem> _items = new();

    public MainForm()
    {
        Text = "Startup Guardian";
        Size = new Size(1100, 650);
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(800, 400);

        _providers = new List<IStartupProvider>
        {
            new RegistryProvider(),
            new StartupFolderProvider(),
            new ScheduledTaskProvider(),
            new ServiceProvider(),
        };
        _monitor = new RealtimeMonitor(_providers);
        _monitor.NewItemDetected += OnNewItemDetected;

        SetupToolbar();
        SetupListView();
        SetupStatusBar();
        SetupTrayIcon();

        Controls.Add(_lv);
        Controls.Add(_toolbar);
        Controls.Add(_status);

        Load += (_, _) => { RefreshItems(); _monitor.Start(); CheckForUpdate(); };
        FormClosing += (_, e) =>
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
            }
            else { _monitor.Dispose(); _tray.Dispose(); }
        };

        // Keyboard shortcut: F5 to refresh
        KeyPreview = true;
        KeyDown += (_, e) => { if (e.KeyCode == Keys.F5) RefreshItems(); };
    }

    private void SetupToolbar()
    {
        _toolbar.GripStyle = ToolStripGripStyle.Hidden;
        _toolbar.ImageScalingSize = new Size(16, 16);
        _toolbar.Items.AddRange(new ToolStripItem[]
        {
            new ToolStripButton("➕ Add") { Name = "btnAdd" },
            new ToolStripButton("➖ Remove") { Name = "btnRemove" },
            new ToolStripSeparator(),
            new ToolStripButton("✅ Enable") { Name = "btnEnable" },
            new ToolStripButton("⛔ Disable") { Name = "btnDisable" },
            new ToolStripSeparator(),
            new ToolStripButton("🔄 Refresh (F5)") { Name = "btnRefresh" },
            new ToolStripSeparator(),
            new ToolStripStatusLabel(""),
            new ToolStripStatusLabel("🟢 Live Monitor") { Name = "lblMonitor", ForeColor = Color.Green },
        });

        ((ToolStripButton)_toolbar.Items["btnAdd"]!).Click += (_, _) => ShowAddDialog();
        ((ToolStripButton)_toolbar.Items["btnRemove"]!).Click += (_, _) => DeleteSelected();
        ((ToolStripButton)_toolbar.Items["btnEnable"]!).Click += (_, _) => ToggleSelected(enable: true);
        ((ToolStripButton)_toolbar.Items["btnDisable"]!).Click += (_, _) => ToggleSelected(enable: false);
        ((ToolStripButton)_toolbar.Items["btnRefresh"]!).Click += (_, _) => RefreshItems();
    }

    private void SetupListView()
    {
        _lv.Dock = DockStyle.Fill;
        _lv.View = View.Details;
        _lv.FullRowSelect = true;
        _lv.MultiSelect = false;
        _lv.HideSelection = false;
        _lv.Columns.Add("Status", 80);
        _lv.Columns.Add("Title", 200);
        _lv.Columns.Add("Command", 450);
        _lv.Columns.Add("Location", 170);
        _lv.Columns.Add("Signature", 80);

        _lv.ContextMenuStrip = new ContextMenuStrip();
        _lv.ContextMenuStrip.Items.Add("Enable", null, (_, _) => ToggleSelected(true));
        _lv.ContextMenuStrip.Items.Add("Disable", null, (_, _) => ToggleSelected(false));
        _lv.ContextMenuStrip.Items.Add("-");
        _lv.ContextMenuStrip.Items.Add("Delete", null, (_, _) => DeleteSelected());
        _lv.ContextMenuStrip.Items.Add("-");
        _lv.ContextMenuStrip.Items.Add("Open file location", null, (_, _) => OpenFileLocation());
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
        _trayMenu.Items.Add("Show", null, (_, _) => { Show(); WindowState = FormWindowState.Normal; });
        _trayMenu.Items.Add("Exit", null, (_, _) => { _monitor.Dispose(); _tray.Visible = false; Application.Exit(); });
        _tray.ContextMenuStrip = _trayMenu;
        _tray.DoubleClick += (_, _) => { Show(); WindowState = FormWindowState.Normal; };
    }
}
