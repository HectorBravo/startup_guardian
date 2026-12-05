namespace HectorBravo.StartupGuardian.Helpers;

using System.Text;

/// <summary>
/// Resolves MUI/resource-string references used by Windows services and scheduled
/// tasks for their descriptions, e.g. "@%SystemRoot%\system32\ngctasks.dll,-103"
/// or the task-scheduler syntax "$(@%SystemRoot%\system32\ngctasks.dll, -103)".
/// Uses SHLoadIndirectString (shlwapi) and falls back to the raw text.
/// </summary>
public static class MuiHelper
{
    [System.Runtime.InteropServices.DllImport("shlwapi.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern int SHLoadIndirectString(string pszSource, StringBuilder pszOutBuf, uint cchOutBuf, IntPtr ppvReserved);

    public static string Resolve(string desc)
    {
        if (string.IsNullOrWhiteSpace(desc)) return desc ?? "";
        var s = desc.Trim();

        // Task-scheduler wrapper: "$(@file.dll, -103)" -> "@file.dll,-103"
        if (s.StartsWith("$(") && s.EndsWith(")"))
        {
            var inner = s[2..^1].Trim();
            if (inner.StartsWith("@")) inner = inner[1..]; // avoid doubling the '@'
            int comma = inner.LastIndexOf(',');
            if (comma > 0)
            {
                var file = SafeExpand(inner[..comma].Trim());
                var id = inner[(comma + 1)..].Trim();
                s = $"@{file},{id}";
            }
        }
        else if (s.StartsWith("@"))
        {
            // "@%SystemRoot%\path\file.dll,-103" -> expand env vars in the file part.
            int comma = s.LastIndexOf(',');
            if (comma > 1)
                s = "@" + SafeExpand(s[1..comma].Trim()) + "," + s[(comma + 1)..].Trim();
        }
        else
        {
            return desc; // not a resource reference
        }

        try
        {
            var sb = new StringBuilder(1024);
            if (SHLoadIndirectString(s, sb, (uint)sb.Capacity, IntPtr.Zero) == 0 && sb.Length > 0)
                return sb.ToString();
        }
        catch { }
        return desc; // unresolved — show the raw reference
    }

    private static string SafeExpand(string s)
    {
        try { return Environment.ExpandEnvironmentVariables(s); } catch { return s; }
    }
}