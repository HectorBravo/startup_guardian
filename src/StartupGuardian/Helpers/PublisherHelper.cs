using System.Diagnostics;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using HectorBravo.StartupGuardian.Models;

namespace HectorBravo.StartupGuardian.Helpers;

/// <summary>
/// Enriches a StartupItem with image path/args split, file existence, SHA256,
/// publisher + verification state, and description. Used to drive Autoruns coloring.
/// </summary>
public static partial class PublisherHelper
{
    /// <summary>Populates ImagePath, Arguments, FileNotFound, FileHash, Publisher, IsVerified, Kind, Description.</summary>
    public static void Enrich(StartupItem item)
    {
        var (image, args) = SplitCommand(item.Command);
        item.ImagePath = image;
        item.Arguments = args;

        var exists = false;
        try { exists = !string.IsNullOrEmpty(image) && File.Exists(image); } catch { }
        item.FileNotFound = !exists;
        item.IconPath = string.IsNullOrEmpty(image) ? null : image;

        if (exists)
        {
            try
            {
                var vi = FileVersionInfo.GetVersionInfo(image);
                if (!string.IsNullOrEmpty(vi.FileDescription)) item.Description = vi.FileDescription;
            }
            catch { }

            try { item.FileHash = Sha256(image); } catch { item.FileHash = ""; }

            var (publisher, verified) = GetPublisher(image);
            item.Publisher = publisher;
            item.IsVerified = verified;

            if (verified)
                item.Kind = publisher.Contains("Microsoft", StringComparison.OrdinalIgnoreCase)
                    ? PublisherKind.Microsoft : PublisherKind.Other;
            else
                item.Kind = PublisherKind.NotVerified;
        }
        else
        {
            item.Kind = PublisherKind.FileNotFound;
            item.Publisher = "";
            item.IsVerified = false;
        }
    }

    /// <summary>Compute SHA256 hex of a file (streamed).</summary>
    public static string Sha256(string path)
    {
        using var sha = SHA256.Create();
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var hash = sha.ComputeHash(fs);
        return Convert.ToHexString(hash);
    }

    /// <summary>Returns (publisherName, isValidSignature) from the embedded Authenticode cert.</summary>
    private static (string Publisher, bool Verified) GetPublisher(string path)
    {
        try
        {
            using var cert = new X509Certificate2(path);
            if (cert == null || string.IsNullOrEmpty(cert.Thumbprint))
                return (CompanyNameSafe(path), false);

            using var chain = new X509Chain();
            chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck; // fast; avoid hangs
            chain.ChainPolicy.VerificationFlags = X509VerificationFlags.NoFlag;
            bool valid = chain.Build(cert);

            var name = ExtractOrgOrCn(cert.Subject);
            if (string.IsNullOrEmpty(name)) name = CompanyNameSafe(path);
            return (name, valid);
        }
        catch
        {
            return (CompanyNameSafe(path), false); // unsigned → X509Certificate2 throws
        }
    }

    private static string CompanyNameSafe(string path)
    {
        try { return FileVersionInfo.GetVersionInfo(path).CompanyName ?? ""; } catch { return ""; }
    }

    /// <summary>Extract O= (organization) or CN= from a distinguished name.</summary>
    private static string ExtractOrgOrCn(string subject)
    {
        if (string.IsNullOrEmpty(subject)) return "";
        string? org = null, cn = null;
        foreach (var part in subject.Split(','))
        {
            var kv = part.Split('=', 2);
            if (kv.Length != 2) continue;
            var key = kv[0].Trim();
            var val = kv[1].Trim().Trim('"');
            if (key.Equals("O", StringComparison.OrdinalIgnoreCase)) org = val;
            else if (key.Equals("CN", StringComparison.OrdinalIgnoreCase)) cn = val;
        }
        return org ?? cn ?? "";
    }
}
