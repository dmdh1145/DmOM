using System.Diagnostics;
using DmOM.Core.Abstractions;
using DmOM.Core.Models;
using DmOM.Infrastructure.Net;
using DmOM.Infrastructure.Processes;
using Xunit;

namespace DmOM.Tests;

public sealed class PortAndProcessTests
{
    [Fact]
    public void PortChecker_DetectsOccupiedPort()
    {
        var checker = new TcpPortChecker();
        using var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        int port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;

        PortCheckResult busy = checker.Check(port);
        Assert.False(busy.Available);
        Assert.Contains(port.ToString(), busy.Detail);

        listener.Stop();
        PortCheckResult free = checker.Check(port);
        Assert.True(free.Available, free.Detail);
    }

    [Fact]
    public void PortChecker_RejectsOutOfRange()
    {
        var checker = new TcpPortChecker();
        Assert.False(checker.Check(0).Available);
        Assert.False(checker.Check(70000).Available);
    }

    [Fact]
    public void ProcessLauncher_ThrowsForMissingExecutable()
    {
        var launcher = new WindowsProcessLauncher();
        Assert.Throws<ProcessStartException>(() => launcher.Start(new ProcessSpec(
            @"C:\definitely\missing\tor.exe",
            Array.Empty<string>(),
            Path.GetTempPath())));
    }

    [Fact]
    public async Task ProcessLauncher_StartsAndTerminatesOwnProcessOnly()
    {
        var launcher = new WindowsProcessLauncher();
        string cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");

        IProcessHandle handle = launcher.Start(new ProcessSpec(cmd, new[] { "/c", "ping -n 30 127.0.0.1 > nul" }, Path.GetTempPath()));

        Assert.True(handle.Id > 0);
        Assert.Contains(handle, launcher.Owned);
        Assert.True(launcher.TryGetOwned(handle.Id, out var found));
        Assert.NotNull(found);
        Assert.False(handle.HasExited);

        await handle.TerminateAsync(CancellationToken.None);
        Assert.True(handle.HasExited);
        await handle.DisposeAsync();
    }
}
