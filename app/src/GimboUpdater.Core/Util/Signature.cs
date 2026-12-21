using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace GimboUpdater.Core.Util;

/// <summary>Gimbo-Release-Signatur: ein Schlüssel (ECDSA P-256) für alle Gimbo-Apps, signiert wird „&lt;Paketname&gt;\n&lt;sha256 klein&gt;“.</summary>
public static partial class Signature
{
    /// <summary>Öffentlicher Schlüssel, derselbe wie in Gimbo Wall, Covery, Launcher und Viewer.</summary>
    public const string ReleasePublicKey =
        "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEY17IkfehibhVpfmGC4h0kt1b6QXaCzVynZzdr0Ibz7iSvvnkT+8VSGMuR5zUBccxXTsyIMCxtP+lw90BXVDVWg==";

    /// <summary>Steht die Zeile „&lt;Paketname&gt; &lt;Signatur&gt;“ im unsichtbaren Block der Release-Notizen und passt sie zur Prüfsumme?</summary>
    public static bool IsSigned(string? notes, string assetName, string? sha256, string publicKey = ReleasePublicKey)
    {
        if (string.IsNullOrEmpty(notes) || sha256 is not { Length: 64 }) return false;
        var m = Regex.Match(notes, $@"^{Regex.Escape(assetName)} ([A-Za-z0-9+/]+={{0,2}})\s*$", RegexOptions.Multiline);
        if (!m.Success) return false;
        try
        {
            using var key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKey), out _);
            return key.VerifyData(System.Text.Encoding.UTF8.GetBytes($"{assetName}\n{sha256.ToLowerInvariant()}"),
                Convert.FromBase64String(m.Groups[1].Value), HashAlgorithmName.SHA256);
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException)
        {
            return false;
        }
    }

    /// <summary>Notizen ohne den unsichtbaren Signatur-Block (für die Anzeige).</summary>
    public static string StripBlock(string? notes) => notes is null ? "" : Block().Replace(notes, "").Trim();

    [GeneratedRegex(@"<!--\s*gimbo-signature.*?-->", RegexOptions.Singleline)]
    private static partial Regex Block();
}
