using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;
using System.Text.Json;

namespace HectorBravo.StartupGuardian.Helpers;

public sealed partial class UpdateService
{
    private const string RepoApi = "https://api.github.com/repos/HectorBravo/startup_guardian";
    private static readonly HttpClient Http = CreateHttp();

    public sealed record UpdateInfo(DateTime PublishedUtc, string DownloadUrl, string Tag);

    private static HttpClient CreateHttp()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("StartupGuardian-updater");
        http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        var token = GitHubToken();
        if (!string.IsNullOrWhiteSpace(token))
            http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        return http;
    }

    private static string? _cachedToken;
    private static string? GitHubToken()
    {
        if (_cachedToken != null) return _cachedToken == "" ? null : _cachedToken;
        try
        {
            foreach (var name in new[] { "GITHUB_TOKEN", "GH_TOKEN" })
            {
                var t = Environment.GetEnvironmentVariable(name);
                if (!string.IsNullOrWhiteSpace(t)) { _cachedToken = t.Trim(); return _cachedToken; }
            }
            var psi = new ProcessStartInfo("gh", "auth token") { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
            using var p = Process.Start(psi);
            if (p != null && p.WaitForExit(3000) && p.ExitCode == 0)
            {
                var t = p.StandardOutput.ReadToEnd().Trim();
                if (!string.IsNullOrWhiteSpace(t)) { _cachedToken = t; return _cachedToken; }
            }
        }
        catch { }
        _cachedToken = "";
        return null;
    }

    public static string AppExePath
    {
        get
        {
            try
            {
                if (!string.IsNullOrEmpty(Environment.ProcessPath)) return Environment.ProcessPath!;
                var loc = System.Reflection.Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrEmpty(loc)) return loc;
            }
            catch { }
            return AppContext.BaseDirectory;
        }
    }

    public static DateTime BuildStamp
    {
        get
        {
            try { var p = AppExePath; if (File.Exists(p)) return new FileInfo(p).LastWriteTime; }
            catch { }
            return DateTime.MinValue;
        }
    }

    public static string BuildTag => "gui/" + BuildStamp.ToString("yyyyMMdd_HHmm");

    public async Task<UpdateInfo?> CheckAsync(CancellationToken ct = default)
    {
        try
        {
            using var resp = await Http.GetAsync($"{RepoApi}/releases?per_page=100", ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode) return null;
            await using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return null;

            DateTime? bestPublished = null;
            string? bestTag = null, bestUrl = null;
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                if (!el.TryGetProperty("tag_name", out var tagEl)) continue;
                var tag = tagEl.GetString();
                if (tag == null || !tag.StartsWith("gui/", StringComparison.Ordinal)) continue;
                DateTime published = DateTime.MinValue;
                if (!el.TryGetProperty("published_at", out var pa) || pa.ValueKind != JsonValueKind.String)
                    el.TryGetProperty("created_at", out pa);
                if (pa.ValueKind == JsonValueKind.String && DateTimeOffset.TryParse(pa.GetString(), out var parsed))
                    published = parsed.UtcDateTime;
                if ((bestPublished == null || published > bestPublished) &&
                    el.TryGetProperty("assets", out var assets) &&
                    assets.ValueKind == JsonValueKind.Array && assets.GetArrayLength() > 0 &&
                    assets[0].TryGetProperty("browser_download_url", out var dl) &&
                    dl.ValueKind == JsonValueKind.String)
                { bestPublished = published; bestTag = tag; bestUrl = dl.GetString(); }
            }
            if (bestPublished == null || bestUrl == null) return null;
            if (Math.Abs((bestPublished.Value - BuildStamp.ToUniversalTime()).TotalMinutes) < 30) return null;
            return new UpdateInfo(bestPublished.Value, bestUrl, bestTag!);
        }
        catch (OperationCanceledException) { throw; }
        catch { return null; }
    }
}
