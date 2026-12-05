using System.Text.Json;
using HectorBravo.StartupGuardian.Models;

namespace HectorBravo.StartupGuardian.State;
/// <summary>
/// Persists app state to %APPDATA%\StartupGuardian\state.json:
/// per-tab column layout (visible + order + width), search text, last-change
/// timestamps, scan baseline (for change detection), VT cache, and the VT API key.
/// All mutations go through Save() (debounced) — never leaks handles.
/// </summary>
public sealed class AppState
{
    private static readonly string Dir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "StartupGuardian");
    private static readonly string FilePath = Path.Combine(Dir, "state.json");
    private static readonly object IoLock = new();

    public string VtApiKey { get; set; } = "";
    public bool StartMinimized { get; set; } = true;
    /// <summary>Autoruns-style task filters (persisted). Windows = \Microsoft\Windows\*, Microsoft = all \Microsoft\*.</summary>
    public bool TaskFilterWindows { get; set; } = false;
    public bool TaskFilterMicrosoft { get; set; } = false;
    /// <summary>Bump when the default column set/order changes; a mismatch resets persisted layouts.</summary>
    public int? ColumnSchema { get; set; }
    public Dictionary<string, List<ColumnDef>> Columns { get; set; } = new();
    public Dictionary<string, string> Search { get; set; } = new();
    public Dictionary<string, string> LastChange { get; set; } = new(); // itemKey -> ISO8601
    public Dictionary<string, string> Baseline { get; set; } = new();    // itemKey -> changeSig
    public Dictionary<string, VtEntry> Vt { get; set; } = new();         // sha256 -> result
    public Dictionary<string, string> Hashes { get; set; } = new();       // itemKey -> sha256 (last seen)
    /// <summary>Whitelisted task/service keys: change alerts are suppressed (task j).</summary>
    public Dictionary<string, string> Whitelisted { get; set; } = new();  // itemKey -> ISO when whitelisted
    /// <summary>Services-tab filter: hide services whose verified publisher is Microsoft (m2).</summary>
    public bool HideMsServices { get; set; }
    /// <summary>Newest-first log of user actions taken on alerts, with enough data to Undo (task i).</summary>
    public List<HistoryEntry> History { get; set; } = new();

    public sealed class HistoryEntry
    {
        public string Time { get; set; } = "";          // ISO 8601
        public string Action { get; set; } = "";       // Disable / Enable / Delete / Allow / Whitelist / ...
        public string Name { get; set; } = "";
        public string ItemKey { get; set; } = "";
        public string Command { get; set; } = "";
        public string LocationDisplay { get; set; } = "";
        public LocationKind LocationKind { get; set; }
        public bool IsRegistry { get; set; }
        public bool IsFolder { get; set; }
        /// <summary>(v) True when the item was whitelisted at the time of the action.</summary>
        public bool Whitelisted { get; set; }
    }

    public sealed class VtEntry
    {
        public string Score { get; set; } = "";
        public string CheckedAt { get; set; } = "";
    }

    private static readonly JsonSerializerOptions Opts = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static AppState Load()
    {
        try
        {
            lock (IoLock)
            {
                if (File.Exists(FilePath))
                {
                    var json = File.ReadAllText(FilePath);
                    var st = JsonSerializer.Deserialize<AppState>(json, Opts);
                    if (st != null)
                    {
                        // Schema bump (or pre-schema state file) => persisted column
                        // layouts are stale; reset to the current defaults.
                        if (st.ColumnSchema != 3) { st.Columns = new(); st.ColumnSchema = 3; }
                        // VirusTotal cache hygiene: drop stale/invalid entries written by
                        // the old buggy parser ("0/0", "3/0" — a real v3 result always has
                        // total >= detected > 0 when detected > 0) plus any cached status
                        // messages, and normalize survivors to the "d / t" display format.
                        if (st.Vt != null)
                        {
                            var remove = new List<string>();
                            foreach (var kv in st.Vt)
                            {
                                var parts = (kv.Value.Score ?? "").Split('/');
                                if (parts.Length == 2
                                    && int.TryParse(parts[0].Trim(), out var d)
                                    && int.TryParse(parts[1].Trim(), out var t)
                                    && t > 0 && d <= t)
                                    kv.Value.Score = $"{d} / {t}";
                                else remove.Add(kv.Key);
                            }
                            foreach (var k in remove) st.Vt.Remove(k);
                        }
                        return st;
                    }
                }
            }
        }
        catch { /* corrupt/unreadable — start fresh */ }
        return new AppState();
    }

    public void Save()
    {
        try
        {
            lock (IoLock)
            {
                Directory.CreateDirectory(Dir);
                var json = JsonSerializer.Serialize(this, Opts);
                File.WriteAllText(FilePath, json);
            }
        }
        catch { /* best effort */ }
    }

    /// <summary>Column sets per tab. Reconciles persisted columns with defaults: drops removed
    /// ids (e.g. comment), applies canonical headers (e.g. Parameters), follows the default
    /// AutoWidth, preserves the user's order, and appends any new default columns.</summary>
    public List<ColumnDef> GetColumns(string tabKey, IEnumerable<ColumnDef> defaults)
    {
        var defList = defaults.ToList();
        var defById = defList.ToDictionary(d => d.Id);

        if (!Columns.TryGetValue(tabKey, out var cols) || cols.Count == 0)
        {
            cols = defList.Select(Clone).ToList();
            Columns[tabKey] = cols;
            return cols;
        }

        var reconciled = new List<ColumnDef>();
        foreach (var c in cols)
        {
            if (!defById.TryGetValue(c.Id, out var def)) continue; // removed column
            c.Header = def.Header;        // canonical header
            c.AutoWidth = def.AutoWidth;  // follow default
            reconciled.Add(c);
        }

        var present = reconciled.Select(c => c.Id).ToHashSet();
        foreach (var d in defList)
            if (!present.Contains(d.Id)) reconciled.Add(Clone(d));

        Columns[tabKey] = reconciled;
        return reconciled;
    }

    private static ColumnDef Clone(ColumnDef d) =>
        new() { Id = d.Id, Header = d.Header, Width = d.Width, Visible = d.Visible, AutoWidth = d.AutoWidth, WidthSet = d.WidthSet };

    public string GetSearch(string tabKey) => Search.TryGetValue(tabKey, out var s) ? s : "";
    public void SetSearch(string tabKey, string value) => Search[tabKey] = value;
}
