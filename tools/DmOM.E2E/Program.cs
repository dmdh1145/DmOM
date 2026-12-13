// End-to-end harness: drives the real ServiceOrchestrator against real tor.exe and caddy.exe.
// It prints a machine-readable step log and exits non-zero if the pipeline fails.
using System.Net.Http;
using DmOM.Core.Identity;
using DmOM.Core.Models;
using DmOM.Core.Orchestration;
using DmOM.Infrastructure;
using DmOM.Infrastructure.Logging;
using DmOM.Infrastructure.Net;
using DmOM.Infrastructure.Processes;
using DmOM.Infrastructure.Tor;
using DmOM.Infrastructure.Web;

var env = new DmOMEnvironment();
var log = new JsonFileLogger(env.LogDirectory);
var settings = env.CreateDefaultSettings();

string runtime = env.RuntimeDirectory;
settings.TorExecutablePath = DmOMEnvironment.DetectTor() ?? Path.Combine(runtime, "tor", "tor", "tor.exe");
settings.CaddyExecutablePath = DmOMEnvironment.DetectCaddy() ?? Path.Combine(runtime, "caddy", "caddy.exe");
settings.IdentityDirectory = DmOMEnvironment.DetectIdentity() ?? settings.IdentityDirectory;
settings.WebsiteMode = "builtin";
settings.BootstrapTimeoutSeconds = int.TryParse(Environment.GetEnvironmentVariable("DMOM_BOOTSTRAP_TIMEOUT"), out int bt) ? bt : 240;
settings.TorSocksProxy = Environment.GetEnvironmentVariable("DMOM_TOR_SOCKS") ?? string.Empty;
env.EnsureBuiltinSite();

Console.WriteLine($"runtime  : {runtime}");
Console.WriteLine($"tor      : {settings.TorExecutablePath} (exists={File.Exists(settings.TorExecutablePath)})");
Console.WriteLine($"caddy    : {settings.CaddyExecutablePath} (exists={File.Exists(settings.CaddyExecutablePath)})");
Console.WriteLine($"identity : {settings.IdentityDirectory}");

var verifier = new IdentityVerifier();
IdentityInfo identity = verifier.Verify(settings.IdentityDirectory);
Console.WriteLine($"identity.valid = {identity.IsValid}  address={identity.OnionAddress}  problem={identity.Problem}");
if (!identity.IsValid)
{
    return 2;
}

var launcher = new WindowsProcessLauncher();
var tor = new TorManager(launcher, log);
var web = new CaddyManager(launcher, log);
var orchestrator = new ServiceOrchestrator(verifier, tor, web, new TcpPortChecker(), launcher, log);

using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(
    int.TryParse(Environment.GetEnvironmentVariable("DMOM_E2E_MINUTES"), out int minutes) ? minutes : 8));
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

var progress = new Progress<(int Percent, string Summary)>(p =>
    Console.WriteLine($"  [bootstrap] {p.Percent,3}% {p.Summary}"));

StartupReport report;
try
{
    report = await orchestrator.StartAsync(settings, env.WorkDirectory, settings.IdentityDirectory, progress, cts.Token);
}
catch (OperationCanceledException)
{
    Console.WriteLine("RESULT: TIMEOUT / CANCELLED");
    await orchestrator.StopAsync(CancellationToken.None);
    return 3;
}

foreach (StartupStep step in report.Steps)
{
    Console.WriteLine($"  step {(step.Ok ? "OK  " : "FAIL")} {step.Name}{(step.Detail is null ? "" : " :: " + step.Detail)}");
}

Console.WriteLine($"start.success = {report.Success}  rolledBack={report.WasRolledBack}  error={report.Error}");

if (report.Success)
{
    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
    string local = $"http://127.0.0.1:{settings.WebPort}/";
    try
    {
        var response = await http.GetAsync(local);
        string body = await response.Content.ReadAsStringAsync();
        Console.WriteLine($"http {local} -> {(int)response.StatusCode} {response.StatusCode}, {body.Length} bytes");
        Console.WriteLine($"http.body.contains.marker = {body.Contains("DmOM")}");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"http probe failed: {ex.Message}");
    }

    string hostnamePath = Path.Combine(settings.IdentityDirectory, "hostname");
    string published = File.Exists(hostnamePath) ? File.ReadAllText(hostnamePath).Trim() : "<missing>";
    Console.WriteLine($"hostname file = {published}");
    Console.WriteLine($"hostname.match = {(published == identity.OnionAddress + ".onion")}");
    Console.WriteLine($"tor.bootstrap  = {tor.Status.BootstrapPercent}% {tor.Status.BootstrapSummary}");
    Console.WriteLine($"caddy.healthy  = {web.Status.Healthy}");
}

Console.WriteLine("--- stopping ---");
StartupReport stop = await orchestrator.StopAsync(CancellationToken.None);
foreach (StartupStep step in stop.Steps)
{
    Console.WriteLine($"  stop {(step.Ok ? "OK  " : "FAIL")} {step.Name}{(step.Detail is null ? "" : " :: " + step.Detail)}");
}
Console.WriteLine($"stop.success = {stop.Success}; owned processes running = {launcher.Owned.Count(p => !p.HasExited)}");

Console.WriteLine(report.Success ? "RESULT: PASS" : "RESULT: FAIL (see report.error above)");
return report.Success ? 0 : 1;
