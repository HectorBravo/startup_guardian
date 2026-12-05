using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;

namespace HectorBravo.StartupGuardian.Helpers;

/// <summary>
/// Minimal VirusTotal v3 client: look up a file by SHA256 and return its detection
/// ratio ("malicious/suspicious"). Serializes requests with a delay to respect the
/// free-tier rate limit. Never throws — returns null on not-found/error.
/// </summary>
public sealed class VirusTotalClient
{
    private const string Endpoint = "https://www.virustotal.com/api/v3/files/";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static DateTime _lastCall = DateTime.MinValue;
    private const double MinIntervalSeconds = 15.0; // stay well under the 4/min free limit

    /// <summary>
    /// Returns a score string like "0/70" (malicious/suspicious) or null if the file
    /// has never been scanned (HTTP 404) or on any error.
    /// </summary>
    public async Task<string?> GetScoreAsync(string sha256, string apiKey, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(sha256) || string.IsNullOrEmpty(apiKey)) return null;

        await Gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            // Throttle to respect the rate limit.
            var wait = (DateTime.UtcNow - _lastCall).TotalSeconds;
            if (wait < MinIntervalSeconds)
                await Task.Delay(TimeSpan.FromSeconds(MinIntervalSeconds - wait), ct).ConfigureAwait(false);
            _lastCall = DateTime.UtcNow;

            using var req = new HttpRequestMessage(HttpMethod.Get, Endpoint + sha256);
            req.Headers.Add("x-apikey", apiKey);
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var resp = await Http.SendAsync(req, ct).ConfigureAwait(false);
            if (resp.StatusCode == HttpStatusCode.NotFound) return null; // never scanned
            if (!resp.IsSuccessStatusCode) return null;

            var body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(body);
            if (!doc.RootElement.TryGetProperty("data", out var data)
                || !data.TryGetProperty("attributes", out var attrs)
                || !attrs.TryGetProperty("last_analysis_stats", out var stats))
                return null;

            int Mal(string k) => stats.TryGetProperty(k, out var v) && v.TryGetInt32(out var n) ? n : 0;
            int malicious = Mal("malicious");
            int suspicious = Mal("suspicious");
            int total = malicious + suspicious + Mal("clean") + Mal("harmless")
                + Mal("undetected") + Mal("timeout") + Mal("failure");
            int detected = malicious + suspicious;
            return $"{detected} / {total}";
        }
        catch
        {
            return null;
        }
        finally
        {
            Gate.Release();
        }
    }
}
