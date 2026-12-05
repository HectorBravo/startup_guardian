namespace HectorBravo.StartupGuardian.Models;

/// <summary>A single ListView column definition (persisted per tab).</summary>
public sealed class ColumnDef
{
    public string Id { get; set; } = "";
    public string Header { get; set; } = "";
    public int Width { get; set; } = 120;
    public bool Visible { get; set; } = true;
    public bool AutoWidth { get; set; } = true;
    /// <summary>True once the column has been auto-fitted or user-resized; when false the
    /// column is auto-sized to its content on first populate (task g).</summary>
    public bool WidthSet { get; set; }
}
