using DmOM.Core.Abstractions;
using DmOM.Core.Identity;
using DmOM.Core.Models;
using DmOM.Core.Orchestration;
using DmOM.Infrastructure;
using DmOM.Infrastructure.Configuration;
using DmOM.Infrastructure.Identity;
using DmOM.Infrastructure.Logging;
using DmOM.Infrastructure.Net;
using DmOM.Infrastructure.Processes;
using DmOM.Infrastructure.Tor;
using DmOM.Infrastructure.Web;
using DmOM.Infrastructure.Vanity;

namespace DmOM.App.Services;

/// <summary>Composition root: builds the object graph once, no DI container needed.</summary>
public sealed class AppHost
{
    public AppHost()
    {
        Environment = new DmOMEnvironment();
        Logger = new JsonFileLogger(Environment.LogDirectory);
        SettingsStore = new JsonSettingsStore(Environment.SettingsPath);

        AppSettings settings;
        try
        {
            settings = SettingsStore.Load();
        }
        catch (Exception ex)
        {
            Logger.Warn("config", DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("配置文件读取失败，使用默认值: ")) + ex.Message);
            settings = Environment.CreateDefaultSettings();
        }
        Settings = settings;
        ApplyDefaults(Settings);

        Launcher = new WindowsProcessLauncher();
        Ports = new TcpPortChecker();
        Verifier = new IdentityVerifier();
        IdentityStore = new FileIdentityStore(Verifier);
        Tor = new TorManager(Launcher, Logger);
        Web = new CaddyManager(Launcher, Logger);
        Miner = new MkP224oMiner(Launcher, Logger);
        VanityStore = new VanityKeyStore(Verifier);
        Orchestrator = new ServiceOrchestrator(Verifier, Tor, Web, Ports, Launcher, Logger);

        Environment.EnsureBuiltinSite(string.IsNullOrWhiteSpace(settings.Language) ? DmOM.Core.Localization.Loc.SystemDefault() : settings.Language);
        if (!File.Exists(SettingsStore.SettingsPath))
        {
            SettingsStore.Save(Settings);
            Logger.Info("config", DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("首次运行，写入默认配置。")));
        }
        Logger.Info("config", DmOM.Core.Localization.L.T("配置加载完成"));
    }

    public DmOMEnvironment Environment { get; }
    public JsonFileLogger Logger { get; }
    public JsonSettingsStore SettingsStore { get; }
    public AppSettings Settings { get; }
    public WindowsProcessLauncher Launcher { get; }
    public TcpPortChecker Ports { get; }
    public IdentityVerifier Verifier { get; }
    public FileIdentityStore IdentityStore { get; }
    public TorManager Tor { get; }
    public CaddyManager Web { get; }
    public MkP224oMiner Miner { get; }
    public VanityKeyStore VanityStore { get; }
    public ServiceOrchestrator Orchestrator { get; }

    private void ApplyDefaults(AppSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.TorExecutablePath) || !File.Exists(settings.TorExecutablePath))
        {
            settings.TorExecutablePath = DmOMEnvironment.DetectTor() ?? string.Empty;
        }
        if (string.IsNullOrWhiteSpace(settings.CaddyExecutablePath) || !File.Exists(settings.CaddyExecutablePath))
        {
            settings.CaddyExecutablePath = DmOMEnvironment.DetectCaddy() ?? string.Empty;
        }
        if (string.IsNullOrWhiteSpace(settings.WorkDirectory))
        {
            settings.WorkDirectory = Environment.WorkDirectory;
        }
        if (string.IsNullOrWhiteSpace(settings.MinerExecutablePath) || !File.Exists(settings.MinerExecutablePath))
        {
            settings.MinerExecutablePath = DmOMEnvironment.DetectMiner() ?? string.Empty;
        }
        if (string.IsNullOrWhiteSpace(settings.IdentityDirectory))
        {
            settings.IdentityDirectory = DmOMEnvironment.DetectIdentity() ?? string.Empty;
        }
    }

    public void Save()
    {
        SettingsStore.Save(Settings);
        Logger.Info("config", DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("配置已保存。")));
    }

    public async Task ShutdownAsync()
    {
        try
        {
            if (Tor.Status.State != ServiceState.Stopped || Web.Status.State != ServiceState.Stopped)
            {
                await Orchestrator.StopAsync(CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            Logger.Error("app", DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("退出时关闭服务失败")), ex);
        }
    }
}
