using System.Globalization;
using HectorBravo.StartupGuardian.State;

namespace HectorBravo.StartupGuardian.Forms;

using HistoryEntry = HectorBravo.StartupGuardian.State.AppState.HistoryEntry;

/// <summary>
/// Lists past user actions taken on alert notifications (newest first) with a per-row
/// Undo where possible: Disable/Enable flip back, Delete re-creates the entry,
/// Whitelist removes it from the whitelist.
/// </summary>
public sealed class HistoryDialog : Form
{
    /// <summary>Raised when the user asks to revert the selected entry.</summary>
    public event Action<HistoryEntry>? UndoRequested;

    public HistoryDialog(AppState state)
    {
        Text = "Action History";
        ClientSize = new Size(720, 400);
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = false;
        ShowInTaskbar = false;
        if (Owner != null) Icon = Owner.Icon;

        var lv = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            HideSelection = false,
        };
        lv.Columns.Add("When", 160);
        lv.Columns.Add("Action", 130);
        lv.Columns.Add("Item", 170);
        lv.Columns.Add("Location", 250);

        foreach (var h in state.History)
        {
            string when;
            try { when = DateTime.Parse(h.Time, CultureInfo.InvariantCulture).ToString("dd MMM yyyy HH:mm:ss", CultureInfo.InvariantCulture); }
            catch { when = h.Time; }
            var lvi = new ListViewItem(new[] { when, h.Action, h.Name, h.LocationDisplay }) { Tag = h };
            lv.Items.Add(lvi);
        }

        var btnPanel = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(4, 6, 12, 8) };
        var btnUndo = new Button { Text = "Undo selected", Width = 120, Enabled = false };
        var btnClose = new Button { Text = "Close", Width = 90, DialogResult = DialogResult.Cancel };
        btnPanel.Controls.AddRange(new Control[] { btnUndo, btnClose });

        lv.SelectedIndexChanged += (_, _) =>
            btnUndo.Enabled = lv.SelectedItems.Count == 1 && IsReversible(((HistoryEntry)lv.SelectedItems[0].Tag!).Action);
        btnUndo.Click += (_, _) =>
        {
            if (lv.SelectedItems.Count != 1) return;
            UndoRequested?.Invoke((HistoryEntry)lv.SelectedItems[0].Tag!);
            Close();
        };
        lv.DoubleClick += (_, _) =>
        {
            if (lv.SelectedItems.Count == 1 && IsReversible(((HistoryEntry)lv.SelectedItems[0].Tag!).Action))
            {
                UndoRequested?.Invoke((HistoryEntry)lv.SelectedItems[0].Tag!);
                Close();
            }
        };

        Controls.Add(lv);
        Controls.Add(btnPanel);
        AcceptButton = btnClose;
    }

    /// <summary>Only Disable/Enable/Delete/Whitelist can be reverted.</summary>
    public static bool IsReversible(string action) =>
        action is "Disable" or "Enable" or "Delete" or "Whitelist";
}
