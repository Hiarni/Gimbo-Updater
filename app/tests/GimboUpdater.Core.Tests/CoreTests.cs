using System.Security.Cryptography;
using System.Text.Json;
using GimboUpdater.Core.Admin;
using GimboUpdater.Core.Apps;
using GimboUpdater.Core.Settings;
using GimboUpdater.Core.Util;

namespace GimboUpdater.Core.Tests;

public class VersionTests
{
    [Theory]
    [InlineData("v1.2.3", "1.2.3")]
    [InlineData("1.2", "1.2.0")]
    [InlineData("Gimbo Wall 3.2.1", "3.2.1")]
    [InlineData("v4.0.5-beta", "4.0.5")]
    public void Parse(string text, string expected) => Assert.Equal(expected, Versions.Text(Versions.Parse(text)!));

    [Fact]
    public void ParseNothing() => Assert.Null(Versions.Parse("keine"));

    [Theory]
    [InlineData("Gimbo-Wall-Setup-v3.2.1.exe", "3.2.1", true)]
    [InlineData("GimboStats-Setup-3.5.5-x64.exe", "3.5.5", true)]
    [InlineData("Gimbo-Calendar-2.34.0.apk", "2.34.0", true)]
    [InlineData("Gimbo-Gallery-2.33.1.apk", "2.33.1", true)]
    [InlineData("Gimbo-Wall-Setup-v3.2.10.exe", "3.2.1", false)]
    [InlineData("Gimbo-Wall-Setup-v13.2.1.exe", "3.2.1", false)]
    [InlineData("Gimbo-Wall-Setup-v3.2.0.exe", "3.2.1", false)]
    public void NameHasVersion(string name, string version, bool expected) =>
        Assert.Equal(expected, Versions.NameHasVersion(name, Version.Parse(version)));
}

public class SignatureTests
{
    internal static (string PublicKey, Func<string, string, string> Sign) NewKey()
    {
        var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var pub = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        return (pub, (name, sha) => Convert.ToBase64String(key.SignData(System.Text.Encoding.UTF8.GetBytes($"{name}\n{sha}"), HashAlgorithmName.SHA256)));
    }

    private const string Sha = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    [Fact]
    public void ValidSignature()
    {
        var (pub, sign) = NewKey();
        var notes = $"Text\n<!-- gimbo-signature\nGimbo-Wall-Setup-v3.3.0.exe {sign("Gimbo-Wall-Setup-v3.3.0.exe", Sha)}\n-->";
        Assert.True(Signature.IsSigned(notes, "Gimbo-Wall-Setup-v3.3.0.exe", Sha, pub));
    }

    [Fact]
    public void OtherChecksumOrNameFails()
    {
        var (pub, sign) = NewKey();
        var notes = $"<!-- gimbo-signature\nGimbo-Wall-Setup-v3.3.0.exe {sign("Gimbo-Wall-Setup-v3.3.0.exe", Sha)}\n-->";
        Assert.False(Signature.IsSigned(notes, "Gimbo-Wall-Setup-v3.3.0.exe", Sha.Replace('0', '1'), pub));
        Assert.False(Signature.IsSigned(notes, "Gimbo-Wall-Setup-v3.3.1.exe", Sha, pub));
    }

    [Fact]
    public void OtherKeyFails()
    {
        var (_, sign) = NewKey();
        var notes = $"Gimbo-Wall-Setup-v3.3.0.exe {sign("Gimbo-Wall-Setup-v3.3.0.exe", Sha)}";
        Assert.False(Signature.IsSigned(notes, "Gimbo-Wall-Setup-v3.3.0.exe", Sha));
    }
}

public class ReleaseTests
{
    private const string Sha = "aa23456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    private static string Json(string tag, string asset, string notes, bool draft = false, string? url = null) => JsonSerializer.Serialize(new
    {
        tag_name = tag,
        draft,
        prerelease = false,
        body = notes,
        html_url = "https://github.com/Hiarni/Gimbo-Wall/releases/tag/" + tag,
        published_at = "2026-12-20T10:00:00Z",
        assets = new object[]
        {
            new { name = "Gimbo-Wall-v3.3.0-Portable-win-x64.zip", browser_download_url = "https://github.com/Hiarni/Gimbo-Wall/releases/download/v3.3.0/x.zip", size = 10, digest = "sha256:" + Sha },
            new { name = asset, browser_download_url = url ?? $"https://github.com/Hiarni/Gimbo-Wall/releases/download/{tag}/{asset}", size = 6_400_000, digest = "sha256:" + Sha.ToUpperInvariant() },
        },
    });

    [Fact]
    public void PicksSetupAndChecksSignature()
    {
        var (pub, sign) = SignatureTests.NewKey();
        var wall = Catalog.Find("Gimbo-Wall")!;
        var notes = "### Deutsch\n* Regeln gruppieren\n### English\n* Group rules\n<!-- gimbo-signature\nGimbo-Wall-Setup-v3.3.0.exe " + sign("Gimbo-Wall-Setup-v3.3.0.exe", Sha) + "\n-->";
        var r = ReleaseClient.Parse(Json("v3.3.0", "Gimbo-Wall-Setup-v3.3.0.exe", notes), wall, pub)!;
        Assert.Equal("3.3.0", r.VersionText);
        Assert.Equal("Gimbo-Wall-Setup-v3.3.0.exe", r.AssetName);
        Assert.Equal(Sha, r.Sha256);
        Assert.True(r.Signed);
        Assert.Single(r.News);
        Assert.Equal("Gimbo-Wall-v3.3.0-Portable-win-x64.zip", r.Portable?.Name);
        Assert.False(r.Portable!.Signed); // nur das Setup trägt hier eine Signatur
        Installer.CheckTrust(wall, r);
    }

    [Fact]
    public void OldSignedPackageUnderNewTagIsNotSigned()
    {
        var (pub, sign) = SignatureTests.NewKey();
        var wall = Catalog.Find("Gimbo-Wall")!;
        // Setup der alten Version, aber im Release v3.4.0: passt nicht zum Muster der Version
        var notes = "Gimbo-Wall-Setup-v3.3.0.exe " + sign("Gimbo-Wall-Setup-v3.3.0.exe", Sha);
        var r = ReleaseClient.Parse(Json("v3.4.0", "Gimbo-Wall-Setup-v3.3.0.exe", notes), wall, pub)!;
        Assert.False(r.Signed);
        Assert.Throws<InvalidOperationException>(() => Installer.CheckTrust(wall, r));
    }

    [Fact]
    public void ForeignDownloadUrlIsRejected()
    {
        var (pub, sign) = SignatureTests.NewKey();
        var wall = Catalog.Find("Gimbo-Wall")!;
        var notes = "Gimbo-Wall-Setup-v3.3.0.exe " + sign("Gimbo-Wall-Setup-v3.3.0.exe", Sha);
        var r = ReleaseClient.Parse(Json("v3.3.0", "Gimbo-Wall-Setup-v3.3.0.exe", notes, url: "https://github.com/Fremd/Gimbo-Wall/releases/download/v3.3.0/Gimbo-Wall-Setup-v3.3.0.exe"), wall, pub)!;
        Assert.True(r.Signed);
        Assert.Throws<InvalidOperationException>(() => Installer.CheckTrust(wall, r));
    }

    [Fact]
    public void ExtraWithAndWithoutVersion()
    {
        var home = Extras.All.First(e => e.Repo == "Gimbo-Home");
        var json = JsonSerializer.Serialize(new
        {
            tag_name = "v1.6.3", draft = false, prerelease = false, body = "", html_url = "https://github.com/Hiarni/Gimbo-Home/releases/tag/v1.6.3",
            assets = new object[]
            {
                new { name = "Gimbo-Home.apk", browser_download_url = "https://github.com/Hiarni/Gimbo-Home/releases/download/v1.6.3/Gimbo-Home.apk", size = 5, digest = "sha256:" + Sha },
                new { name = "Gimbo-Home-v1.6.3.apk", browser_download_url = "https://github.com/Hiarni/Gimbo-Home/releases/download/v1.6.3/Gimbo-Home-v1.6.3.apk", size = 9, digest = "sha256:" + Sha },
            },
        });
        var r = ReleaseClient.ParseExtra(json, home)!;
        Assert.Equal("1.6.3", r.VersionText);
        Assert.Equal("Gimbo-Home-v1.6.3.apk", r.Asset.Name);
        Assert.Equal(Sha, r.Asset.Sha256);

        var fa = Extras.All.First(e => e.Repo == "FACommands");
        json = JsonSerializer.Serialize(new
        {
            tag_name = "FACommands", draft = false, prerelease = false, body = "", html_url = "https://github.com/Hiarni/FACommands/releases/tag/FACommands",
            assets = new object[] { new { name = "FACommands.dll", browser_download_url = "https://github.com/Hiarni/FACommands/releases/download/FACommands/FACommands.dll", size = 7, digest = "sha256:" + Sha } },
        });
        r = ReleaseClient.ParseExtra(json, fa)!;
        Assert.Null(r.VersionText);
        Assert.False(r.Asset.Signed);
    }

    [Theory]
    [InlineData("Gimbo-Calendar", "v2.35.0", "Gimbo-Calendar-2.35.0.apk")]
    [InlineData("Gimbo-Gallery", "v2.34.0", "Gimbo-Gallery-2.34.0.apk")]
    public void SignedApkIsRecognized(string repo, string tag, string apk)
    {
        var (pub, sign) = SignatureTests.NewKey();
        var json = JsonSerializer.Serialize(new
        {
            tag_name = tag, draft = false, prerelease = false,
            body = "<!-- gimbo-signature\n" + apk + " " + sign(apk, Sha) + "\n-->", html_url = $"https://github.com/Hiarni/{repo}/releases/tag/{tag}",
            assets = new object[] { new { name = apk, browser_download_url = $"https://github.com/Hiarni/{repo}/releases/download/{tag}/{apk}", size = 9, digest = "sha256:" + Sha } },
        });
        var extra = Extras.All.Single(e => e.Repo == repo);
        Assert.True(ReleaseClient.ParseExtra(json, extra, pub)!.Asset.Signed);
        Assert.False(ReleaseClient.ParseExtra(json, extra)!.Asset.Signed); // fremder Schlüssel
    }

    /// <summary>Antwortet wie github.com: Atom-Liste und API mit ETag, zählt die API-Abfragen.</summary>
    private sealed class FakeGitHub : HttpMessageHandler
    {
        public string Feed = "W/\"f1\"";
        public bool FeedDown;
        public int Api;
        public string Json = "";
        public string Tag = "\"a1\"";

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var sent = request.Headers.TryGetValues("If-None-Match", out var v) ? v.First() : null;
            HttpResponseMessage r;
            if (request.RequestUri!.Host == "github.com")
            {
                if (FeedDown) throw new HttpRequestException("weg");
                r = new HttpResponseMessage(sent == Feed ? System.Net.HttpStatusCode.NotModified : System.Net.HttpStatusCode.OK) { Content = new StringContent("<feed/>") };
                r.Headers.ETag = System.Net.Http.Headers.EntityTagHeaderValue.Parse(Feed);
                return Task.FromResult(r);
            }
            Api++;
            r = new HttpResponseMessage(sent == Tag ? System.Net.HttpStatusCode.NotModified : System.Net.HttpStatusCode.OK) { Content = new StringContent(Json) };
            r.Headers.ETag = new System.Net.Http.Headers.EntityTagHeaderValue(Tag);
            return Task.FromResult(r);
        }
    }

    [Fact]
    public async Task ApiOnlyWhenTheReleaseFeedChanged()
    {
        var gh = new FakeGitHub { Json = Json("v3.3.0", "Gimbo-Wall-Setup-v3.3.0.exe", "") };
        using var http = new HttpClient(gh);
        var client = new ReleaseClient(http);
        var wall = Catalog.Find("Gimbo-Wall")!;
        Assert.Equal("3.3.0", (await client.LatestAsync(wall))!.VersionText);
        Assert.Equal(1, gh.Api);
        await client.LatestAsync(wall); // nichts geändert: keine API-Abfrage
        await client.LatestAsync(wall);
        Assert.Equal(1, gh.Api);
        gh.Feed = "W/\"f2\""; // ein Release hat sich geändert
        Assert.Equal("3.3.0", (await client.LatestAsync(wall))!.VersionText);
        Assert.Equal(2, gh.Api);
        await client.LatestAsync(wall); // die API kannte noch kein neues Release: einmal nachfragen
        Assert.Equal(3, gh.Api);
        await client.LatestAsync(wall); // bestätigt, ab jetzt wieder ohne API
        Assert.Equal(3, gh.Api);
        gh.FeedDown = true; // Atom-Liste nicht erreichbar: die API entscheidet wie früher
        await client.LatestAsync(wall);
        Assert.Equal(4, gh.Api);

        // nach einem Neustart aus der gespeicherten Liste: wieder ohne API
        gh.FeedDown = false;
        var again = new ReleaseClient(http, new(client.Cache, StringComparer.OrdinalIgnoreCase));
        await again.LatestAsync(wall);
        await again.LatestAsync(wall);
        Assert.Equal(5, gh.Api); // einmal, weil die Atom-Liste eben ausgefallen war, danach nicht mehr
    }

    [Theory]
    [InlineData(false)] // API antwortet 304
    [InlineData(true)]  // API antwortet neu, aber mit dem alten Release
    public async Task ReleaseBehindTheFeedIsFoundNextTime(bool newTag)
    {
        var gh = new FakeGitHub { Json = Json("v3.3.0", "Gimbo-Wall-Setup-v3.3.0.exe", "") };
        using var http = new HttpClient(gh);
        var client = new ReleaseClient(http);
        var wall = Catalog.Find("Gimbo-Wall")!;
        await client.LatestAsync(wall);
        gh.Feed = "W/\"f2\""; // 3.4.0 steht schon in der Atom-Liste, die API liefert noch 3.3.0
        if (newTag) gh.Tag = "\"a1b\"";
        Assert.Equal("3.3.0", (await client.LatestAsync(wall))!.VersionText);
        gh.Json = Json("v3.4.0", "Gimbo-Wall-Setup-v3.4.0.exe", "");
        gh.Tag = "\"a2\"";
        Assert.Equal("3.4.0", (await client.LatestAsync(wall))!.VersionText);
    }

    [Fact]
    public void DraftIsIgnored()
    {
        var wall = Catalog.Find("Gimbo-Wall")!;
        Assert.Null(ReleaseClient.Parse(Json("v3.3.0", "Gimbo-Wall-Setup-v3.3.0.exe", "", draft: true), wall));
    }
}

public class CatalogTests
{
    [Theory]
    [InlineData("Gimbo-Backup", "Gimbo-Backup-Setup-v2.8.0.exe")]
    [InlineData("Gimbo-Converter", "Gimbo-Converter-Setup-v4.0.5.exe")]
    [InlineData("Gimbo-Defragger", "Gimbo-Defragger-Setup-v3.0.4.exe")]
    [InlineData("Gimbo-Wall", "Gimbo-Wall-Setup-v3.2.1.exe")]
    [InlineData("Gimbo-Viewer", "Gimbo-Viewer-Setup-v1.1.0.exe")]
    [InlineData("Gimbo-Air", "Gimbo-Air-Setup-v1.4.0.exe")]
    [InlineData("Gimbo-Covery", "Gimbo-Covery-Setup-v1.2.1.exe")]
    [InlineData("Gimbo-Audioman", "Gimbo-Audioman-Setup-v1.3.2.exe")]
    [InlineData("Gimbo-Shot", "Gimbo-Shot-Setup-v1.1.0.exe")]
    [InlineData("Gimbo-Start", "Gimbo-Start-Setup-v0.1.0.exe")]
    [InlineData("Gimbo-Locker", "Gimbo-Locker-Setup-v1.2.2.exe")]
    [InlineData("Gimbo-Stats", "GimboStats-Setup-3.5.5-x64.exe")]
    [InlineData("GUI-for-IPBan", "GUI-for-IPBan-Setup-v1.1.3.exe")]
    [InlineData("Materialmanager", "Materialmanager-Setup-v0.3.1.exe")]
    [InlineData("Steam-Art-Manager", "Steam.Art.Manager_3.33.0_x64_en-US.msi")]
    [InlineData("Green-Curve", "greencurve-0.34.0-windows-x64-setup.exe")]
    [InlineData("Gimbo-Updater", "Gimbo-Updater-Setup-v0.1.0.exe")]
    public void SetupPatternMatchesRealAssetName(string repo, string asset)
    {
        var app = Catalog.Find(repo)!;
        Assert.Matches(app.SetupPattern, asset);
        Assert.DoesNotMatch(app.SetupPattern, Path.ChangeExtension(asset, ".zip"));
        Assert.DoesNotMatch(app.SetupPattern, asset + ".sha256");
    }

    [Theory]
    [InlineData("Gimbo-Backup", "Gimbo-Backup-v2.8.0.zip")]
    [InlineData("Gimbo-Defragger", "Gimbo-Defragger-v3.0.6.zip")]
    [InlineData("Gimbo-Wall", "Gimbo-Wall-v3.2.1-Portable-win-x64.zip")]
    [InlineData("Gimbo-Viewer", "Gimbo-Viewer-v1.1.0-Portable-win-x64.zip")]
    [InlineData("Gimbo-Shot", "Gimbo-Shot-v1.1.0.zip")]
    [InlineData("Gimbo-Start", "Gimbo-Start-v0.1.0-Portable-win-x64.zip")]
    [InlineData("Gimbo-Locker", "Gimbo-Locker-v1.2.2-Portable-win-x64.zip")]
    [InlineData("Gimbo-Stats", "GimboStats-3.5.5-x64.zip")]
    [InlineData("GUI-for-IPBan", "GUI-for-IPBan-v1.1.3.zip")]
    [InlineData("Materialmanager", "Materialmanager-v0.3.1-Portable-win-x64.zip")]
    [InlineData("Green-Curve", "greencurve-0.34.0-windows-x64.7z")]
    [InlineData("Gimbo-Updater", "Gimbo-Updater-v1.1.0.zip")]
    public void PortablePatternMatchesRealAssetName(string repo, string asset)
    {
        var app = Catalog.Find(repo)!;
        Assert.Matches(app.PortablePattern, asset);
        Assert.DoesNotMatch(app.PortablePattern, "Update-" + asset);
        Assert.DoesNotMatch(app.PortablePattern, app.Repo + "-Setup-v1.0.0.exe");
    }

    [Theory]
    [InlineData("Gimbo-Calendar", "Gimbo-Calendar-2.34.0.apk")]
    [InlineData("Gimbo-Gallery", "Gimbo-Gallery-2.33.1.apk")]
    [InlineData("Gimbo-Air", "Gimbo-Air-v1.4.0.apk")]
    [InlineData("Gimbo-Home", "Gimbo-Home-v1.6.3.apk")]
    [InlineData("Gimbo-Weather", "Gimbo-Weather-v0.1.0.apk")]
    [InlineData("Gimbo-Auth", "Gimbo-Auth-v0.1.8.apk")]
    [InlineData("WiFi-Disabler", "WiFi-Disabler-v1.2.0.apk")]
    [InlineData("Gimbo-Launcher", "Gimbo-Launcher-v2.1.10.apk")]
    [InlineData("Ephyro", "Ephyro-v0.7.0.apk")]
    [InlineData("Rainmeter-Sonder", "Sonder-v26.12.17.rmskin")]
    [InlineData("FluentBird", "FluentBird-v1.3.2.zip")]
    [InlineData("GMod-Server-Sounds", "serversounds-1.2.0.zip")]
    [InlineData("FACommands", "FACommands.dll")]
    public void ExtraPatternMatchesRealAssetName(string repo, string asset)
    {
        var e = Extras.All.Single(x => x.Repo == repo);
        Assert.Matches(e.AssetPattern, asset);
        Assert.DoesNotMatch(e.AssetPattern, "x" + asset);
    }

    [Fact]
    public void EveryRepoOnce()
    {
        Assert.Equal(Extras.All.Count, Extras.All.Select(e => e.Repo).Distinct().Count());
        // Gimbo Air ist am PC eine App des Updaters und am Handy ein Download, sonst überschneiden sich die Listen nicht
        Assert.Equal(["Gimbo-Air"], Extras.All.Select(e => e.Repo).Intersect(Catalog.All.Select(a => a.Repo)));
    }

    [Fact]
    public void ReposAndKeysAreUnique()
    {
        Assert.Equal(Catalog.All.Count, Catalog.All.Select(a => a.Repo).Distinct().Count());
        Assert.Equal(Catalog.All.Count, Catalog.All.Select(a => a.UninstallKey).Distinct().Count());
        foreach (var a in Catalog.All.Where(a => a.UninstallKey.EndsWith("_is1")))
            Assert.True(Guid.TryParse(a.UninstallKey[1..^5], out _), a.Repo);
    }
}

public class DetectorTests
{
    private static readonly AppInfo Converter = Catalog.Find("Gimbo-Converter")!;

    [Theory]
    [InlineData("\"C:\\P\\App.exe\",0", "C:\\P\\App.exe")]
    [InlineData("C:\\P\\App.exe,0", "C:\\P\\App.exe")]
    [InlineData("C:\\P\\App.exe", "C:\\P\\App.exe")]
    public void IconPath(string raw, string expected) => Assert.Equal(expected, Detector.IconPath(raw));

    /// <summary>Eigener Zweig unter HKCU statt des echten Uninstall-Schlüssels.</summary>
    private static void WithKey(Action<Microsoft.Win32.RegistryKey> test)
    {
        var path = @"Software\GimboUpdaterTest-" + Guid.NewGuid().ToString("N");
        using var root = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(path);
        try { test(root); }
        finally { Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(path); }
    }

    private static void Entry(Microsoft.Win32.RegistryKey root, string key, string name, string version, int? msi)
    {
        using var k = root.CreateSubKey(key);
        k.SetValue("DisplayName", name);
        k.SetValue("DisplayVersion", version);
        k.SetValue("InstallLocation", @"C:\P\" + name + @"\");
        if (msi is { } m) k.SetValue("WindowsInstaller", m);
    }

    [Fact]
    public void FindsMsiByNameWhateverItsProductCode() => WithKey(root =>
    {
        var sam = Catalog.Find("Steam-Art-Manager")!;
        Assert.Null(Detector.Under(root, sam, true));
        Entry(root, Guid.NewGuid().ToString("B"), "Steam Art Manager Tools", "9.0.0", 1); // anderer Name
        Entry(root, Guid.NewGuid().ToString("B"), "Steam Art Manager", "9.0.0", null);    // kein MSI
        Entry(root, "Steam Art Manager", "Steam Art Manager", "9.0.0", 1);                // kein ProductCode
        Assert.Null(Detector.Under(root, sam, true));
        Entry(root, Guid.NewGuid().ToString("B"), "Steam Art Manager", "3.34.0", 1);
        Entry(root, Guid.NewGuid().ToString("B"), "Steam Art Manager", "3.33.0", 1); // Rest einer alten Fassung
        var i = Detector.Under(root, sam, true)!;
        Assert.Equal("3.34.0", i.VersionText);
        Assert.Equal(@"C:\P\Steam Art Manager", i.Folder);
    });

    [Fact]
    public void OtherAppsAreFoundByTheirKeyOnly() => WithKey(root =>
    {
        Entry(root, Guid.NewGuid().ToString("B"), "Green Curve", "9.0.0", 1);
        Assert.Null(Detector.Under(root, Catalog.Find("Green-Curve")!, true));
        Entry(root, "Green Curve", "Green Curve", "0.35.0", null);
        Assert.Equal("0.35.0", Detector.Under(root, Catalog.Find("Green-Curve")!, true)!.VersionText);
    });

    [Theory]
    [InlineData(null, "/i \"C:\\d\\a.msi\" /qn /norestart")]
    [InlineData(@"D:\Meine Apps\SAM\", "/i \"C:\\d\\a.msi\" /qn /norestart INSTALLDIR=\"D:\\Meine Apps\\SAM\"")]
    public void MsiKeepsTheFolder(string? folder, string expected) => Assert.Equal(expected, Installer.MsiArguments(@"C:\d\a.msi", "/qn /norestart", folder));

    [Fact]
    public void FindsOldExeName()
    {
        var i = Detector.FromValues(Converter, "4.0.5", @"C:\Users\x\AppData\Local\Programs\Gimbo Converter\", null, false,
            p => p.EndsWith("Gimbo Konverter.exe"))!;
        Assert.Equal("4.0.5", i.VersionText);
        Assert.EndsWith("Gimbo Konverter.exe", i.Exe);
        Assert.Equal(@"C:\Users\x\AppData\Local\Programs\Gimbo Converter", i.Folder);
    }

    [Fact]
    public void FolderFromIconWhenLocationMissing()
    {
        var i = Detector.FromValues(Converter, "4.0.5", null, @"C:\X\Gimbo Converter.exe", true, _ => true)!;
        Assert.Equal(@"C:\X", i.Folder);
        Assert.True(i.PerMachine);
    }

    [Theory]
    [InlineData("1.4.0", "1.5.1", "1.5.1")]          // Gimbo Air hat nur seine EXE getauscht
    [InlineData("1.4.0", "1.5.1+92b83faaed", "1.5.1")]
    [InlineData("1.5.1", "1.4.0", "1.5.1")]
    [InlineData("1.4.0", "", "1.4.0")]
    [InlineData("1.4.0", null, "1.4.0")]
    public void NewerExeBeatsTheEntry(string entry, string? exe, string expected) =>
        Assert.Equal(expected, Detector.FromValues(Converter, entry, @"C:\X", null, false, _ => true, _ => exe)!.VersionText);

    [Fact]
    public void NoVersionNoInstall() => Assert.Null(Detector.FromValues(Converter, "", "C:\\X", null, false, _ => true));
}

public class SettingsTests
{
    [Fact]
    public void PerAppPolicy()
    {
        var s = new AppSettings { Mode = UpdateMode.Notify };
        s.For("Gimbo-Wall").Policy = AppPolicy.Auto;
        s.For("Gimbo-Stats").Policy = AppPolicy.Ignore;
        Assert.Equal(UpdateMode.Auto, s.Effective("Gimbo-Wall"));
        Assert.Equal(UpdateMode.Off, s.Effective("Gimbo-Stats"));
        Assert.Equal(UpdateMode.Notify, s.Effective("Gimbo-Viewer"));
        s.Mode = UpdateMode.Off;
        Assert.Equal(UpdateMode.Off, s.Effective("Gimbo-Wall"));
    }

    [Fact]
    public void RoundTrip()
    {
        var dir = Path.Combine(Path.GetTempPath(), "gu-test-" + Guid.NewGuid().ToString("N")[..6]);
        try
        {
            var store = new SettingsStore(dir);
            var s = new AppSettings { Mode = UpdateMode.Auto, CheckHours = 12 };
            s.For("gimbo-wall").SkipVersion = "3.3.0";
            s.AddHistory("Gimbo-Wall", "3.2.1", true);
            store.Save(s);
            var t = store.Load();
            Assert.Equal(UpdateMode.Auto, t.Mode);
            Assert.Equal(12, t.CheckHours);
            Assert.Equal("3.3.0", t.For("Gimbo-Wall").SkipVersion);
            Assert.Single(t.History);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void ThemeIsKeptAndOlderFilesFollowWindows()
    {
        var dir = Path.Combine(Path.GetTempPath(), "gu-test-" + Guid.NewGuid().ToString("N")[..6]);
        try
        {
            var store = new SettingsStore(dir);
            store.Save(new AppSettings { Theme = ThemeChoice.Warm });
            Assert.Equal(ThemeChoice.Warm, store.Load().Theme);

            // Datei von 1.3.1 und älter: kein Eintrag, alles andere bleibt
            File.WriteAllText(store.File, """{ "Mode": "Auto", "NavLabels": false }""");
            var old = store.Load();
            Assert.Equal(ThemeChoice.System, old.Theme);
            Assert.Equal(UpdateMode.Auto, old.Mode);
            Assert.False(old.NavLabels);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void BrieflyLockedFileIsReadAndSavedLater()
    {
        var dir = Path.Combine(Path.GetTempPath(), "gu-test-" + Guid.NewGuid().ToString("N")[..6]);
        try
        {
            var store = new SettingsStore(dir);
            store.Save(new AppSettings { Mode = UpdateMode.Off });
            // wie ein Virenscanner oder eine Sicherung: kurz ganz gesperrt
            var free = ReleaseSoon(new FileStream(store.File, FileMode.Open, FileAccess.Read, FileShare.None));
            Assert.Equal(UpdateMode.Off, store.Load().Mode);
            free.Join();
            free = ReleaseSoon(new FileStream(store.File, FileMode.Open, FileAccess.Read, FileShare.Read));
            store.Save(new AppSettings { Mode = UpdateMode.Auto });
            free.Join();
            Assert.Equal(UpdateMode.Auto, store.Load().Mode);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    /// <summary>Eigener Thread: auf dem Bau-Server sind die Pool-Threads mit anderen Tests belegt, eine Task gäbe die Datei zu spät frei.</summary>
    private static Thread ReleaseSoon(FileStream fs)
    {
        var t = new Thread(() =>
        {
            Thread.Sleep(200);
            fs.Dispose();
        });
        t.Start();
        return t;
    }

    [Fact]
    public void LockedFileIsNeverReplacedByDefaults()
    {
        var dir = Path.Combine(Path.GetTempPath(), "gu-test-" + Guid.NewGuid().ToString("N")[..6]);
        try
        {
            new SettingsStore(dir).Save(new AppSettings { Mode = UpdateMode.Off });
            var store = new SettingsStore(dir);
            AppSettings s;
            using (new FileStream(store.File, FileMode.Open, FileAccess.Read, FileShare.None)) s = store.Load();
            store.Save(s);
            Assert.Equal(UpdateMode.Off, new SettingsStore(dir).Load().Mode);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}

public class AdminTests
{
    [Fact]
    public void TaskRunsAsSystemAndOnlyTheAdminArgument()
    {
        var xml = AdminBridge.TaskXml(@"C:\Program Files\Gimbo<Updater\Gimbo Updater.exe");
        Assert.Contains("Gimbo&lt;Updater", xml);
        // nicht im Benutzerkonto: dessen Umgebungsvariablen könnten eine DLL in den Prozess mit Adminrechten laden
        Assert.Contains("<UserId>S-1-5-18</UserId>", xml);
        Assert.DoesNotContain("InteractiveToken", xml);
        Assert.Contains("(A;;GRGX;;;AU)", xml);
        Assert.Contains("<Arguments>--admin-run</Arguments>", xml);
        Assert.Contains("<RunLevel>HighestAvailable</RunLevel>", xml);
        Assert.DoesNotContain("<Triggers>", xml);
        System.Xml.Linq.XDocument.Parse(xml.TrimStart());
    }

    private static string TempDir()
    {
        var d = Path.Combine(Path.GetTempPath(), "gimbo-updater-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(d);
        return d;
    }

    [Fact]
    public void TakeRequestsReadsGoodFilesAndDeletesAll()
    {
        var root = TempDir();
        var dir = Path.Combine(root, "requests");
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "1.json"), """{ "Apps": ["Gimbo-Wall"], "Force": true, "German": false }""");
            File.WriteAllText(Path.Combine(dir, "2.json"), "{ kaputt");
            File.WriteAllText(Path.Combine(dir, "3.json"), """{ "Apps": [" """ + new string('x', 5000) + """ "] }""");
            File.WriteAllText(Path.Combine(dir, "4.txt"), "bleibt");

            var list = AdminBridge.TakeRequests(dir);

            var r = Assert.Single(list);
            Assert.Equal(["Gimbo-Wall"], r.Apps);
            Assert.False(r.German);
            Assert.Equal(["4.txt"], Directory.GetFiles(dir).Select(Path.GetFileName));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    /// <summary>An den Regeln selbst: der Test darunter läuft auf GitHub mit Adminrechten und könnte ohnehin alles anlegen.</summary>
    [Fact]
    public void UsersMayOnlyAddRequests()
    {
        var users = new System.Security.Principal.SecurityIdentifier(System.Security.Principal.WellKnownSidType.BuiltinUsersSid, null);
        System.Security.AccessControl.FileSystemRights Of(System.Security.AccessControl.DirectorySecurity acl) => acl
            .GetAccessRules(true, true, typeof(System.Security.Principal.SecurityIdentifier)).Cast<System.Security.AccessControl.FileSystemAccessRule>()
            .Where(r => r.IdentityReference == users).Aggregate(default(System.Security.AccessControl.FileSystemRights), (a, r) => a | r.FileSystemRights);
        const System.Security.AccessControl.FileSystemRights create = System.Security.AccessControl.FileSystemRights.CreateFiles;
        const System.Security.AccessControl.FileSystemRights never = System.Security.AccessControl.FileSystemRights.Delete
            | System.Security.AccessControl.FileSystemRights.DeleteSubdirectoriesAndFiles | System.Security.AccessControl.FileSystemRights.CreateDirectories
            | System.Security.AccessControl.FileSystemRights.ChangePermissions | System.Security.AccessControl.FileSystemRights.TakeOwnership;
        Assert.Equal(create, Of(AdminBridge.RequestAcl()) & (create | never));
        Assert.Equal(default, Of(AdminBridge.DataAcl()) & (create | never));
    }

    [Fact]
    public void UsersCanStillDropRequestsIntoTheSecuredFolder()
    {
        var root = TempDir();
        var dir = Path.Combine(root, "requests");
        Directory.CreateDirectory(dir);
        try
        {
            // ohne den Besitzer: den setzen darf nur ein Prozess mit Adminrechten
            var acl = AdminBridge.RequestAcl();
            acl.SetOwner(System.Security.Principal.WindowsIdentity.GetCurrent().User!);
            new DirectoryInfo(dir).SetAccessControl(acl);
            Assert.True(new DirectoryInfo(dir).GetAccessControl().AreAccessRulesProtected);

            // wie AdminBridge.Request: erst .tmp, dann umbenennen (als Benutzer ohne Adminrechte)
            var file = Path.Combine(dir, "x.json");
            File.WriteAllText(file + ".tmp", "{}");
            File.Move(file + ".tmp", file);
            Assert.True(File.Exists(file));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void TakeRequestsSkipsEmptyNamesAndTakesReadOnlyFilesOnce()
    {
        var root = TempDir();
        var dir = Path.Combine(root, "requests");
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "1.json"), """{ "Apps": null }""");
            File.WriteAllText(Path.Combine(dir, "2.json"), """{ "Apps": [null, " ", "Gimbo-Wall"] }""");
            File.WriteAllText(Path.Combine(dir, "3.json"), """{ "Apps": ["Gimbo-Backup"] }""");
            File.SetAttributes(Path.Combine(dir, "3.json"), FileAttributes.ReadOnly);

            var list = AdminBridge.TakeRequests(dir);

            Assert.Equal(["Gimbo-Wall", "Gimbo-Backup"], list.SelectMany(r => r.Apps));
            // die Aufgabe ändert keine Attribute fremder Dateien: die schreibgeschützte bleibt, zählt aber nur einmal
            Assert.Equal(["3.json"], Directory.GetFiles(dir).Select(Path.GetFileName));
            Assert.Empty(AdminBridge.TakeRequests(dir));
        }
        finally
        {
            foreach (var f in Directory.GetFiles(dir)) File.SetAttributes(f, FileAttributes.Normal);
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void TaskRunningSeesTheAdminMutex()
    {
        Assert.False(AdminBridge.TaskRunning());
        using (new Mutex(true, AdminBridge.MutexName))
            Assert.True(AdminBridge.TaskRunning());
        Assert.False(AdminBridge.TaskRunning());
    }

    [Fact]
    public void TakeRequestsIgnoresJunction()
    {
        var root = TempDir();
        var target = Path.Combine(root, "fremd");
        var link = Path.Combine(root, "requests");
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(target, "wichtig.json"), """{ "Apps": ["Gimbo-Wall"] }""");
        try
        {
            using (var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"")
                   { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true })!)
            {
                p.StandardOutput.ReadToEnd();
                p.WaitForExit();
            }
            Assert.True(new DirectoryInfo(link).Attributes.HasFlag(FileAttributes.ReparsePoint));

            Assert.Empty(AdminBridge.TakeRequests(link));
            Assert.True(File.Exists(Path.Combine(target, "wichtig.json")));
        }
        finally
        {
            if (Directory.Exists(link)) Directory.Delete(link);
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void StatusCanBeReplacedWhileTheUiReadsIt()
    {
        AdminBridge.WriteStatus("Test-Lesen", new AdminState { Phase = AdminPhase.Downloading });
        // die Oberfläche hält die Datei kurz offen: Schreiben wartet, statt mit einem Fehler die Aufgabe abzubrechen
        var reader = AdminBridge.OpenShared(AdminBridge.StatusFile);
        // eigener Thread: auf einem ausgelasteten Bau-Rechner käme ein Task aus dem Pool womöglich erst nach den Wiederholungen dran
        new Thread(() =>
        {
            Thread.Sleep(300);
            reader.Dispose();
        }) { IsBackground = true }.Start();
        AdminBridge.WriteStatus("Test-Lesen", new AdminState { Phase = AdminPhase.Done });
        Assert.Equal(AdminPhase.Done, AdminBridge.ReadStatus()["Test-Lesen"].Phase);
    }

    [Fact]
    public void StatusLivesInTheProgramFolder() =>
        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "status.json"), AdminBridge.StatusFile);

    [Fact]
    public void OnlyProgramFilesIsProtected()
    {
        Assert.True(AdminBridge.ExeIsProtected(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Gimbo Updater", "Gimbo Updater.exe")));
        Assert.False(AdminBridge.ExeIsProtected(Path.Combine(Path.GetTempPath(), "Gimbo Updater.exe")));
        Assert.False(AdminBridge.ExeIsProtected(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + "X\\a.exe"));
    }
}

/// <summary>Gegen GitHub (übersprungen ohne Netz): echte Releases müssen signiert erkannt werden.</summary>
public class InstallerTests
{
    private static System.Diagnostics.Process Hang() =>
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ping.exe", "-n 30 127.0.0.1")
            { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true })!;

    [Fact]
    public async Task HangingSetupIsAnErrorNotACancel()
    {
        using var p = Hang();
        try
        {
            await Assert.ThrowsAsync<TimeoutException>(() => Installer.WaitAsync(p, TimeSpan.FromMilliseconds(200), CancellationToken.None));
        }
        finally
        {
            p.Kill();
        }
    }

    private sealed class Serve(byte[] body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new ByteArrayContent(body) });
    }

    private static Release SignedFor(byte[] good) => new(new Version(3, 3, 0), "v3.3.0", "Gimbo-Wall-Setup-v3.3.0.exe",
        new Uri("https://github.com/Hiarni/Gimbo-Wall/releases/download/v3.3.0/Gimbo-Wall-Setup-v3.3.0.exe"), good.Length,
        Convert.ToHexString(SHA256.HashData(good)).ToLowerInvariant(), true, [], new Uri("https://github.com/Hiarni/Gimbo-Wall"), null);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DownloadKeepsOnlyMatchingSetup(bool intact)
    {
        var good = "richtiges Setup"u8.ToArray();
        var folder = Path.Combine(Path.GetTempPath(), "gimbo-updater-test-" + Guid.NewGuid().ToString("N"));
        using var http = new HttpClient(new Serve(intact ? good : "verändertes Setup"u8.ToArray()));
        try
        {
            var release = SignedFor(good);
            var load = Installer.DownloadAsync(http, Catalog.Find("Gimbo-Wall")!, release, folder);
            if (intact)
                Assert.Equal(good, File.ReadAllBytes(await load));
            else
            {
                await Assert.ThrowsAsync<InvalidOperationException>(() => load);
                Assert.Empty(Directory.GetFiles(folder)); // weder Setup noch .part bleibt liegen
            }
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    /// <summary>Liefert einige Bytes und dann nie wieder etwas (Gegenstelle nach dem Ruhezustand weg).</summary>
    private sealed class Stalled : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StreamContent(new Hanging()) });

        private sealed class Hanging : MemoryStream
        {
            private bool _sent;

            public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
            {
                if (_sent) await Task.Delay(Timeout.Infinite, ct);
                _sent = true;
                buffer.Span[..10].Clear();
                return 10;
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StalledDownloadIsAnErrorButCancelStaysACancel(bool cancel)
    {
        var file = Path.Combine(Path.GetTempPath(), "gimbo-updater-test-" + Guid.NewGuid().ToString("N"));
        using var http = new HttpClient(new Stalled());
        using var cts = new CancellationTokenSource();
        try
        {
            var load = FileSaver.FetchAsync(http, new Uri("https://github.com/x"), file, 100, null, cts.Token, TimeSpan.FromMilliseconds(cancel ? 20000 : 200));
            if (cancel)
            {
                cts.CancelAfter(100);
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => load);
            }
            else await Assert.ThrowsAsync<TimeoutException>(() => load);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public async Task SetupStartsFromItsRealFolderNotThroughAJunction()
    {
        var root = Path.Combine(Path.GetTempPath(), "gimbo-updater-test-" + Guid.NewGuid().ToString("N"));
        var real = Directory.CreateDirectory(Path.Combine(root, "echt")).FullName;
        var link = Path.Combine(root, "downloads");
        File.Copy(Path.Combine(Environment.SystemDirectory, "where.exe"), Path.Combine(real, "setup.exe"));
        using (var mk = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{real}\"") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true })!)
            await mk.WaitForExitAsync();
        try
        {
            var setup = Path.Combine(link, "setup.exe");
            var psi = new System.Diagnostics.ProcessStartInfo(setup, "/?") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
            using var p = await Installer.StartVerifiedAsync(SignedFor(File.ReadAllBytes(setup)), setup, psi);
            await p.StandardOutput.ReadToEndAsync();
            await p.WaitForExitAsync();
            Assert.EndsWith(@"\echt\setup.exe", psi.FileName);
            Assert.DoesNotContain(@"\\?\", psi.FileName);
        }
        finally
        {
            Directory.Delete(link, false);
            for (var i = 0; i < 20 && Directory.Exists(root); i++)
                try { Directory.Delete(root, true); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Thread.Sleep(100); }
        }
    }

    [Fact]
    public async Task SaveChecksHashAndKeepsOtherFiles()
    {
        var good = "portable"u8.ToArray();
        var sha = Convert.ToHexString(SHA256.HashData(good)).ToLowerInvariant();
        var asset = new ReleaseAsset("Gimbo-Wall-v3.3.0.zip", new Uri("https://github.com/Hiarni/Gimbo-Wall/releases/download/v3.3.0/Gimbo-Wall-v3.3.0.zip"), good.Length, sha, true);
        var folder = Path.Combine(Path.GetTempPath(), "gimbo-updater-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            using (var bad = new HttpClient(new Serve("anders"u8.ToArray())))
            {
                await Assert.ThrowsAsync<InvalidOperationException>(() => FileSaver.SaveAsync(bad, "Hiarni", "Gimbo-Wall", asset, folder));
                Assert.Empty(Directory.GetFiles(folder)); // kein Rest
            }
            using var http = new HttpClient(new Serve(good));
            var first = await FileSaver.SaveAsync(http, "Hiarni", "Gimbo-Wall", asset, folder);
            Assert.Equal(good, File.ReadAllBytes(first));
            Assert.Equal(first, await FileSaver.SaveAsync(http, "Hiarni", "Gimbo-Wall", asset, folder)); // gleiche Datei: nicht doppelt
            File.WriteAllText(first, "eigene Datei des Benutzers");
            var second = await FileSaver.SaveAsync(http, "Hiarni", "Gimbo-Wall", asset, folder);
            Assert.Equal(Path.Combine(folder, "Gimbo-Wall-v3.3.0 (2).zip"), second);
            Assert.Equal("eigene Datei des Benutzers", File.ReadAllText(first));
            Assert.Throws<InvalidOperationException>(() => FileSaver.CheckSource("Hiarni", "Gimbo-Air", asset.Url));
            // ohne Prüfsumme von GitHub wird nichts gespeichert
            var unknown = asset with { Name = "ohne.zip", Sha256 = null };
            await Assert.ThrowsAsync<InvalidOperationException>(() => FileSaver.SaveAsync(http, "Hiarni", "Gimbo-Wall", unknown, folder));
            Assert.False(File.Exists(Path.Combine(folder, "ohne.zip")));
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    [Fact]
    public async Task VerifiedSetupStaysLockedUntilItStarts()
    {
        // ein echtes Programm als „Setup“ im eigenen, beschreibbaren Ordner (wie der Download-Ordner des Benutzers)
        var folder = Path.Combine(Path.GetTempPath(), "gimbo-updater-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var setup = Path.Combine(folder, "setup.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "where.exe"), setup);
        var release = SignedFor(File.ReadAllBytes(setup));
        try
        {
            await using (await Installer.LockVerifiedAsync(release, setup))
            {
                // während der UAC-Abfrage: weder überschreiben noch tauschen
                Assert.ThrowsAny<IOException>(() => File.WriteAllText(setup, "fremd"));
                Assert.ThrowsAny<IOException>(() => File.Move(setup, setup + ".alt"));
                Assert.ThrowsAny<Exception>(() => Directory.Move(folder, folder + "-alt"));
            }
            // gesperrt startet es trotzdem: Windows öffnet ein Programm zum Starten nur lesend
            using (var p = await Installer.StartVerifiedAsync(release, setup,
                       new System.Diagnostics.ProcessStartInfo(setup, "/?") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }))
            {
                await p.StandardOutput.ReadToEndAsync();
                await p.WaitForExitAsync();
            }
            // verändert: Fehler, und die Datei ist danach nicht mehr gesperrt (eigene Kopie: das gestartete Programm hält
            // seine Datei nach dem Ende noch kurz)
            var changed = Path.Combine(folder, "changed.exe");
            File.WriteAllText(changed, "verändert");
            await Assert.ThrowsAsync<InvalidOperationException>(() => Installer.LockVerifiedAsync(release, changed));
            File.Delete(changed);
        }
        finally
        {
            for (var i = 0; i < 20 && Directory.Exists(folder); i++)
                try { Directory.Delete(folder, true); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Thread.Sleep(100); }
        }
    }

    [Fact]
    public async Task CancelStaysACancel()
    {
        using var p = Hang();
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
        try
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Installer.WaitAsync(p, TimeSpan.FromMinutes(5), cts.Token));
        }
        finally
        {
            p.Kill();
        }
    }
}

public class ProxyTests
{
    [Theory]
    [InlineData("proxy.firma.at:3128", "http://proxy.firma.at:3128/")]
    [InlineData("http=a.local:80;https=b.local:8443", "http://b.local:8443/")]
    [InlineData("http=a.local:80", "http://a.local/")]
    public void PicksTheProxyForHttps(string setting, string expected) =>
        Assert.Equal(expected, MachineProxy.Create(setting, null)!.Address!.ToString());

    [Fact]
    public void BypassListAndLocal()
    {
        var p = MachineProxy.Create("p:8080", "<local>;*.intern.at;github.com;10.*")!;
        Assert.True(p.BypassProxyOnLocal);
        Assert.True(p.IsBypassed(new Uri("https://server.intern.at/")));
        Assert.True(p.IsBypassed(new Uri("https://github.com/")));
        Assert.True(p.IsBypassed(new Uri("http://10.0.0.5:8080/")));
        Assert.False(p.IsBypassed(new Uri("https://api.github.com/")));
        Assert.False(p.IsBypassed(new Uri("https://github.com.evil.example/")));
    }

    [Fact]
    public void NoProxyIsNull() => Assert.Null(MachineProxy.Create("", null));
}

public class RunningTests
{
    [Fact]
    public void EndStopsOnlyTheSameExe()
    {
        var root = Path.Combine(Path.GetTempPath(), "gimbo-updater-test-" + Guid.NewGuid().ToString("N"));
        System.Diagnostics.Process Start(string dir)
        {
            var exe = Path.Combine(Directory.CreateDirectory(Path.Combine(root, dir)).FullName, "gimboendtest.exe");
            File.Copy(Path.Combine(Environment.SystemDirectory, "ping.exe"), exe);
            return System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, "-n 30 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false })!;
        }
        using var mine = Start("a");
        using var other = Start("b");
        try
        {
            Running.End(Path.Combine(root, "a", "gimboendtest.exe"));
            Assert.True(mine.WaitForExit(2000));
            Assert.False(other.HasExited);
        }
        finally
        {
            if (!mine.HasExited) mine.Kill();
            if (!other.HasExited) other.Kill();
            other.WaitForExit(5000);
            for (var i = 0; i < 20 && Directory.Exists(root); i++)
                try { Directory.Delete(root, true); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Thread.Sleep(100); }
        }
    }

    [Fact]
    public void CloseAsksAWindowAppToQuit()
    {
        // eine kleine Windows-App als Kopie in einem eigenen Ordner, damit nur diese Instanz gemeint ist
        var dir = Path.Combine(Path.GetTempPath(), "gimbo-updater-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var exe = Path.Combine(dir, "gimbotestapp.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"), exe);
        var app = Catalog.Find("Gimbo-Wall")! with { ExeNames = ["gimbotestapp.exe"] };
        var inst = new Installed(new Version(1, 0, 0), dir, exe, false);
        using var p = System.Diagnostics.Process.Start(exe, "-NoProfile -Command \"Add-Type -AssemblyName System.Windows.Forms; [System.Windows.Forms.Application]::Run((New-Object System.Windows.Forms.Form))\"")!;
        try
        {
            var start = DateTime.UtcNow;
            while (p.MainWindowHandle == IntPtr.Zero && DateTime.UtcNow - start < TimeSpan.FromSeconds(20))
            {
                Thread.Sleep(200);
                p.Refresh();
            }
            Assert.True(Running.Is(app, inst));
            Assert.True(Running.Close(app, inst, TimeSpan.FromSeconds(10)));
            Assert.True(p.WaitForExit(5000));
        }
        finally
        {
            if (!p.HasExited) p.Kill();
            p.WaitForExit(5000);
            Directory.Delete(dir, true);
        }
    }
}

public class LiveTests
{
    [SkippableTheory]
    [InlineData("Gimbo-Covery")]
    [InlineData("Gimbo-Stats")]
    [InlineData("Materialmanager")]
    [InlineData("Gimbo-Shot")]
    [InlineData("Gimbo-Start")]
    [InlineData("Steam-Art-Manager")]
    public async Task RealReleaseIsSigned(string repo)
    {
        using var http = ReleaseClient.CreateHttp("test");
        Release? r;
        try
        {
            r = await new ReleaseClient(http).LatestAsync(Catalog.Find(repo)!);
        }
        catch (ReleaseException ex)
        {
            Skip.If(true, "GitHub nicht erreichbar: " + ex.Kind + " " + ex.Message + " " + ex.InnerException?.Message);
            return;
        }
        Assert.NotNull(r);
        Assert.True(r!.Signed, $"{repo} {r.VersionText}: {r.AssetName} nicht signiert erkannt");
        if (Catalog.Find(repo)!.PortablePattern.Length > 0) Assert.NotNull(r.Portable);
    }

    /// <summary>Zählt die Abfragen an api.github.com und reicht alles ans echte Netz weiter.</summary>
    private sealed class CountApi() : DelegatingHandler(new HttpClientHandler())
    {
        public int Api;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.RequestUri!.Host == "api.github.com") Api++;
            return base.SendAsync(request, ct);
        }
    }

    [SkippableFact]
    public async Task UnchangedReleaseCostsNoApiRequest()
    {
        var count = new CountApi();
        using var http = new HttpClient(count);
        http.DefaultRequestHeaders.UserAgent.ParseAdd("GimboUpdater/test");
        http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        var client = new ReleaseClient(http);
        try
        {
            await client.LatestAsync(Catalog.Find("Gimbo-Covery")!);
            Assert.Equal(1, count.Api);
            Assert.NotNull(await client.LatestAsync(Catalog.Find("Gimbo-Covery")!));
        }
        catch (ReleaseException ex)
        {
            Skip.If(true, "GitHub nicht erreichbar: " + ex.Kind);
        }
        Assert.Equal(1, count.Api); // die Atom-Liste war unverändert
    }

    [SkippableTheory]
    [InlineData("Gimbo-Home")]
    [InlineData("Gimbo-Weather")]
    [InlineData("FluentBird")]
    [InlineData("FACommands")]
    public async Task RealExtraIsFound(string repo)
    {
        using var http = ReleaseClient.CreateHttp("test");
        ExtraRelease? r;
        try
        {
            r = await new ReleaseClient(http).LatestAsync(Extras.All.Single(e => e.Repo == repo));
        }
        catch (ReleaseException ex)
        {
            Skip.If(true, "GitHub nicht erreichbar: " + ex.Kind);
            return;
        }
        Assert.NotNull(r);
        Assert.NotNull(r!.Asset.Sha256);
        if (r.Asset.Size > 2_000_000) return; // nur die kleine Datei wirklich laden
        var folder = Path.Combine(Path.GetTempPath(), "gimbo-updater-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var file = await FileSaver.SaveAsync(http, "Hiarni", repo, r.Asset, folder); // prüft die Prüfsumme von GitHub
            Assert.Equal(r.Asset.Size, new FileInfo(file).Length);
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }
}
