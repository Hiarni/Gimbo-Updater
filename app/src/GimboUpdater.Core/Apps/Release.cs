using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using GimboUpdater.Core.Util;

namespace GimboUpdater.Core.Apps;

/// <param name="Signed">Prüfsumme mit dem Gimbo-Schlüssel signiert; nur dann darf automatisch installiert werden.</param>
/// <param name="News">Hauptpunkte der Release-Notizen in der eingestellten Sprache.</param>
public sealed record Release(
    Version Version,
    string Tag,
    string AssetName,
    Uri AssetUrl,
    long Size,
    string? Sha256,
    bool Signed,
    string[] News,
    Uri PageUrl,
    DateTimeOffset? Published)
{
    public string VersionText => Versions.Text(Version);
}

/// <summary>Neuestes Release eines Repos über die GitHub-API, mit ETag (eine unveränderte Antwort zählt nicht gegen das Limit).</summary>
public sealed class ReleaseClient
{
    private readonly HttpClient _http;
    private readonly Dictionary<string, (string ETag, string Json)> _cache;

    public ReleaseClient(HttpClient http, Dictionary<string, (string ETag, string Json)>? cache = null)
    {
        _http = http;
        _cache = cache ?? new Dictionary<string, (string ETag, string Json)>(StringComparer.OrdinalIgnoreCase);
    }

    public static HttpClient CreateHttp(string version, System.Net.IWebProxy? proxy = null)
    {
        var http = proxy is null ? new HttpClient() : new HttpClient(new SocketsHttpHandler { Proxy = proxy, UseProxy = true });
        http.Timeout = TimeSpan.FromMinutes(20);
        http.DefaultRequestHeaders.UserAgent.ParseAdd("GimboUpdater/" + version);
        http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        http.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
        return http;
    }

    /// <summary>Gespeicherte ETags (über einen Neustart hinweg), damit der erste Lauf nach dem Start nicht das Limit füllt.</summary>
    public Dictionary<string, (string ETag, string Json)> Cache => _cache;

    /// <returns>null, wenn das Repo kein passendes Release hat.</returns>
    /// <exception cref="ReleaseException">Netz, Limit oder Repo nicht öffentlich.</exception>
    public async Task<Release?> LatestAsync(AppInfo app, CancellationToken ct = default)
    {
        var url = $"https://api.github.com/repos/{app.Owner}/{app.Repo}/releases/latest";
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        lock (_cache)
            if (_cache.TryGetValue(app.Repo, out var c)) req.Headers.TryAddWithoutValidation("If-None-Match", c.ETag);
        HttpResponseMessage resp;
        try
        {
            resp = await _http.SendAsync(req, ct).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw new ReleaseException(ReleaseError.Offline, ex.Message);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ReleaseException(ReleaseError.Offline, "Timeout");
        }
        using (resp)
        {
            string json;
            if (resp.StatusCode == HttpStatusCode.NotModified)
            {
                lock (_cache) json = _cache[app.Repo].Json;
            }
            else if (resp.StatusCode == HttpStatusCode.NotFound)
            {
                // kein Release oder privates Repo: für den Updater dasselbe
                throw new ReleaseException(ReleaseError.NotFound, url);
            }
            else if (resp.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
            {
                DateTimeOffset? reset = null;
                if (resp.Headers.TryGetValues("x-ratelimit-reset", out var vals) && long.TryParse(vals.FirstOrDefault(), out var unix))
                    reset = DateTimeOffset.FromUnixTimeSeconds(unix);
                throw new ReleaseException(ReleaseError.RateLimit, reset?.ToLocalTime().ToString("HH:mm") ?? "", reset);
            }
            else
            {
                if (!resp.IsSuccessStatusCode) throw new ReleaseException(ReleaseError.Offline, ((int)resp.StatusCode).ToString());
                json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                if (resp.Headers.ETag?.ToString() is { Length: > 0 } etag)
                    lock (_cache) _cache[app.Repo] = (etag, json);
            }
            return Parse(json, app);
        }
    }

    public static Release? Parse(string json, AppInfo app, string publicKey = Signature.ReleasePublicKey)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (Bool(root, "draft") || Bool(root, "prerelease")) return null;
        var tag = Str(root, "tag_name") ?? "";
        var version = Versions.Parse(tag);
        if (version is null || !root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array) return null;
        var notes = Str(root, "body");
        Uri.TryCreate(Str(root, "html_url"), UriKind.Absolute, out var page);
        DateTimeOffset? published = DateTimeOffset.TryParse(Str(root, "published_at"), out var p) ? p : null;
        var rx = new Regex(app.SetupPattern, RegexOptions.IgnoreCase);
        foreach (var a in assets.EnumerateArray())
        {
            var name = Str(a, "name") ?? "";
            if (!rx.IsMatch(name)) continue;
            if (!Uri.TryCreate(Str(a, "browser_download_url"), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) continue;
            var digest = Str(a, "digest");
            var sha = digest is not null && digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) ? digest[7..].ToLowerInvariant() : null;
            long size = a.TryGetProperty("size", out var s) && s.TryGetInt64(out var sz) ? sz : 0;
            // Die Signatur zählt nur für ein Paket, dessen Name genau diese Version trägt (ein altes signiertes Paket gilt nicht als neues).
            bool signed = sha is not null && Versions.NameHasVersion(name, version) && Signature.IsSigned(notes, name, sha, publicKey);
            return new Release(version, tag, name, uri, size, sha, signed, Changelog.News(notes, L.German),
                page ?? new Uri($"https://github.com/{app.Owner}/{app.Repo}/releases"), published);
        }
        return null;
    }

    private static string? Str(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static bool Bool(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
}

public enum ReleaseError
{
    Offline,
    NotFound,
    RateLimit,
}

public sealed class ReleaseException(ReleaseError kind, string detail, DateTimeOffset? retryAt = null) : Exception(detail)
{
    public ReleaseError Kind { get; } = kind;
    public DateTimeOffset? RetryAt { get; } = retryAt;
}
