using System.Text.RegularExpressions;

namespace DmOM.Core.Security;

/// <summary>Masks anything resembling key material before it can reach a log file or the UI.</summary>
public static partial class SecretRedactor
{
    [GeneratedRegex(@"[0-9a-fA-F]{64,}", RegexOptions.CultureInvariant)]
    private static partial Regex LongHex();

    [GeneratedRegex(@"[A-Za-z0-9+/]{43,}={0,2}", RegexOptions.CultureInvariant)]
    private static partial Regex LongBase64();

    [GeneratedRegex(@"(?i)(private|secret|key|password|token|cookie)\s*[:=]\s*\S+", RegexOptions.CultureInvariant)]
    private static partial Regex KeyValue();

    // Onion addresses are public identifiers, not secrets: keep them readable in logs.
    [GeneratedRegex(@"[a-z2-7]{56}\.onion", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex OnionAddress();

    public static string Redact(string? text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;

        // Protect public onion addresses from the generic base64 rule below.
        var preserved = new List<string>();
        string value = OnionAddress().Replace(text, match =>
        {
            preserved.Add(match.Value);
            return $"\u0001onion{preserved.Count - 1}\u0001";
        });

        value = LongHex().Replace(value, "[redacted-hex]");
        value = LongBase64().Replace(value, "[redacted-b64]");
        value = KeyValue().Replace(value, m => m.Groups[1].Value + "=[redacted]");

        for (int i = 0; i < preserved.Count; i++)
        {
            value = value.Replace($"\u0001onion{i}\u0001", preserved[i], StringComparison.Ordinal);
        }
        return value;
    }
}
