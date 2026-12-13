using System.Net;
using System.Net.Sockets;
using DmOM.Core.Abstractions;
using DmOM.Core.Models;

namespace DmOM.Infrastructure.Net;

/// <summary>Loopback port availability probe used before any process is started.</summary>
public sealed class TcpPortChecker : IPortChecker
{
    public PortCheckResult Check(int port)
    {
        if (port is < 1 or > 65535)
        {
            return new PortCheckResult { Port = port, Available = false, Detail = string.Format(DmOM.Core.Localization.L.T("端口超出范围: {0}"), port) };
        }

        try
        {
            var listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();
            listener.Stop();
            return new PortCheckResult { Port = port, Available = true };
        }
        catch (SocketException ex)
        {
            return new PortCheckResult
            {
                Port = port,
                Available = false,
                Detail = string.Format(DmOM.Core.Localization.L.T("端口 {0} 已被占用。"), port)
            };
        }
    }
}
