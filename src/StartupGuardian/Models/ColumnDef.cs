namespace HectorBravo.StartupGuardian.Models;

/// <summary>A single ListView column definition (persisted per tab).</summary>
public sealed class ColumnDef
{
    public string Id { get; set; } = "";
    public string Header { get; set; } = "";
    public int Width { get; set; } = 120;
    public bool Visible { get; set; } = true;
    public bool AutoWidth { get; set; } = true;
}
