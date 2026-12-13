using System.Text;

namespace DmOM.Infrastructure.Tor;

/// <summary>Minimal synchronous-friendly Tor control client over loopback TCP.</summary>
public sealed class TorControlClient : IAsyncDisposable
{
    private readonly TcpClientConnection _connection;

    private TorControlClient(TcpClientConnection connection)
    {
        _connection = connection;
    }

    public static async Task<TorControlClient> ConnectAsync(string host, int port, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var connection = await TcpClientConnection.ConnectAsync(host, port, timeout, cancellationToken).ConfigureAwait(false);
        return new TorControlClient(connection);
    }

    public async Task<string> ProtocolInfoAsync(CancellationToken cancellationToken) =>
        await CommandAsync("PROTOCOLINFO 1", cancellationToken).ConfigureAwait(false);

    public async Task<string> AuthenticateWithCookieAsync(string cookieFilePath, CancellationToken cancellationToken)
    {
        byte[] cookie = await File.ReadAllBytesAsync(cookieFilePath, cancellationToken).ConfigureAwait(false);
        string command = "AUTHENTICATE " + Convert.ToHexString(cookie).ToLowerInvariant();
        Array.Clear(cookie);
        return await CommandAsync(command, cancellationToken).ConfigureAwait(false);
    }

    public async Task<(int Percent, string Summary)> BootstrapPhaseAsync(CancellationToken cancellationToken)
    {
        string response = await CommandAsync("GETINFO status/bootstrap-phase", cancellationToken).ConfigureAwait(false);
        return Core.Tor.TorControlProtocol.ParseBootstrapPhase(response);
    }

    public async Task<long> GetUptimeSecondsAsync(CancellationToken cancellationToken)
    {
        string response = await CommandAsync("GETINFO uptime", cancellationToken).ConfigureAwait(false);
        foreach (string line in response.Split("\r\n"))
        {
            int index = line.IndexOf("uptime=", StringComparison.Ordinal);
            if (index >= 0 && long.TryParse(line[(index + 7)..], out long seconds))
            {
                return seconds;
            }
        }
        return 0;
    }

    public async Task<string> SignalShutdownAsync(CancellationToken cancellationToken) =>
        await CommandAsync("SIGNAL SHUTDOWN", cancellationToken).ConfigureAwait(false);

    public async Task<string> CommandAsync(string command, CancellationToken cancellationToken)
    {
        await _connection.WriteAsync(command + "\r\n", cancellationToken).ConfigureAwait(false);
        return await _connection.ReadResponseAsync(cancellationToken).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync() => _connection.DisposeAsync();
}

/// <summary>CRLF-framed TCP connection with control-protocol aware response reading.</summary>
internal sealed class TcpClientConnection : IAsyncDisposable
{
    private readonly System.Net.Sockets.TcpClient _client;
    private readonly StreamReader _reader;
    private readonly StreamWriter _writer;

    private TcpClientConnection(System.Net.Sockets.TcpClient client)
    {
        _client = client;
        var stream = client.GetStream();
        _reader = new StreamReader(stream, Encoding.ASCII, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
        _writer = new StreamWriter(stream, Encoding.ASCII, leaveOpen: true) { NewLine = "\r\n", AutoFlush = true };
    }

    public static async Task<TcpClientConnection> ConnectAsync(string host, int port, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var client = new System.Net.Sockets.TcpClient();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(timeout);
        try
        {
            await client.ConnectAsync(host, port, cts.Token).ConfigureAwait(false);
        }
        catch
        {
            client.Dispose();
            throw;
        }
        return new TcpClientConnection(client);
    }

    public async Task WriteAsync(string text, CancellationToken cancellationToken)
    {
        await _writer.WriteAsync(text.AsMemory(), cancellationToken).ConfigureAwait(false);
        await _writer.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Reads a full control response: all lines until a final "xyz " line.</summary>
    public async Task<string> ReadResponseAsync(CancellationToken cancellationToken)
    {
        var sb = new StringBuilder();
        while (true)
        {
            string? line = await _reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (line is null)
            {
                break;
            }
            sb.Append(line).Append("\r\n");
            if (line.Length >= 4 && line[3] == ' ')
            {
                break;
            }
            if (line.Length == 3 && char.IsDigit(line[0]))
            {
                break;
            }
        }
        return sb.ToString();
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            _writer.Dispose();
            _reader.Dispose();
            _client.Dispose();
        }
        catch (Exception)
        {
            // ignore
        }
        await Task.Yield();
    }
}
