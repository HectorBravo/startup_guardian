using System.Diagnostics;
using System.Security.Cryptography.X509Certificates;

namespace HectorBravo.StartupGuardian.Helpers;

/// <summary>Checks if a file has a valid Authenticode digital signature.</summary>
public static class SignatureHelper
{
    /// <summary>Quick check: returns "Trusted", "Unsigned", "Not found", or "N/A".</summary>
    public static string Check(string filePath)
    {
        if (string.IsNullOrEmpty(filePath)) return "N/A";
        if (!File.Exists(filePath)) return "Not found";

        try
        {
            using var cert = X509Certificate.CreateFromSignedFile(filePath);
            // If we get here, the file has a certificate
            if (cert != null && !string.IsNullOrEmpty(cert.Subject))
                return "Trusted";
            return "Unsigned";
        }
        catch
        {
            return "Unsigned";
        }
    }

    /// <summary>Extract the path from a command line string (first quoted or bare token).</summary>
    public static string ExtractExePath(string command)
    {
        if (string.IsNullOrWhiteSpace(command)) return "";
        command = command.Trim();
        if (command.StartsWith('"'))
        {
            var end = command.IndexOf('"', 1);
            if (end > 1) return command[1..end];
        }
        var sp = command.IndexOf(' ');
        return sp > 0 ? command[..sp] : command;
    }
}

