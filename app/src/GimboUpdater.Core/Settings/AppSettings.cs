using System.Text.Json;
using System.Text.Json.Serialization;
using GimboUpdater.Core.Util;

namespace GimboUpdater.Core.Settings;

public enum UpdateMode
{
    /// <summary>Lädt signierte Updates und installiert sie, sobald die App nicht läuft.</summary>
    Auto,

    /// <summary>Nur zeigen und melden.</summary>
    Notify,

    /// <summary>Nicht suchen.</summary>
    Off,
}

public enum AppPolicy
{
    Default,
    Auto,
    Notify,
    Ignore,
}

public enum ThemeChoice
{
    /// <summary>Hell oder dunkel wie Windows.</summary>
    System,
    Light,
    Dark,

    /// <summary>Heller Grund in Leinen und Braun.</summary>
    Warm,
}

public sealed class AppOverride
{
    public AppPolicy Policy { get; set; }

    /// <summary>Diese Version nicht melden und nicht automatisch installieren.</summary>
    public string? SkipVersion { get; set; }
}

public sealed class HistoryEntry
{
    public string Repo { get; set; } = "";
    public string Version { get; set; } = "";
    public DateTime At { get; set; }
    public bool Ok { get; set; } = true;
}

public sealed class WindowPlace
{
    public double Left { get; set; }
    public double Top { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public bool Maximized { get; set; }

    /// <summary>Lage in Bildschirmpunkten; ältere Fassungen speicherten sie geteilt durch die Skalierung.</summary>
    public bool Pixels { get; set; }
}

public sealed class AppSettings
{
    public UpdateMode Mode { get; set; } = UpdateMode.Notify;
    public int CheckHours { get; set; } = 6;
    public bool Notify { get; set; } = true;
    public bool ShowAvailable { get; set; } = true;
    public ThemeChoice Theme { get; set; } = ThemeChoice.System;

    /// <summary>Seitenleiste mit Beschriftung (breit) oder nur Symbole (schmal).</summary>
    public bool NavLabels { get; set; } = true;

    public UiLanguage Language { get; set; } = UiLanguage.Auto;
    public Dictionary<string, AppOverride> Apps { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public DateTime? LastCheck { get; set; }

    /// <summary>Schon gemeldete Versionen („Repo@1.2.3“), damit jede nur einmal eine Meldung bekommt.</summary>
    public HashSet<string> Notified { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public List<HistoryEntry> History { get; set; } = [];
    public WindowPlace? Window { get; set; }

    public static readonly int[] HourChoices = [1, 3, 6, 12, 24];

    public AppOverride For(string repo)
    {
        if (!Apps.TryGetValue(repo, out var o)) Apps[repo] = o = new AppOverride();
        return o;
    }

    /// <summary>Wie für diese App gilt: eigene Wahl oder die allgemeine.</summary>
    public UpdateMode Effective(string repo)
    {
        var p = Apps.TryGetValue(repo, out var o) ? o.Policy : AppPolicy.Default;
        return p switch
        {
            AppPolicy.Auto => Mode == UpdateMode.Off ? UpdateMode.Off : UpdateMode.Auto,
            AppPolicy.Notify => Mode == UpdateMode.Off ? UpdateMode.Off : UpdateMode.Notify,
            AppPolicy.Ignore => UpdateMode.Off,
            _ => Mode,
        };
    }

    public void AddHistory(string repo, string version, bool ok)
    {
        History.Insert(0, new HistoryEntry { Repo = repo, Version = version, At = DateTime.Now, Ok = ok });
        if (History.Count > 30) History.RemoveRange(30, History.Count - 30);
    }
}

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    public SettingsStore(string? folder = null)
    {
        Folder = folder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Gimbo Updater");
    }

    public string Folder { get; }
    public string File => Path.Combine(Folder, "settings.json");
    public string CacheFile => Path.Combine(Folder, "github-cache.json");

    /// <summary>settings.json ließ sich nicht lesen (dauerhaft gesperrt): dann in dieser Sitzung auch nicht mit Standardwerten überschreiben.</summary>
    private bool _unreadable;

    public AppSettings Load()
    {
        try
        {
            if (System.IO.File.Exists(File) && JsonSerializer.Deserialize<AppSettings>(Retry(() => System.IO.File.ReadAllText(File)), Json) is { } s)
            {
                s.Apps = new Dictionary<string, AppOverride>(s.Apps, StringComparer.OrdinalIgnoreCase);
                s.Notified = new HashSet<string>(s.Notified, StringComparer.OrdinalIgnoreCase);
                if (!AppSettings.HourChoices.Contains(s.CheckHours)) s.CheckHours = 6;
                return s;
            }
        }
        catch (JsonException)
        {
            // kaputte Datei: aufheben und mit Standard weiter
            try { System.IO.File.Copy(File, File + ".kaputt", true); } catch { }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _unreadable = true;
        }
        return new AppSettings();
    }

    /// <summary>Virenscanner und Sicherungen halten die Datei oft nur einen Augenblick offen.</summary>
    private static T Retry<T>(Func<T> action)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return action();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && attempt < 10)
            {
                Thread.Sleep(100);
            }
        }
    }

    public void Save(AppSettings s)
    {
        if (_unreadable) return;
        Directory.CreateDirectory(Folder);
        var tmp = File + ".tmp";
        System.IO.File.WriteAllText(tmp, JsonSerializer.Serialize(s, Json));
        Retry(() =>
        {
            System.IO.File.Move(tmp, File, true);
            return true;
        });
    }

    public Dictionary<string, (string ETag, string Json, string Feed)> LoadCache()
    {
        var d = new Dictionary<string, (string, string, string)>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (System.IO.File.Exists(CacheFile) && JsonSerializer.Deserialize<Dictionary<string, string[]>>(System.IO.File.ReadAllText(CacheFile)) is { } raw)
                foreach (var (k, v) in raw)
                    if (v.Length is 2 or 3) d[k] = (v[0], v[1], v.Length == 3 ? v[2] : ""); // ältere Fassungen ohne Atom-ETag
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
        }
        return d;
    }

    public void SaveCache(Dictionary<string, (string ETag, string Json, string Feed)> cache)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            Dictionary<string, string[]> raw;
            lock (cache) raw = cache.ToDictionary(kv => kv.Key, kv => new[] { kv.Value.ETag, kv.Value.Json, kv.Value.Feed });
            System.IO.File.WriteAllText(CacheFile, JsonSerializer.Serialize(raw));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
