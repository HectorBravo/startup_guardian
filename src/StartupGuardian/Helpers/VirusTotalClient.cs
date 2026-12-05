using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;

namespace HectorBravo.StartupGuardian.Helpers;

/// <summary>
/// Minimal VirusTotal v3 client: look up a file by SHA256 and return its detection
/// ratio as "detected/total" from data.attributes.last_analysis_stats, where
/// detected = malicious + suspicious and total = malicious + suspicious + harmless
/// + undetected + timeout (the five canonical v3 stats - never the v2
/// 'positives'/'total' fields). Serializes requests with a delay to respect the
/// free-tier rate limit. Never throws and NEVER auto-retries: on 429/403 (or 204)
/// rate-limit responses it returns a friendly status string that the UI shows
/// verbatim, cached briefly per API key so we do not hammer the service.
/// </summary>
public sealed class VirusTotalClient
{
    private const string Endpoint = "https://www.virustotal.com/api/v3/files/";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static DateTime _lastCall = DateTime.MinValue;
    private const double MinIntervalSeconds = 15.0; // stay well under the 4/min free limit

    // Friendly, UI-displayable status strings (shown verbatim; never "0/0").
    private const string RateLimitedMessage = "rate-limited (wait)";
    private const string QuotaExceededMessage = "daily quota exceeded";
    private const string KeyRejectedMessage = "VT: API key rejected";

    // Per-key cache of rate-limit messages: apiKey -> (expiresUtc, message).
    private static readonly ConcurrentDictionary<string, (DateTime ExpiresUtc, string Message)> LimitCache = new();
    private static readonly TimeSpan ThrottleTtl = TimeSpan.FromSeconds(120);   // 429: short wait
    private static readonly TimeSpan QuotaTtl = TimeSpan.FromMinutes(10);       // quota/key: longer

    /// <summary>
    /// Returns "detected/total" (e.g. "3/72") for the given SHA256, null if the file
    /// has never been scanned (HTTP 404) or on any transport/parse error,
    /// "not checked" when no API key is set, or a friendly rate-limit message
    /// ("rate-limited (wait)" / "daily quota exceeded") on 429/403 responses.
    /// </summary>
    public async Task<string?> GetScoreAsync(string sha256, string apiKey, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(sha256)) return null;
        if (string.IsNullOrEmpty(apiKey)) return "not checked"; // never 0/0

        // Serve a recently-cached limit message instead of re-hitting the API.
        if (LimitCache.TryGetValue(apiKey, out var cached) && cached.ExpiresUtc > DateTime.UtcNow)
            return cached.Message;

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

            // Rate limit / quota / rejected key: report a friendly status, never retry.
            if ((int)resp.StatusCode == 429
                || resp.StatusCode == HttpStatusCode.Forbidden
                || resp.StatusCode == HttpStatusCode.NoContent) // 204: VT quota variant
            {
                var errBody = await SafeReadBodyAsync(resp, ct).ConfigureAwait(false);
                var msg = ClassifyLimitResponse(resp.StatusCode, errBody);
                var ttl = msg == QuotaExceededMessage || msg == KeyRejectedMessage ? QuotaTtl : ThrottleTtl;
                LimitCache[apiKey] = (DateTime.UtcNow.Add(ttl), msg);
                return msg;
            }

            if (!resp.IsSuccessStatusCode) return null;

            var json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("data", out var data)
                || data.ValueKind != JsonValueKind.Object
                || !data.TryGetProperty("attributes", out var attrs)
                || !attrs.TryGetProperty("last_analysis_stats", out var stats))
                return null;

            int Stat(string k) => stats.TryGetProperty(k, out var v) && v.TryGetInt32(out var n) ? n : 0;
            int malicious = Stat("malicious");
            int suspicious = Stat("suspicious");
            // v3 total = sum of the five canonical stats only.
            int total = malicious + suspicious + Stat("harmless") + Stat("undetected") + Stat("timeout");
            return $"{malicious + suspicious} / {total}";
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

    /// <summary>Maps a 429/403/204 response to a friendly, UI-displayable message.</summary>
    private static string ClassifyLimitResponse(HttpStatusCode status, string body)
    {
        if (status == HttpStatusCode.NoContent) return QuotaExceededMessage;
        if (body.Contains("QuotaExceeded", StringComparison.OrdinalIgnoreCase)
            || body.Contains("DailyQuota", StringComparison.OrdinalIgnoreCase)
            || body.Contains("rate limit", StringComparison.OrdinalIgnoreCase))
            return QuotaExceededMessage;
        if (status == HttpStatusCode.Forbidden
            && (body.Contains("UserSuspended", StringComparison.OrdinalIgnoreCase)
                || body.Contains("InvalidApiKey", StringComparison.OrdinalIgnoreCase)
                || body.Contains("IncorrectCredentials", StringComparison.OrdinalIgnoreCase)))
            return KeyRejectedMessage;
        return RateLimitedMessage;
    }

    private static async Task<string> SafeReadBodyAsync(HttpResponseMessage resp, CancellationToken ct)
    {
        try { return await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false); }
        catch { return ""; }
    }
}
