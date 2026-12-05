using System.Diagnostics;
using System.Runtime.InteropServices;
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
        var (image, args, needsQuotes) = SplitCommand(item.Command);
        // (j) .lnk links: verify/measure the TARGET file, not the link container.
        if (image.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
        {
            var target = LnkHelper.GetTarget(image);
            if (!string.IsNullOrEmpty(target)) image = target!;
        }
        item.ImagePath = image;
        item.Arguments = args;
        item.NeedsQuotes = needsQuotes;

        var exists = false;
        try { exists = !string.IsNullOrEmpty(image) && File.Exists(image); } catch { }
        item.FileNotFound = !exists;
        item.IconPath = string.IsNullOrEmpty(image) ? null : image;

        if (!exists)
        {
            item.Kind = PublisherKind.FileNotFound;
            item.Publisher = "";
            item.IsVerified = false;
            return;
        }

        try { var vi = FileVersionInfo.GetVersionInfo(image); if (string.IsNullOrEmpty(item.Description) && !string.IsNullOrEmpty(vi.FileDescription)) item.Description = vi.FileDescription; }
        catch { }

        try { item.FileHash = Sha256(image); } catch { item.FileHash = ""; }

        bool verified = IsAuthenticodeValid(image);
        string publisher = GetPublisherName(image);
        item.Publisher = publisher;
        item.IsVerified = verified;

        if (verified)
            item.Kind = publisher.Contains("Microsoft", StringComparison.OrdinalIgnoreCase)
                ? PublisherKind.Microsoft : PublisherKind.Other;
        else
            item.Kind = PublisherKind.NotVerified;
    }

    /// <summary>Compute SHA256 hex of a file (streamed).</summary>
    public static string Sha256(string path)
    {
        using var sha = SHA256.Create();
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var hash = sha.ComputeHash(fs);
        return Convert.ToHexString(hash);
    }

    /// <summary>
    /// Publisher display name: the Authenticode certificate subject (O= then CN=),
    /// falling back to the file's Copyright then Company version-info fields.
    /// </summary>
    private static string GetPublisherName(string path)
    {
        try
        {
            using var cert = new X509Certificate2(path);
            var name = ExtractOrgOrCn(cert.Subject);
            if (!string.IsNullOrEmpty(name)) return name;
        }
        catch { /* unsigned - no embedded cert */ }

        try
        {
            var vi = FileVersionInfo.GetVersionInfo(path);
            if (!string.IsNullOrEmpty(vi.LegalCopyright)) return CleanCopyright(vi.LegalCopyright!);
            if (!string.IsNullOrEmpty(vi.CompanyName)) return vi.CompanyName!;
        }
        catch { }
        return "";
    }

    /// <summary>Strip a leading (c)/(C)/(copyright symbol) from a copyright string for display.</summary>
    private static string CleanCopyright(string s)
    {
        s = s.Trim();
        foreach (var prefix in new[] { "(c)", "(C)", "\u00a9" })
            if (s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) { s = s[prefix.Length..].Trim(); break; }
        return s;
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

    // ---- Authenticode (WinVerifyTrust) ----

    private static readonly Guid WinTrustActionGenericVerifyV2 =
        new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

    private const uint WTD_UI_NONE = 2;
    private const uint WTD_REVOKE_NONE = 0;
    private const uint WTD_CHOICE_FILE = 1;
    private const uint WTD_STATEACTION_IGNORE = 0;
    private const uint WTD_CACHE_ONLY_URL_RETRIEVAL = 0x00001000;
    private const uint ERROR_SUCCESS = 0;

    /// <summary>Returns true if the file has a valid, trusted Authenticode signature.</summary>
    private static bool IsAuthenticodeValid(string path)
    {
        try
        {
            var fileInfo = new WINTRUST_FILE_INFO
            {
                cbStruct = (uint)Marshal.SizeOf<WINTRUST_FILE_INFO>(),
                pcwszFilePath = path,
                hFile = IntPtr.Zero,
                pgKnownSubject = IntPtr.Zero,
            };
            IntPtr pFileInfo = Marshal.AllocHGlobal((int)fileInfo.cbStruct);
            try
            {
                // fDeleteOld=false — memory is fresh; passing true makes .NET CoTaskMemFree
                // whatever garbage bytes were there, which AVs.
                Marshal.StructureToPtr(fileInfo, pFileInfo, false);
                var wd = new WINTRUST_DATA
                {
                    cbStruct = (uint)Marshal.SizeOf<WINTRUST_DATA>(),
                    pPolicyCallbackData = IntPtr.Zero,
                    pSIPClientData = IntPtr.Zero,
                    dwUIChoice = WTD_UI_NONE,
                    fdwRevocationChecks = WTD_REVOKE_NONE,
                    dwUnionChoice = WTD_CHOICE_FILE,
                    pFile = pFileInfo,
                    dwStateAction = WTD_STATEACTION_IGNORE,
                    hWVTStateData = IntPtr.Zero,
                    pwszURLReference = IntPtr.Zero,
                    dwProvFlags = WTD_CACHE_ONLY_URL_RETRIEVAL,
                    dwUIContext = 0,
                    pSignatureSettings = IntPtr.Zero,
                };
                Guid action = WinTrustActionGenericVerifyV2;
                uint status = WinVerifyTrust(IntPtr.Zero, ref action, ref wd);
                return status == ERROR_SUCCESS;
            }
            finally { Marshal.DestroyStructure<WINTRUST_FILE_INFO>(pFileInfo); Marshal.FreeHGlobal(pFileInfo); }
        }
        catch { return false; }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WINTRUST_FILE_INFO
    {
        public uint cbStruct;
        [MarshalAs(UnmanagedType.LPWStr)] public string pcwszFilePath;
        public IntPtr hFile;
        public IntPtr pgKnownSubject;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WINTRUST_DATA
    {
        public uint cbStruct;
        public IntPtr pPolicyCallbackData;
        public IntPtr pSIPClientData;
        public uint dwUIChoice;
        public uint fdwRevocationChecks;
        public uint dwUnionChoice;
        public IntPtr pFile;
        public uint dwStateAction;
        public IntPtr hWVTStateData;
        public IntPtr pwszURLReference;
        public uint dwProvFlags;
        public uint dwUIContext;
        public IntPtr pSignatureSettings;
    }

    [DllImport("wintrust.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint WinVerifyTrust(IntPtr hwnd, ref Guid pgActionID, ref WINTRUST_DATA pWVTData);
}
