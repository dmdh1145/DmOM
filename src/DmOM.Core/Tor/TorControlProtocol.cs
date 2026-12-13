using System.Text.RegularExpressions;

namespace DmOM.Core.Tor;

/// <summary>Pure helpers for the Tor control protocol (line-oriented, CRLF terminated).</summary>
public static partial class TorControlProtocol
{
    [GeneratedRegex(@"PROGRESS=(\d+)", RegexOptions.CultureInvariant)]
    private static partial Regex ProgressRegex();

    [GeneratedRegex("SUMMARY=\"([^\"]*)\"", RegexOptions.CultureInvariant)]
    private static partial Regex SummaryRegex();

    [GeneratedRegex("COOKIEFILE=\"([^\"]*)\"", RegexOptions.CultureInvariant)]
    private static partial Regex CookieFileRegex();

    [GeneratedRegex(@"METHODS=([A-Z0-9,]+)", RegexOptions.CultureInvariant)]
    private static partial Regex MethodsRegex();

    /// <summary>PROTOCOLINFO 1 request.</summary>
    public const string ProtocolInfo = "PROTOCOLINFO 1\r\n";

    public const string BootstrapPhase = "GETINFO status/bootstrap-phase\r\n";
    public const string CircuitEstablished = "GETINFO status/circuit-established\r\n";
    public const string Shutdown = "SIGNAL SHUTDOWN\r\n";
    public const string Quit = "QUIT\r\n";

    /// <summary>AUTHENTICATE with the raw cookie encoded as hex (Tor accepts hex for COOKIE auth).</summary>
    public static string BuildAuthenticate(ReadOnlySpan<byte> cookie)
    {
        if (cookie.Length != 32)
        {
            throw new ArgumentException(DmOM.Core.Localization.L.T("控制端口 Cookie 必须为 32 字节"), nameof(cookie));
        }
        return "AUTHENTICATE " + Convert.ToHexString(cookie).ToLowerInvariant() + "\r\n";
    }

    public static bool IsSuccess(string response)
    {
        foreach (string line in Split(response))
        {
            if (line.Length >= 4 && line[..3] == "250" && (line.Length == 3 || line[3] is ' ' or '-'))
            {
                return true;
            }
        }
        return false;
    }

    public static string? GetErrorLine(string response)
    {
        foreach (string line in Split(response))
        {
            if (line.Length >= 4 && (line.StartsWith("5", StringComparison.Ordinal) || line.StartsWith("4", StringComparison.Ordinal)))
            {
                return line;
            }
        }
        return null;
    }

    /// <summary>Extracts BOOTSTRAP PROGRESS=NN and SUMMARY="..." from a GETINFO response.</summary>
    public static (int Percent, string Summary) ParseBootstrapPhase(string response)
    {
        int percent = 0;
        Match progress = ProgressRegex().Match(response);
        if (progress.Success && int.TryParse(progress.Groups[1].Value, out int parsed))
        {
            percent = Math.Clamp(parsed, 0, 100);
        }

        string summary = string.Empty;
        Match match = SummaryRegex().Match(response);
        if (match.Success)
        {
            summary = match.Groups[1].Value;
        }
        return (percent, summary);
    }

    public static string? ParseCookieFile(string protocolInfoResponse)
    {
        Match match = CookieFileRegex().Match(protocolInfoResponse);
        return match.Success ? match.Groups[1].Value : null;
    }

    public static string? ParseAuthMethods(string protocolInfoResponse)
    {
        Match match = MethodsRegex().Match(protocolInfoResponse);
        return match.Success ? match.Groups[1].Value : null;
    }

    public static bool ParseBoolean(string response)
    {
        return response.Contains("=1", StringComparison.Ordinal);
    }

    private static IEnumerable<string> Split(string response) =>
        response.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
}
