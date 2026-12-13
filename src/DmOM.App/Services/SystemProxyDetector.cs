using Microsoft.Win32;
using System.Net.Sockets;

namespace DmOM.App.Services;

/// <summary>Reads the Windows system proxy and probes whether it speaks SOCKS5 or HTTP CONNECT.</summary>
public static class SystemProxyDetector
{
    public sealed record Result(string Kind, string Endpoint)
    {
        public static Result None { get; } = new("none", string.Empty);
        public bool HasProxy => Kind != "none" && !string.IsNullOrWhiteSpace(Endpoint);
    }

    public static Result Resolve()
    {
        string? server = ReadSystemProxyServer();
        if (string.IsNullOrWhiteSpace(server)) return Result.None;

        string endpoint = Normalize(server);
        if (endpoint.Length == 0) return Result.None;

        string kind = Probe(endpoint);
        return kind == "none" ? Result.None : new Result(kind, endpoint);
    }

    private static string? ReadSystemProxyServer()
    {
        try
        {
            using RegistryKey key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Internet Settings");
            if (key is null) return null;
            object? enabled = key.GetValue("ProxyEnable");
            if (enabled is not int flag || flag == 0) return null;
            return key.GetValue("ProxyServer") as string;
        }
        catch
        {
            return null;
        }
    }

    private static string Normalize(string raw)
    {
        // Formats: "host:port" or "http=host:port;https=host:port;socks=host:port".
        string value = raw.Trim();
        if (value.Contains('='))
        {
            string[] parts = value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            string? socks = null, http = null;
            foreach (string part in parts)
            {
                int eq = part.IndexOf('=');
                if (eq <= 0) continue;
                string scheme = part[..eq].Trim().ToLowerInvariant();
                string hostPort = part[(eq + 1)..].Trim();
                if (scheme.StartsWith("socks")) socks = hostPort;
                else if ((scheme == "http" || scheme == "https") && http is null) http = hostPort;
            }
            value = socks ?? http ?? string.Empty;
        }
        value = value.Trim().Trim('/');
        if (value.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) value = value[7..];
        if (value.StartsWith("socks5://", StringComparison.OrdinalIgnoreCase)) value = value[9..];
        return value;
    }

    private static string Probe(string endpoint)
    {
        int colon = endpoint.LastIndexOf(':');
        if (colon <= 0) return "none";
        if (!int.TryParse(endpoint[(colon + 1)..], out int port) || port is < 1 or > 65535) return "none";
        string host = endpoint[..colon];

        try
        {
            using var client = new TcpClient();
            if (!client.ConnectAsync(host, port).Wait(TimeSpan.FromMilliseconds(800))) return "none";
            using NetworkStream stream = client.GetStream();
            stream.ReadTimeout = 800;

            // SOCKS5 greeting: version 5, one method, no auth.
            stream.Write(new byte[] { 0x05, 0x01, 0x00 });
            var reply = new byte[2];
            int read = stream.Read(reply, 0, 2);
            if (read == 2 && reply[0] == 0x05) return "socks";

            // Reachable but not SOCKS5: treat as an HTTP CONNECT proxy.
            return "http";
        }
        catch
        {
            return "none";
        }
    }
}
