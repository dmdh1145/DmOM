using DmOM.Core.Abstractions;
using DmOM.Core.Identity;
using DmOM.Core.Models;
using DmOM.Core.Orchestration;
using DmOM.Core.Tor;
using DmOM.Infrastructure.Identity;
using DmOM.Tests.Helpers;
using Xunit;

namespace DmOM.Tests;

public sealed class OrchestratorTests
{
    private sealed class FakePorts : IPortChecker
    {
        public bool Busy { get; set; }
        public PortCheckResult Check(int port) => new()
        {
            Port = port,
            Available = !Busy,
            Detail = Busy ? $"端口 {port} 已被占用" : null
        };
    }

    private sealed class FakeLauncher : IProcessLauncher
    {
        public IReadOnlyList<IProcessHandle> Owned => Array.Empty<IProcessHandle>();
        public IProcessHandle Start(ProcessSpec spec, Action<string>? onStdout = null, Action<string>? onStderr = null)
            => throw new ProcessStartException("fake launcher");
        public bool TryGetOwned(int processId, out IProcessHandle? handle)
        {
            handle = null;
            return false;
        }
    }

    private sealed class FakeWeb : IWebServerManager
    {
        public WebServerStatus Status { get; private set; } = new();
        public event EventHandler<WebServerStatus>? StatusChanged;
        public bool FailStart { get; set; }
        public bool StopCalled { get; private set; }
        public int StartCount { get; private set; }

        public Task StartAsync(string caddyExecutablePath, string caddyfilePath, string workingDirectory, Uri healthUri,
            TimeSpan healthTimeout, CancellationToken cancellationToken)
        {
            StartCount++;
            if (FailStart) throw new ProcessStartException("caddy failed to start");
            Status = new WebServerStatus { State = ServiceState.Running, Healthy = true, Port = healthUri.Port };
            StatusChanged?.Invoke(this, Status);
            return Task.CompletedTask;
        }

        public Task<bool> ProbeHealthAsync(Uri healthUri, TimeSpan timeout, CancellationToken cancellationToken) => Task.FromResult(true);

        public Task StopAsync(CancellationToken cancellationToken)
        {
            StopCalled = true;
            Status = new WebServerStatus { State = ServiceState.Stopped };
            StatusChanged?.Invoke(this, Status);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeTor : ITorManager
    {
        public TorStatus Status { get; private set; } = new();
        public event EventHandler<TorStatus>? StatusChanged;
        public bool FailStart { get; set; }
        public bool StopCalled { get; private set; }
        public string Hostname { get; set; } = string.Empty;

        public Task StartAsync(string torExecutablePath, string torrcPath, string workingDirectory, int controlPort,
            TimeSpan bootstrapTimeout, IProgress<(int Percent, string Summary)>? progress, CancellationToken cancellationToken)
        {
            if (FailStart) throw new TorControlException("bootstrap failed");
            progress?.Report((100, "Done"));
            Status = new TorStatus { State = ServiceState.Running, BootstrapPercent = 100, BootstrapSummary = "Done", StartedAt = DateTimeOffset.Now };
            StatusChanged?.Invoke(this, Status);
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            StopCalled = true;
            Status = new TorStatus { State = ServiceState.Stopped };
            StatusChanged?.Invoke(this, Status);
            return Task.CompletedTask;
        }

        public string? ReadHostname(string identityDirectory)
        {
            if (!string.IsNullOrEmpty(Hostname)) return Hostname;
            string path = Path.Combine(identityDirectory, "hostname");
            return File.Exists(path) ? File.ReadAllText(path).Trim() : null;
        }
    }

    private sealed class CollectingLog : ILogSink
    {
        public IReadOnlyList<LogEntry> Recent { get; } = new List<LogEntry>();
        public List<string> Lines { get; } = new();
        public event EventHandler<LogEntry>? EntryWritten;
        public void Write(string level, string category, string message, Exception? exception = null)
        {
            Lines.Add($"{level}/{category}: {message}");
            EntryWritten?.Invoke(this, new LogEntry(DateTimeOffset.Now, level, category, message));
        }
    }

    private static string CreateDummyExe(string dir, string name)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, name);
        File.WriteAllText(path, "stub");
        return path;
    }

    private static (AppSettings settings, string work, string identityDir, string cleanup) BuildScenario()
    {
        string root = Path.Combine(Path.GetTempPath(), "dmom-orch-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string identityDir = TestIdentity.Create(root).Directory;
        string torExe = CreateDummyExe(Path.Combine(root, "bin"), "tor.exe");
        string caddyExe = CreateDummyExe(Path.Combine(root, "bin"), "caddy.exe");
        string work = Path.Combine(root, "work");
        Directory.CreateDirectory(work);

        var settings = new AppSettings
        {
            TorExecutablePath = torExe,
            CaddyExecutablePath = caddyExe,
            IdentityDirectory = identityDir,
            WorkDirectory = work,
            WebsiteMode = "builtin",
            WebPort = 18080,
            ControlPort = 19051
        };
        return (settings, work, identityDir, root);
    }

    [Fact]
    public async Task Start_Succeeds_AndWritesConfigsAndStopsOnRequest()
    {
        var (settings, work, identityDir, root) = BuildScenario();
        try
        {
            var web = new FakeWeb();
            var tor = new FakeTor();
            var identity = new IdentityVerifier();
            var orchestrator = new ServiceOrchestrator(identity, tor, web, new FakePorts(), new FakeLauncher(), new CollectingLog());

            StartupReport report = await orchestrator.StartAsync(settings, work, identityDir, null, CancellationToken.None);

            Assert.True(report.Success, report.Error);
            Assert.True(File.Exists(Path.Combine(work, "torrc")));
            Assert.True(File.Exists(Path.Combine(work, "Caddyfile")));
            Assert.Contains("HiddenServicePort 80 127.0.0.1:18080", File.ReadAllText(Path.Combine(work, "torrc")));

            StartupReport stop = await orchestrator.StopAsync(CancellationToken.None);
            Assert.True(stop.Success);
            Assert.True(tor.StopCalled);
            Assert.True(web.StopCalled);
        }
        finally
        {
            TestIdentity.Delete(root);
        }
    }

    [Fact]
    public async Task Start_RollsBackCaddy_WhenTorFails()
    {
        var (settings, work, identityDir, root) = BuildScenario();
        try
        {
            var web = new FakeWeb();
            var tor = new FakeTor { FailStart = true };
            var orchestrator = new ServiceOrchestrator(new IdentityVerifier(), tor, web, new FakePorts(), new FakeLauncher(), new CollectingLog());

            StartupReport report = await orchestrator.StartAsync(settings, work, identityDir, null, CancellationToken.None);

            Assert.False(report.Success);
            Assert.True(report.WasRolledBack);
            Assert.True(web.StopCalled);
            Assert.Contains(report.Steps, s => s.Name.Contains("回滚"));
        }
        finally
        {
            TestIdentity.Delete(root);
        }
    }

    [Fact]
    public async Task Start_FailsEarly_WhenPortIsBusy()
    {
        var (settings, work, identityDir, root) = BuildScenario();
        try
        {
            var ports = new FakePorts { Busy = true };
            var orchestrator = new ServiceOrchestrator(new IdentityVerifier(), new FakeTor(), new FakeWeb(), ports, new FakeLauncher(), new CollectingLog());

            StartupReport report = await orchestrator.StartAsync(settings, work, identityDir, null, CancellationToken.None);

            Assert.False(report.Success);
            Assert.Contains(report.Steps, s => s.Name == "检查端口" && !s.Ok);
        }
        finally
        {
            TestIdentity.Delete(root);
        }
    }

    [Fact]
    public async Task Start_FailsEarly_WhenIdentityInvalid()
    {
        var (settings, work, identityDir, root) = BuildScenario();
        try
        {
            File.WriteAllText(Path.Combine(identityDir, "hostname"),
                "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.onion");
            var orchestrator = new ServiceOrchestrator(new IdentityVerifier(), new FakeTor(), new FakeWeb(), new FakePorts(), new FakeLauncher(), new CollectingLog());

            StartupReport report = await orchestrator.StartAsync(settings, work, identityDir, null, CancellationToken.None);

            Assert.False(report.Success);
            Assert.Contains(report.Steps, s => s.Name == "验证 Onion 身份" && !s.Ok);
        }
        finally
        {
            TestIdentity.Delete(root);
        }
    }

    [Fact]
    public async Task Start_FailsWhenTorHostnameMismatchesIdentity()
    {
        var (settings, work, identityDir, root) = BuildScenario();
        try
        {
            var tor = new FakeTor { Hostname = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb.onion" };
            var web = new FakeWeb();
            var orchestrator = new ServiceOrchestrator(new IdentityVerifier(), tor, web, new FakePorts(), new FakeLauncher(), new CollectingLog());

            StartupReport report = await orchestrator.StartAsync(settings, work, identityDir, null, CancellationToken.None);

            Assert.False(report.Success);
            Assert.True(web.StopCalled);
        }
        finally
        {
            TestIdentity.Delete(root);
        }
    }
}
