using System.Text.RegularExpressions;

namespace GimboUpdater.Core.Util;

public static partial class Versions
{
    [GeneratedRegex(@"v?(?<v>\d+\.\d+(?:\.\d+)?)", RegexOptions.IgnoreCase)]
    private static partial Regex VersionRx();

    /// <summary>„v1.2.3“, „1.2“, „Gimbo Wall 3.2.1“ → 1.2.3 (immer drei Stellen).</summary>
    public static Version? Parse(string? text)
    {
        var m = VersionRx().Match(text ?? "");
        return m.Success && Version.TryParse(m.Groups["v"].Value, out var v) ? Norm(v) : null;
    }

    public static Version Norm(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));

    public static string Text(Version v) => Norm(v).ToString(3);

    /// <summary>Trägt der Paketname genau diese Version (mit oder ohne „v“), nicht nur eine, die so beginnt?</summary>
    public static bool NameHasVersion(string name, Version version)
    {
        var t = Regex.Escape(Text(version));
        return Regex.IsMatch(name, $@"(?<![\d.]){t}(?![\d])", RegexOptions.IgnoreCase)
               || Regex.IsMatch(name, $@"(?<![\d.])v{t}(?![\d])", RegexOptions.IgnoreCase);
    }
}
