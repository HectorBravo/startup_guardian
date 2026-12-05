using System.Globalization;
using HectorBravo.StartupGuardian.State;

namespace HectorBravo.StartupGuardian.Forms;

using HistoryEntry = HectorBravo.StartupGuardian.State.AppState.HistoryEntry;

/// <summary>
/// Lists past user actions taken on alerts, newest first. Undo reverts Disable/Enable/
/// Delete/Whitelist in place and stays open for more (u). "Flush history" clears the
/// whole log; "Flush whitelisted" removes only the whitelisted-flagged entries (v).
/// Entries recorded while their item was whitelisted show Yes in the Whitelisted column.
/// </summary>
public sealed class HistoryDialog : Form
{
    private readonly AppState _state;
    private readonly ListView _lv = new();
    private readonly Button _btnUndo = new() { Text = "Undo selected", Width = 120, Enabled = false };
    private readonly ToolTip _tips = new();

    /// <summary>Raised when the user asks to revert the selected entry.</summary>
    public event Action<HistoryEntry>? UndoRequested;

    public HistoryDialog(AppState state)
    {
        _state = state;
        Text = "Action History";
        ClientSize = new Size(790, 430);
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = false;
        ShowInTaskbar = false;
        if (Owner != null) Icon = Owner.Icon;

        _lv.Dock = DockStyle.Fill;
        _lv.View = View.Details;
        _lv.FullRowSelect = true;
        _lv.HideSelection = false;
        _lv.Columns.Add("When", 150);
        _lv.Columns.Add("Action", 130);
        _lv.Columns.Add("Item", 170);
        _lv.Columns.Add("Location", 230);
        _lv.Columns.Add("Whitelisted", 85);

        var btnPanel = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(4, 6, 12, 8) };
        var btnClose = new Button { Text = "Close", Width = 90, DialogResult = DialogResult.Cancel };
        var btnFlushWs = new Button { Text = "Flush whitelisted", Width = 140 };
        var btnFlush = new Button { Text = "Flush history", Width = 120 };
        _tips.SetToolTip(btnFlushWs, "Remove the whitelisted-flagged entries from the history (the whitelist itself is kept).");
        _tips.SetToolTip(btnFlush, "Clear the entire action history.");
        btnPanel.Controls.AddRange(new Control[] { btnClose, btnFlushWs, btnFlush, _btnUndo });

        _lv.SelectedIndexChanged += (_, _) => UpdateUndo();
        _lv.ItemSelectionChanged += (_, _) => UpdateUndo();
        _btnUndo.Click += (_, _) =>
        {
            if (_lv.SelectedItems.Count != 1) return;
            var entry = (HistoryEntry)_lv.SelectedItems[0].Tag!;
            UndoRequested?.Invoke(entry);   // MainForm reverts and marks the entry "Undone (...)"
            BuildRows();                    // (u) stay open — the row now shows the undone state
        };
        _lv.DoubleClick += (_, _) =>
        {
            if (_lv.SelectedItems.Count == 1 && IsReversible(((HistoryEntry)_lv.SelectedItems[0].Tag!).Action))
                _btnUndo.PerformClick();
        };
        btnFlush.Click += (_, _) =>
        {
            if (_state.History.Count == 0) return;
            if (MessageBox.Show(this, "Clear the ENTIRE action history?", "Flush history",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            _state.History.Clear();
            _state.Save();
            BuildRows();
        };
        btnFlushWs.Click += (_, _) =>
        {
            int n = _state.History.Count(h => h.Whitelisted);
            if (n == 0)
            {
                MessageBox.Show(this, "No whitelisted entries in the history.", "Flush whitelisted",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show(this, $"Remove the {n} whitelisted entries from the history?\n(The whitelist itself is kept.)",
                    "Flush whitelisted", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            _state.History.RemoveAll(h => h.Whitelisted);
            _state.Save();
            BuildRows();
        };

        Controls.Add(_lv);
        Controls.Add(btnPanel);
        AcceptButton = btnClose;
        BuildRows();
    }

    private void BuildRows()
    {
        _lv.BeginUpdate();
        _lv.Items.Clear();
        foreach (var h in _state.History)
        {
            string when;
            try { when = DateTime.Parse(h.Time, CultureInfo.InvariantCulture).ToString("dd MMM yyyy HH:mm:ss", CultureInfo.InvariantCulture); }
            catch { when = h.Time; }
            var lvi = new ListViewItem(new[] { when, h.Action, h.Name, h.LocationDisplay, h.Whitelisted ? "Yes" : "" }) { Tag = h };
            _lv.Items.Add(lvi);
        }
        _lv.EndUpdate();
        UpdateUndo();
    }

    private void UpdateUndo()
    {
        try
        {
            _btnUndo.Enabled = _lv.SelectedItems.Count == 1 &&
                               IsReversible(((HistoryEntry)_lv.SelectedItems[0].Tag!).Action);
        }
        catch { _btnUndo.Enabled = false; }
    }

    /// <summary>Only Disable/Enable/Delete/Whitelist can be reverted (case-insensitive);
    /// entries already reverted are excluded (u).</summary>
    public static bool IsReversible(string action)
    {
        var a = (action ?? "").Trim();
        if (a.StartsWith("Undone", StringComparison.OrdinalIgnoreCase)) return false;
        return a.Equals("Disable", StringComparison.OrdinalIgnoreCase)
            || a.Equals("Enable", StringComparison.OrdinalIgnoreCase)
            || a.Equals("Delete", StringComparison.OrdinalIgnoreCase)
            || a.Equals("Whitelist", StringComparison.OrdinalIgnoreCase);
    }
}