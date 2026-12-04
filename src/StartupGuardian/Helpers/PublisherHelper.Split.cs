namespace HectorBravo.StartupGuardian.Helpers;

public static partial class PublisherHelper
{
    /// <summary>Split a command line into (imagePath, arguments), honoring quotes.</summary>
    public static (string Image, string Args) SplitCommand(string command)
    {
        if (string.IsNullOrWhiteSpace(command)) return ("", "");
        command = command.Trim();

        if (command[0] == '"')
        {
            int end = command.IndexOf('"', 1);
            if (end < 0) return (command.Trim('"'), "");
            var image = command[1..end];
            var rest = command.Length > end + 1 ? command[(end + 1)..].Trim() : "";
            return (image, rest);
        }

        if (command.Length <= 4 || !command.Contains(' '))
            return (command, "");

        // Unquoted paths that may contain spaces: find an .exe/.bat/.cmd prefix.
        string? candidate = null;
        for (int i = command.Length; i > 0; i--)
        {
            var sub = command[..i];
            if (sub.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                sub.EndsWith(".bat", StringComparison.OrdinalIgnoreCase) ||
                sub.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase))
            {
                candidate = sub;
                break;
            }
            if (command[i - 1] == ' ') break; // no extension before the first space → give up on extension match
        }

        if (candidate == null)
        {
            int idx = command.IndexOf(' ');
            return (command[..idx], command[(idx + 1)..].Trim());
        }
        return (candidate, command[candidate.Length..].Trim());
    }
}
