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
    public Dictionary<string, List<ColumnDef>> Columns { get; set; } = new();
    public Dictionary<string, string> Search { get; set; } = new();
    public Dictionary<string, string> LastChange { get; set; } = new(); // itemKey -> ISO8601
    public Dictionary<string, string> Baseline { get; set; } = new();    // itemKey -> changeSig
    public Dictionary<string, VtEntry> Vt { get; set; } = new();         // sha256 -> result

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
                    if (st != null) return st;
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

    /// <summary>Default column sets per tab (used on first run / when missing).</summary>
    public List<ColumnDef> GetColumns(string tabKey, IEnumerable<ColumnDef> defaults)
    {
        if (!Columns.TryGetValue(tabKey, out var cols) || cols.Count == 0)
        {
            cols = defaults.Select(d => new ColumnDef { Id = d.Id, Header = d.Header, Width = d.Width, Visible = d.Visible }).ToList();
            Columns[tabKey] = cols;
        }
        return cols;
    }

    public string GetSearch(string tabKey) => Search.TryGetValue(tabKey, out var s) ? s : "";
    public void SetSearch(string tabKey, string value) => Search[tabKey] = value;
}
