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

    /// <summary>Portable ZIP desselben Releases, falls vorhanden.</summary>
    public ReleaseAsset? Portable { get; init; }
}

/// <summary>Eine Datei eines Releases. <paramref name="Sha256"/> ist GitHubs Prüfsumme der Datei; <paramref name="Signed"/>: mit dem Gimbo-Schlüssel signiert.</summary>
public sealed record ReleaseAsset(string Name, Uri Url, long Size, string? Sha256, bool Signed);

/// <summary>
/// Neuestes Release eines Repos. Ohne Anmeldung erlaubt die GitHub-API 60 Abfragen je Stunde und Anschluss, auch „unverändert“ (304) zählt.
/// Deshalb erst die Atom-Liste der Releases (github.com, zählt nicht gegen das Limit) mit ETag: ist sie unverändert, gilt die gemerkte
/// Antwort der API; nur wenn sich ein Release geändert hat, wird die API gefragt.
/// </summary>
public sealed class ReleaseClient
{
    private readonly HttpClient _http;
    private readonly Dictionary<string, (string ETag, string Json, string Feed)> _cache;

    public ReleaseClient(HttpClient http, Dictionary<string, (string ETag, string Json, string Feed)>? cache = null)
    {
        _http = http;
        _cache = cache ?? new Dictionary<string, (string ETag, string Json, string Feed)>(StringComparer.OrdinalIgnoreCase);
    }

    public static HttpClient CreateHttp(string version, System.Net.IWebProxy? proxy = null)
    {
        var http = proxy is null ? new HttpClient() : new HttpClient(new SocketsHttpHandler { Proxy = proxy, UseProxy = true });
        http.Timeout = TimeSpan.FromSeconds(60); // Abfragen ganz, Downloads nur bis zu den Kopfzeilen (danach FileSaver.FetchAsync)
        http.DefaultRequestHeaders.UserAgent.ParseAdd("GimboUpdater/" + version);
        http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        http.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
        return http;
    }

    /// <summary>Gespeicherte Antworten mit ETag der API und der Atom-Liste (über einen Neustart hinweg).</summary>
    public Dictionary<string, (string ETag, string Json, string Feed)> Cache => _cache;

    /// <returns>null, wenn das Repo kein passendes Release hat.</returns>
    /// <exception cref="ReleaseException">Netz, Limit oder Repo nicht öffentlich.</exception>
    public async Task<Release?> LatestAsync(AppInfo app, CancellationToken ct = default) =>
        Parse(await LatestJsonAsync(app.Owner, app.Repo, ct).ConfigureAwait(false), app);

    /// <summary>Neueste Datei eines weiteren Downloads (Android-App, Erweiterung).</summary>
    /// <exception cref="ReleaseException">Netz, Limit oder Repo nicht öffentlich.</exception>
    public async Task<ExtraRelease?> LatestAsync(ExtraInfo extra, CancellationToken ct = default) =>
        ParseExtra(await LatestJsonAsync(extra.Owner, extra.Repo, ct).ConfigureAwait(false), extra);

    private async Task<string> LatestJsonAsync(string owner, string repo, CancellationToken ct)
    {
        (string ETag, string Json, string Feed)? cached;
        lock (_cache) cached = _cache.TryGetValue(repo, out var c) ? c : null;
        // erst die Atom-Liste (vor der API, damit eine Änderung dazwischen beim nächsten Mal auffällt)
        var feed = await FeedTagAsync(owner, repo, cached?.Feed, ct).ConfigureAwait(false);
        if (cached is { } known && feed is not null && feed == known.Feed) return known.Json;
        // Liste neu, API aber noch beim alten Release (kurz nach dem Veröffentlichen): die Liste nicht merken, beim nächsten Mal noch einmal fragen
        var moved = cached is { Feed.Length: > 0 };

        var url = $"https://api.github.com/repos/{owner}/{repo}/releases/latest";
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        if (cached is { } k) req.Headers.TryAddWithoutValidation("If-None-Match", k.ETag);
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
            if (resp.StatusCode == HttpStatusCode.NotModified && cached is { } same)
            {
                json = same.Json;
                lock (_cache) _cache[repo] = (same.ETag, same.Json, moved ? "" : feed ?? "");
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
                    lock (_cache) _cache[repo] = (etag, json, moved && Tag(json) == Tag(cached!.Value.Json) ? "" : feed ?? "");
            }
            return json;
        }
    }

    private static string? Tag(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.TryGetProperty("tag_name", out var t) ? t.GetString() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>ETag der Atom-Liste der Releases; bei 304 der bekannte. null: nicht erreichbar, dann entscheidet die API.</summary>
    private async Task<string?> FeedTagAsync(string owner, string repo, string? known, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"https://github.com/{owner}/{repo}/releases.atom");
        if (known is { Length: > 0 }) req.Headers.TryAddWithoutValidation("If-None-Match", known);
        try
        {
            using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if (resp.StatusCode == HttpStatusCode.NotModified) return known;
            return resp.IsSuccessStatusCode && resp.Headers.ETag?.ToString() is { Length: > 0 } etag ? etag : null;
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return null;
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
        if (FindAsset(assets, app.SetupPattern, version, notes, publicKey) is not { } setup) return null;
        var portable = app.PortablePattern.Length > 0 ? FindAsset(assets, app.PortablePattern, version, notes, publicKey) : null;
        return new Release(version, tag, setup.Name, setup.Url, setup.Size, setup.Sha256, setup.Signed, Changelog.News(notes, L.German),
            page ?? new Uri($"https://github.com/{app.Owner}/{app.Repo}/releases"), published) { Portable = portable };
    }

    public static ExtraRelease? ParseExtra(string json, ExtraInfo extra, string publicKey = Signature.ReleasePublicKey)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (Bool(root, "draft") || Bool(root, "prerelease") || !root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array) return null;
        // manche Releases tragen keine Versionsnummer im Tag (FACommands): dann ohne Version zeigen
        var version = Versions.Parse(Str(root, "tag_name") ?? "");
        if (FindAsset(assets, extra.AssetPattern, version, Str(root, "body"), publicKey) is not { } asset) return null;
        Uri.TryCreate(Str(root, "html_url"), UriKind.Absolute, out var page);
        return new ExtraRelease(version is null ? null : Versions.Text(version), asset, page ?? extra.RepoUrl);
    }

    /// <summary>Erste Datei, deren Name zum Muster passt und die über https kommt.</summary>
    private static ReleaseAsset? FindAsset(JsonElement assets, string pattern, Version? version, string? notes, string publicKey)
    {
        var rx = new Regex(pattern, RegexOptions.IgnoreCase);
        foreach (var a in assets.EnumerateArray())
        {
            var name = Str(a, "name") ?? "";
            if (!rx.IsMatch(name)) continue;
            if (!Uri.TryCreate(Str(a, "browser_download_url"), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) continue;
            var digest = Str(a, "digest");
            var sha = digest is not null && digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) ? digest[7..].ToLowerInvariant() : null;
            long size = a.TryGetProperty("size", out var s) && s.TryGetInt64(out var sz) ? sz : 0;
            // Die Signatur zählt nur für ein Paket, dessen Name genau diese Version trägt (ein altes signiertes Paket gilt nicht als neues).
            bool signed = sha is not null && version is not null && Versions.NameHasVersion(name, version) && Signature.IsSigned(notes, name, sha, publicKey);
            return new ReleaseAsset(name, uri, size, sha, signed);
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
