namespace HectorBravo.StartupGuardian.Helpers;

public static partial class PublisherHelper
{
    // Extensions that mark a runnable image. Used to find the image part of a
    // command line where the path and/or name may contain spaces unquoted.
    private static readonly string[] ImageExts =
    {
        ".exe", ".bat", ".cmd", ".com", ".scr", ".vbs", ".vbe", ".msc", ".cpl", ".lnk", ".dll",
    };

    /// <summary>Split a command line into (imagePath, arguments, needsQuotes).
    /// needsQuotes is true when the image path contains spaces yet the command left it
    /// unquoted — the path should have been placed inside quotation marks.</summary>
    public static (string Image, string Args, bool NeedsQuotes) SplitCommand(string command)
    {
        if (string.IsNullOrWhiteSpace(command)) return ("", "", false);
        command = command.Trim();

        // 1) Quoted image path.
        if (command[0] == '"')
        {
            int end = command.IndexOf('"', 1);
            if (end < 0) return (command.Trim('"'), "", false);
            var image = command[1..end];
            var rest = command.Length > end + 1 ? command[(end + 1)..].Trim() : "";
            return (image, rest, false);
        }

        // 2) No spaces at all → the whole thing is the image (never needs quotes).
        if (!command.Contains(' ')) return (command, "", false);

        // 2b) The ENTIRE unquoted command is itself a real path that exists
        //     (e.g. c:\programData\Microsoft\Windows\Start Menu\Programs\Startup\desktop.ini
        //     — hidden/system files included, any extension). (f)
        try { if (File.Exists(command)) return (command, "", false); } catch { }

        // 3) Unquoted with spaces: find the LONGEST leading prefix that both ends in a
        //    known image extension and exists on disk.
        for (int i = command.Length; i >= 4; i--)
        {
            var sub = command[..i];
            bool extMatch = false;
            foreach (var ext in ImageExts)
                if (sub.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) { extMatch = true; break; }
            if (!extMatch) continue;
            try { if (File.Exists(sub)) return (sub, command[i..].Trim(), sub.Contains(' ')); }
            catch { }
        }

        // 4) No existing image found — fall back to the longest extension-terminated prefix.
        for (int i = command.Length; i >= 4; i--)
        {
            var sub = command[..i];
            foreach (var ext in ImageExts)
                if (sub.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
                    return (sub, command[i..].Trim(), sub.Contains(' '));
        }

        // 5) Plain first-space split (image before the first space has no space itself).
        int sp = command.IndexOf(' ');
        return (command[..sp], command[(sp + 1)..].Trim(), false);
    }
}
