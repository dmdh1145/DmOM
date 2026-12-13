using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using DmOM.App.Services;
using DmOM.Core.Abstractions;
using DmOM.Core.Models;
using DmOM.Core.Onion;
using DmOM.Infrastructure;
using DmOM.Infrastructure.Security;
using Microsoft.Win32;

namespace DmOM.App.ViewModels;

public enum Choice
{
    Cancel = 0,
    ExitNow = 1,
    MinimizeToTray = 2
}

public sealed class MainViewModel : ObservableObject
{
    private readonly AppHost _host;
    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _timer;
    private readonly ObservableCollection<LogEntry> _logs = new();
    private readonly ObservableCollection<StartupStep> _steps = new();

    private CancellationTokenSource? _operation;
    private bool _isBusy;
    private bool _isRunning;
    private int _navIndex;
    private string _bootstrapText = "—";
    private int _bootstrapPercent;
    private string _uptimeText = "—";
    private string _lastError = string.Empty;
    private string _identityAclText = string.Empty;
    private IdentityInfo? _identity;
    private string _address = string.Empty;

    private string _theme = "dark";
    private string _accent = "blue";
    private bool _closeToTray;
    private bool _autoStartServices;
    private bool _onboardingCompleted = true;
    private string _languageOption = "system";
    private string _torProxyMode = "system";
    private bool _showWizard;
    private int _wizardStep;
    private string _wizardPrefix = "dmdh";
    private string _wizardStatus = string.Empty;
    private string _wizardAddress = string.Empty;
    private string _wizardSiteDir = string.Empty;
    private bool _wizardMining;
    private int _wizardProgress;
    private readonly DispatcherTimer _wizardTimer;
    private bool _startMinimized;
    private bool _closeBehaviorAsked;

    private string _torPath = string.Empty;
    private string _caddyPath = string.Empty;
    private string _identityDir = string.Empty;
    private string _identityRoot = DmOMEnvironment.DefaultIdentityRoot;
    private string _externalSiteRoot = string.Empty;
    private string _webProxyTarget = string.Empty;
    private string _siteExecutablePath = string.Empty;
    private string _siteArguments = string.Empty;
    private string _siteWorkingDirectory = string.Empty;
    private int _siteStartupTimeout = 60;
    private bool _useBuiltinSite = true;
    private int _webPort;
    private int _controlPort;
    private int _healthTimeout;
    private int _bootstrapTimeout;
    private string _torSocksProxy = string.Empty;

    public MainViewModel(AppHost host, Dispatcher dispatcher)
    {
        _host = host;
        _dispatcher = dispatcher;

        NavItems = BuildNavItems();
        DmOM.Core.Localization.Loc.I.PropertyChanged += (_, _) =>
        {
            NavItems = BuildNavItems();
            Raise(nameof(RunLabel));
        };

        StartCommand = new AsyncRelayCommand(StartAsync, () => !IsBusy && !IsRunning);
        StopCommand = new AsyncRelayCommand(StopAsync, () => IsBusy || IsRunning);
        ImportIdentityCommand = new AsyncRelayCommand(ImportIdentityAsync, () => !IsBusy);
        BackupIdentityCommand = new AsyncRelayCommand(BackupIdentityAsync, () => !IsBusy);
        SaveSettingsCommand = new RelayCommand(SaveSettings, () => !IsBusy);
        VerifyIdentityCommand = new RelayCommand(VerifyIdentity);
        InspectAclCommand = new RelayCommand(InspectAcl);
        CopyAddressCommand = new RelayCommand(CopyAddress, () => !string.IsNullOrEmpty(Address));
        OpenOnionCommand = new RelayCommand(OpenOnion, () => !string.IsNullOrEmpty(Address));
        OpenIdentityFolderCommand = new RelayCommand(OpenIdentityFolder);
        OpenLogFolderCommand = new RelayCommand(() => OpenFolder(_host.Environment.LogDirectory));
        BrowseTorCommand = new RelayCommand(BrowseTor);
        BrowseCaddyCommand = new RelayCommand(BrowseCaddy);
        BrowseSiteCommand = new RelayCommand(BrowseSite);
        BrowseIdentityCommand = new RelayCommand(BrowseIdentityFolder);
        ClearLogsCommand = new RelayCommand(() => Logs.Clear());

        Vanity = new VanityViewModel(_host, dispatcher) { OnIdentitySelected = ApplyIdentityDirectory };

        _wizardTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _wizardTimer.Tick += (_, _) => WizardTick();
        _showWizard = !_host.Settings.OnboardingCompleted;
        WizardNextCommand = new RelayCommand(WizardNext);
        WizardBackCommand = new RelayCommand(() => WizardStep = Math.Max(0, WizardStep - 1));
        WizardSkipCommand = new RelayCommand(WizardSkip);
        WizardMineCommand = new RelayCommand(WizardMine, () => !WizardMining && _wizardPrefix.Trim().Length is > 0 and <= 6);
        WizardBrowseCommand = new RelayCommand(WizardBrowse);
        WizardFinishCommand = new RelayCommand(WizardFinish);

        if (_host.Settings.AutoStartServices)
        {
            _ = dispatcher.BeginInvoke(async () =>
            {
                await Task.Delay(1200);
                if (!IsBusy) await StartAsync();
            });
        }
        _host.Logger.EntryWritten += OnLogEntry;

        LoadFromSettings();
        VerifyIdentity();
        foreach (var entry in _host.Logger.Recent.Take(200).Reverse())
        {
            _logs.Add(entry);
        }

        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => RefreshStatus();
        _timer.Start();
    }

    public IReadOnlyList<string> NavItems { get; private set; } = Array.Empty<string>();

    public VanityViewModel Vanity { get; }
    public ObservableCollection<LogEntry> Logs => _logs;
    public ObservableCollection<StartupStep> Steps => _steps;

    public AsyncRelayCommand StartCommand { get; }
    public AsyncRelayCommand StopCommand { get; }
    public AsyncRelayCommand ImportIdentityCommand { get; }
    public AsyncRelayCommand BackupIdentityCommand { get; }
    public RelayCommand SaveSettingsCommand { get; }
    public RelayCommand VerifyIdentityCommand { get; }
    public RelayCommand InspectAclCommand { get; }
    public RelayCommand CopyAddressCommand { get; }
    public RelayCommand OpenOnionCommand { get; }
    public RelayCommand OpenIdentityFolderCommand { get; }
    public RelayCommand OpenLogFolderCommand { get; }
    public RelayCommand BrowseTorCommand { get; }
    public RelayCommand BrowseCaddyCommand { get; }
    public RelayCommand BrowseSiteCommand { get; }
    public RelayCommand BrowseIdentityCommand { get; }
    public RelayCommand ClearLogsCommand { get; }

    public int NavIndex
    {
        get => _navIndex;
        set => Set(ref _navIndex, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (Set(ref _isBusy, value))
            {
                StartCommand.RaiseCanExecuteChanged();
                StopCommand.RaiseCanExecuteChanged();
                ImportIdentityCommand.RaiseCanExecuteChanged();
                BackupIdentityCommand.RaiseCanExecuteChanged();
                SaveSettingsCommand.RaiseCanExecuteChanged();
                Raise(nameof(IsIdle));
                Raise(nameof(StatePhase));
            }
        }
    }

    public bool IsIdle => !_isBusy;

    public bool IsRunning
    {
        get => _isRunning;
        private set
        {
            if (Set(ref _isRunning, value))
            {
                StopCommand.RaiseCanExecuteChanged();
                StartCommand.RaiseCanExecuteChanged();
                Raise(nameof(RunLabel));
                Raise(nameof(StatePhase));
            }
        }
    }

    public string RunLabel => IsRunning ? DmOM.Core.Localization.Loc.I["Running"] : DmOM.Core.Localization.Loc.I["Stopped"];

    public string StatePhase => IsBusy ? "warn" : IsRunning ? "ok" : "idle";

    public string TorPhase
    {
        get
        {
            TorStatus status = _host.Tor.Status;
            if (status.State == ServiceState.Faulted) return "err";
            if (status.State == ServiceState.Running) return "ok";
            if (status.State == ServiceState.Starting) return "warn";
            return "idle";
        }
    }

    public string WebPhase
    {
        get
        {
            WebServerStatus status = _host.Web.Status;
            if (status.State == ServiceState.Faulted) return "err";
            if (status.State == ServiceState.Running && status.Healthy) return "ok";
            if (status.State == ServiceState.Starting) return "warn";
            return "idle";
        }
    }

    public int BootstrapPercent => _bootstrapPercent;

    public string BootstrapPercentText => _bootstrapPercent > 0 ? $"{_bootstrapPercent}%" : "—";

    public string WebStateText => _host.Web.Status.State switch
    {
        ServiceState.Running => _host.Web.Status.Healthy ? DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("运行中")) : DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("启动中")),
        ServiceState.Starting => DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("启动中")),
        ServiceState.Faulted => DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("异常")),
        _ => DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("已停止"))
    };

    public string UptimeText
    {
        get => _uptimeText;
        private set => Set(ref _uptimeText, value);
    }

    public string LastError
    {
        get => _lastError;
        private set => Set(ref _lastError, value);
    }

    public string Address
    {
        get => _address;
        private set
        {
            if (Set(ref _address, value))
            {
                Raise(nameof(Hostname));
                CopyAddressCommand.RaiseCanExecuteChanged();
                OpenOnionCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string Hostname => string.IsNullOrEmpty(_address) ? "—" : _address + OnionAddress.Suffix;

    public string IdentityDirectory => string.IsNullOrEmpty(_identityDir) ? "—" : _identityDir;
    public string Fingerprint => _identity?.FingerprintSha256 ?? "—";
    public string PublicKeyHex => _identity?.PublicKeyHex ?? "—";

    public string IdentityStatus => _identity switch
    {
        null => DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("未验证")),
        { IsValid: true } => DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("已验证")),
        _ => DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("验证失败"))
    };

    public string IdentityPhase => _identity is null ? "idle" : _identity.IsValid ? "ok" : "err";

    public string IdentityChecks => _identity is null
        ? "—"
        : $"hostname={( _identity.HostnameValid ? "OK" : "FAIL")}  " +
          $"pub={( _identity.PublicKeyValid ? "OK" : "FAIL")}  " +
          $"sec={( _identity.SecretKeyValid ? "OK" : "FAIL")}  " +
          $"pair={( _identity.SecretMatchesPublic ? "OK" : "FAIL")}  " +
          $"addr={( _identity.AddressMatchesPublicKey ? "OK" : "FAIL")}";

    public string IdentityAclText
    {
        get => _identityAclText;
        private set => Set(ref _identityAclText, value);
    }

    public string Theme
    {
        get => _theme;
        set
        {
            if (Set(ref _theme, value))
            {
                Raise(nameof(IsDarkTheme));
                Raise(nameof(IsLightTheme));
                PreviewAppearance();
            }
        }
    }

    public bool IsDarkTheme
    {
        get => _theme == "dark";
        set { if (value) Theme = "dark"; }
    }

    public bool IsLightTheme
    {
        get => _theme == "light";
        set { if (value) Theme = "light"; }
    }

    public string Accent
    {
        get => _accent;
        set
        {
            if (Set(ref _accent, value)) PreviewAppearance();
        }
    }

    private void PreviewAppearance()
    {
        if (Application.Current is App app) app.ApplyPalette(Theme, Accent);
    }

    public string SiteRootDisplay => _useBuiltinSite
        ? _host.Environment.BuiltinSiteDirectory
        : string.IsNullOrWhiteSpace(_externalSiteRoot) ? "—" : _externalSiteRoot;

    public string WorkDirectory => _host.Environment.WorkDirectory;
    public string LogDirectory => _host.Environment.LogDirectory;
    public string VersionText => "DmOM 1.1.0";

    // ---------- settings ----------
    public string TorPath { get => _torPath; set => Set(ref _torPath, value); }
    public string CaddyPath { get => _caddyPath; set => Set(ref _caddyPath, value); }
    public string IdentityDirInput { get => _identityDir; set => Set(ref _identityDir, value); }
    public string IdentityRoot { get => _identityRoot; set => Set(ref _identityRoot, value); }
    public string SiteExecutablePath
    {
        get => _siteExecutablePath;
        set => Set(ref _siteExecutablePath, value);
    }

    public string SiteArguments
    {
        get => _siteArguments;
        set => Set(ref _siteArguments, value);
    }

    public string SiteWorkingDirectory
    {
        get => _siteWorkingDirectory;
        set => Set(ref _siteWorkingDirectory, value);
    }

    public int SiteStartupTimeout
    {
        get => _siteStartupTimeout;
        set => Set(ref _siteStartupTimeout, value);
    }
    public string TorProxyMode
    {
        get => _torProxyMode;
        set
        {
            if (!Set(ref _torProxyMode, value)) return;
            Raise(nameof(ManualProxyEnabled));
        }
    }

    public bool ManualProxyEnabled => string.Equals(_torProxyMode, "manual", StringComparison.OrdinalIgnoreCase);

    public string LanguageOption
    {
        get => _languageOption;
        set => Set(ref _languageOption, value);
    }

    public string WebProxyTarget
    {
        get => _webProxyTarget;
        set => Set(ref _webProxyTarget, value);
    }

    public string ExternalSiteRoot { get => _externalSiteRoot; set { if (Set(ref _externalSiteRoot, value)) Raise(nameof(SiteRootDisplay)); } }
    public int WebPort { get => _webPort; set => Set(ref _webPort, value); }
    public int ControlPort { get => _controlPort; set => Set(ref _controlPort, value); }
    public int HealthTimeout { get => _healthTimeout; set => Set(ref _healthTimeout, value); }
    public int BootstrapTimeout { get => _bootstrapTimeout; set => Set(ref _bootstrapTimeout, value); }
    public string TorSocksProxy { get => _torSocksProxy; set => Set(ref _torSocksProxy, value); }
    public RelayCommand WizardNextCommand { get; private set; } = null!;
    public RelayCommand WizardBackCommand { get; private set; } = null!;
    public RelayCommand WizardSkipCommand { get; private set; } = null!;
    public RelayCommand WizardMineCommand { get; private set; } = null!;
    public RelayCommand WizardBrowseCommand { get; private set; } = null!;
    public RelayCommand WizardFinishCommand { get; private set; } = null!;

    public bool ShowWizard
    {
        get => _showWizard;
        private set
        {
            if (!Set(ref _showWizard, value)) return;
            Raise(nameof(WizardVisibility));
        }
    }

    public System.Windows.Visibility WizardVisibility => _showWizard ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;

    public int WizardStep
    {
        get => _wizardStep;
        private set
        {
            if (!Set(ref _wizardStep, value)) return;
            Raise(nameof(Step1Visibility));
            Raise(nameof(Step2Visibility));
            Raise(nameof(Step3Visibility));
            Raise(nameof(Step4Visibility));
            Raise(nameof(WizardStepLabel));
            WizardStatus = string.Empty;
        }
    }

    public System.Windows.Visibility Step1Visibility => _wizardStep == 0 ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
    public System.Windows.Visibility Step2Visibility => _wizardStep == 1 ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
    public System.Windows.Visibility Step3Visibility => _wizardStep == 2 ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
    public System.Windows.Visibility Step4Visibility => _wizardStep == 3 ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
    public string WizardStepLabel => string.Format(DmOM.Core.Localization.Loc.I["Wizard.Step"], _wizardStep + 1);

    public string WizardLanguage
    {
        get => DmOM.Core.Localization.Loc.I.Language;
        set
        {
            if (string.Equals(value, DmOM.Core.Localization.Loc.I.Language, StringComparison.OrdinalIgnoreCase)) return;
            DmOM.Core.Localization.Loc.I.SetLanguage(value);
            _host.Settings.Language = value;
            _host.Save();
            Raise(nameof(WizardLanguage));
            (Application.Current as App)?.ReloadMainWindow();
        }
    }

    public int WizardProgress
    {
        get => _wizardProgress;
        private set => Set(ref _wizardProgress, value);
    }

    public string WizardPrefix
    {
        get => _wizardPrefix;
        set
        {
            if (!Set(ref _wizardPrefix, value)) return;
            WizardMineCommand?.RaiseCanExecuteChanged();
        }
    }

    public string WizardStatus
    {
        get => _wizardStatus;
        private set => Set(ref _wizardStatus, value);
    }

    public string WizardAddress
    {
        get => _wizardAddress;
        private set => Set(ref _wizardAddress, value);
    }

    public string WizardSiteDir
    {
        get => _wizardSiteDir;
        set => Set(ref _wizardSiteDir, value);
    }

    public bool WizardMining
    {
        get => _wizardMining;
        private set => Set(ref _wizardMining, value);
    }
    public bool AutoStartServices
    {
        get => _autoStartServices;
        set => Set(ref _autoStartServices, value);
    }

    public bool StartMinimized
    {
        get => _startMinimized;
        set => Set(ref _startMinimized, value);
    }

    public bool CloseToTray { get => _closeToTray; set => Set(ref _closeToTray, value); }
    public bool CloseBehaviorAsked { get => _closeBehaviorAsked; private set => Set(ref _closeBehaviorAsked, value); }

    public bool UseBuiltinSite
    {
        get => _useBuiltinSite;
        set
        {
            if (Set(ref _useBuiltinSite, value))
            {
                Raise(nameof(UseExternalSite));
                Raise(nameof(SiteRootDisplay));
            }
        }
    }

    public bool UseExternalSite
    {
        get => !_useBuiltinSite;
        set => UseBuiltinSite = !value;
    }

    // ---------- lifecycle ----------
    private void LoadFromSettings()
    {
        var s = _host.Settings;
        _torPath = s.TorExecutablePath;
        _caddyPath = s.CaddyExecutablePath;
        _identityDir = s.IdentityDirectory;
        _externalSiteRoot = s.ExternalWebsiteRoot;
        _webProxyTarget = s.WebProxyTarget;
        _siteExecutablePath = s.SiteExecutablePath;
        _siteArguments = s.SiteArguments;
        _siteWorkingDirectory = s.SiteWorkingDirectory;
        _siteStartupTimeout = s.SiteStartupTimeoutSeconds;
        _useBuiltinSite = !string.Equals(s.WebsiteMode, "external", StringComparison.OrdinalIgnoreCase);
        _webPort = s.WebPort;
        _controlPort = s.ControlPort;
        _healthTimeout = s.HealthTimeoutSeconds;
        _bootstrapTimeout = s.BootstrapTimeoutSeconds;
        _closeToTray = s.CloseToTray;
        _autoStartServices = s.AutoStartServices;
        _onboardingCompleted = s.OnboardingCompleted;
        _languageOption = string.IsNullOrWhiteSpace(s.Language) ? "system" : s.Language;
        _startMinimized = s.StartMinimized;
        _closeBehaviorAsked = s.CloseBehaviorAsked;
        _theme = string.Equals(s.Theme, "light", StringComparison.OrdinalIgnoreCase) ? "light" : "dark";
        _accent = string.IsNullOrWhiteSpace(s.Accent) ? "blue" : s.Accent;
        _torSocksProxy = s.TorSocksProxy;
        _torProxyMode = string.IsNullOrWhiteSpace(s.TorProxyMode) ? "system" : s.TorProxyMode;
    }

    private void ApplyToSettings()
    {
        var s = _host.Settings;
        s.TorExecutablePath = TorPath.Trim();
        s.CaddyExecutablePath = CaddyPath.Trim();
        s.IdentityDirectory = IdentityDirInput.Trim();
        s.ExternalWebsiteRoot = ExternalSiteRoot.Trim();
        s.WebProxyTarget = WebProxyTarget.Trim();
        s.SiteExecutablePath = SiteExecutablePath.Trim();
        s.SiteArguments = SiteArguments.Trim();
        s.SiteWorkingDirectory = SiteWorkingDirectory.Trim();
        s.SiteStartupTimeoutSeconds = Math.Clamp(SiteStartupTimeout, 5, 300);
        s.WebsiteMode = UseBuiltinSite ? "builtin" : "external";
        s.WebPort = WebPort;
        s.ControlPort = ControlPort;
        s.HealthTimeoutSeconds = HealthTimeout;
        s.BootstrapTimeoutSeconds = BootstrapTimeout;
        s.CloseToTray = CloseToTray;
        s.Language = _languageOption == "system" ? string.Empty : _languageOption;
        s.OnboardingCompleted = _onboardingCompleted;
        s.AutoStartServices = AutoStartServices;
        s.StartMinimized = StartMinimized;
        s.CloseBehaviorAsked = CloseBehaviorAsked;
        s.Theme = Theme;
        s.Accent = Accent;
        s.TorSocksProxy = TorSocksProxy.Trim();
        s.TorProxyMode = TorProxyMode;
        s.WorkDirectory = _host.Environment.WorkDirectory;
    }

    public void SaveSettings()
    {
        try
        {
            ApplyToSettings();
            Infrastructure.Configuration.JsonSettingsStore.Validate(_host.Settings);
            _host.Save();
            string resolved = _languageOption == "system"
                ? DmOM.Core.Localization.Loc.SystemDefault()
                : _languageOption;
            bool languageChanged = !string.Equals(DmOM.Core.Localization.Loc.I.Language, resolved, StringComparison.OrdinalIgnoreCase);
            DmOM.Core.Localization.Loc.I.SetLanguage(resolved);
            if (Application.Current is App app)
            {
                if (languageChanged) app.ReloadMainWindow();
                app.ApplyVisualSettings();
            }
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            _host.Logger.Error("config", DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("保存设置失败")), ex);
        }
    }

    public void PersistQuietly()
    {
        try
        {
            ApplyToSettings();
            _host.Save();
        }
        catch (Exception)
        {
        }
    }

    public void VerifyIdentity()
    {
        try
        {
            _identity = _host.Verifier.Verify(_host.Settings.IdentityDirectory);
            Address = string.IsNullOrEmpty(_identity.OnionAddress) ? string.Empty : _identity.OnionAddress;
            _host.Logger.Info("identity", _identity.IsValid ? DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("身份验证通过")) : DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("身份验证失败: ")) + _identity.Problem);
        }
        catch (Exception ex)
        {
            _identity = null;
            _host.Logger.Error("identity", DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("身份验证异常")), ex);
        }
        Raise(nameof(IdentityStatus));
        Raise(nameof(IdentityPhase));
        Raise(nameof(IdentityChecks));
        Raise(nameof(Fingerprint));
        Raise(nameof(PublicKeyHex));
        Raise(nameof(IdentityDirectory));
        Raise(nameof(Address));
        Raise(nameof(Hostname));
    }

    private void InspectAcl()
    {
        try
        {
            IdentityAclText = string.IsNullOrWhiteSpace(_host.Settings.IdentityDirectory)
                ? "—"
                : AclHelper.Describe(_host.Settings.IdentityDirectory);
        }
        catch (Exception ex)
        {
            IdentityAclText = ex.Message;
        }
    }

    private void WizardNext()
    {
        if (_wizardStep < 2)
        {
            WizardStep += 1;
            return;
        }
        if (_wizardStep == 2)
        {
            if (string.IsNullOrWhiteSpace(_host.Settings.IdentityDirectory) ||
                !_host.Verifier.Verify(_host.Settings.IdentityDirectory).IsValid)
            {
                WizardStatus = DmOM.Core.Localization.Loc.I["Wizard.Mine.Failed"];
                return;
            }
            WizardStep = 3;
            return;
        }
        WizardFinish();
    }

    private void WizardMine()
    {
        if (WizardMining) return;
        if (WizardPrefix.Trim().Length > 6)
        {
            WizardStatus = DmOM.Core.Localization.Loc.I["Wizard.Mine.TooLong"];
            return;
        }
        if (!Core.Vanity.VanityMath.IsValidPrefix(WizardPrefix))
        {
            WizardStatus = DmOM.Core.Localization.Loc.I["Wizard.Mine.TooLong"];
            return;
        }

        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DmOM", "keys");
        try
        {
            _host.Miner.Start(new Core.Models.VanityMinerOptions(
                _host.Settings.MinerExecutablePath,
                WizardPrefix.Trim(),
                1,
                3,
                dir));
            WizardMining = true;
            WizardStatus = DmOM.Core.Localization.Loc.I["Wizard.Mine.Running"];
            _wizardTimer.Start();
        }
        catch (Exception ex)
        {
            WizardStatus = ex.Message;
        }
    }

    private void WizardTick()
    {
        var progress = _host.Miner.GetProgress();
        WizardProgress = Math.Clamp((int)Math.Round(progress.Probability * 100), 0, 100);
        if (progress.Found >= 1)
        {
            _wizardTimer.Stop();
            _ = _host.Miner.StopAsync(CancellationToken.None);
            WizardMining = false;

            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DmOM", "keys");
            var keys = _host.VanityStore.Scan(dir);
            var first = keys.FirstOrDefault(k => k.IsValid);
            if (first is null)
            {
                WizardStatus = DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("未找到有效的地址目录。"));
                return;
            }
            _host.Settings.IdentityDirectory = first.DirectoryPath;
            _host.Save();
            VerifyIdentity();
            WizardAddress = first.Address + ".onion";
            WizardProgress = 100;
            WizardStatus = DmOM.Core.Localization.Loc.I["Wizard.Mine.Done"];
            return;
        }
        if (!progress.Running)
        {
            _wizardTimer.Stop();
            WizardMining = false;
            if (progress.Found == 0) WizardStatus = DmOM.Core.Localization.Loc.I["Wizard.Mine.Failed"];
        }
    }

    private void WizardBrowse()
    {
        var dialog = new OpenFolderDialog { Title = DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("选择静态站点目录")) };
        if (dialog.ShowDialog() != true) return;
        string dir = dialog.FolderName;
        if (!File.Exists(Path.Combine(dir, "index.html")))
        {
            WizardStatus = DmOM.Core.Localization.Loc.I["Wizard.Site.NoIndex"];
            return;
        }
        WizardSiteDir = dir;
        WizardStatus = DmOM.Core.Localization.Loc.I["Wizard.Site.Selected"];
    }

    private void WizardFinish()
    {
        if (!string.IsNullOrWhiteSpace(WizardSiteDir))
        {
            _host.Settings.WebsiteMode = "external";
            _host.Settings.ExternalWebsiteRoot = WizardSiteDir;
        }
        else
        {
            _host.Settings.WebsiteMode = "builtin";
        }
        _onboardingCompleted = true;
        _host.Settings.OnboardingCompleted = true;
        _host.Save();
        ShowWizard = false;
    }

    private void WizardSkip()
    {
        _onboardingCompleted = true;
        _host.Settings.OnboardingCompleted = true;
        _host.Save();
        ShowWizard = false;
    }
    private static string[] BuildNavItems()
    {
        bool zh = DmOM.Core.Localization.Loc.I.Language == "zh";
        return zh
            ? new[] { DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("仪表盘")), DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("Onion 身份")), "Tor", "Web", DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("地址")), DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("日志")), DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("设置")) }
            : new[] { "Dashboard", "Onion identity", "Tor", "Web", "Addresses", "Logs", "Settings" };
    }
    private void ApplyProxyMode()
    {
        var settings = _host.Settings;
        settings.EffectiveSocksProxy = string.Empty;
        settings.EffectiveHttpProxy = string.Empty;

        if (string.Equals(TorProxyMode, "manual", StringComparison.OrdinalIgnoreCase))
        {
            settings.EffectiveSocksProxy = TorSocksProxy.Trim();
            return;
        }
        if (!string.Equals(TorProxyMode, "system", StringComparison.OrdinalIgnoreCase)) return;

        DmOM.App.Services.SystemProxyDetector.Result proxy = DmOM.App.Services.SystemProxyDetector.Resolve();
        if (!proxy.HasProxy) return;
        if (proxy.Kind == "socks") settings.EffectiveSocksProxy = proxy.Endpoint;
        else settings.EffectiveHttpProxy = proxy.Endpoint;
        _host.Logger.Info("startup", $"系统代理: {proxy.Kind} {proxy.Endpoint}");
    }
    private async Task StartAsync()
    {
        if (IsBusy || IsRunning) return;
        ApplyProxyMode();
        IsBusy = true;
        LastError = string.Empty;
        _steps.Clear();
        _operation = new CancellationTokenSource();

        try
        {
            ApplyToSettings();
            _host.Save();

            var progress = new Progress<(int Percent, string Summary)>(p =>
            {
                _bootstrapPercent = p.Percent;
                Raise(nameof(BootstrapPercent));
                Raise(nameof(BootstrapPercentText));
                Raise(nameof(TorPhase));
            });

            StartupReport report = await _host.Orchestrator
                .StartAsync(_host.Settings, _host.Environment.WorkDirectory, _host.Settings.IdentityDirectory, progress, _operation.Token)
                .ConfigureAwait(true);

            foreach (StartupStep step in report.Steps)
            {
                _steps.Add(step);
            }

            if (report.Success)
            {
                IsRunning = true;
                _host.Logger.Info("startup", DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("服务已启动")));
            }
            else
            {
                LastError = report.Error ?? DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("启动失败"));
                _host.Logger.Error("startup", LastError);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            _host.Logger.Error("startup", DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("启动异常")), ex);
        }
        finally
        {
            _operation?.Dispose();
            _operation = null;
            IsBusy = false;
            RefreshStatus();
        }
    }

    private async Task StopAsync()
    {
        if (IsBusy)
        {
            _operation?.Cancel();
            LastError = DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("正在取消启动…"));
            return;
        }
        IsBusy = true;
        _operation = new CancellationTokenSource();
        try
        {
            StartupReport report = await _host.Orchestrator.StopAsync(_operation.Token).ConfigureAwait(true);
            _steps.Clear();
            foreach (StartupStep step in report.Steps)
            {
                _steps.Add(step);
            }
            if (report.Success)
            {
                IsRunning = false;
            }
            else
            {
                LastError = report.Error ?? DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("停止失败"));
            }
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            _host.Logger.Error("shutdown", DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("停止异常")), ex);
        }
        finally
        {
            _operation?.Dispose();
            _operation = null;
            IsBusy = false;
            RefreshStatus();
        }
    }

    private async Task ImportIdentityAsync()
    {
        var dialog = new OpenFolderDialog { Title = DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("选择身份目录")), Multiselect = false };
        if (dialog.ShowDialog() != true) return;

        IsBusy = true;
        try
        {
            IdentityInfo imported = await _host.IdentityStore
                .ImportAsync(dialog.FolderName, IdentityRoot, CancellationToken.None)
                .ConfigureAwait(true);
            _host.Settings.IdentityDirectory = imported.DirectoryPath;
            _host.Save();
            _identityDir = imported.DirectoryPath;
            Raise(nameof(IdentityDirInput));
            VerifyIdentity();
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            _host.Logger.Error("identity", DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("导入失败")), ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task BackupIdentityAsync()
    {
        IsBusy = true;
        try
        {
            string target = await Task.Run(() =>
                _host.IdentityStore.ExportBackup(_host.Settings.IdentityDirectory, _host.Environment.BackupDirectory))
                .ConfigureAwait(true);
            MessageBox.Show("已备份到：\n" + target, "DmOM", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            _host.Logger.Error("identity", DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("备份失败")), ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void CopyAddress()
    {
        if (string.IsNullOrEmpty(Address)) return;
        try
        {
            Clipboard.SetText(Hostname);
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
        }
    }

    private void OpenOnion()
    {
        if (string.IsNullOrEmpty(Address)) return;
        try
        {
            string url = "http://" + Hostname;
            string? torBrowser = TorBrowserLocator.Find();
            if (torBrowser is not null)
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = torBrowser,
                    Arguments = url,
                    UseShellExecute = false
                });
            }
            else
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = TorBrowserLocator.DownloadUrl,
                    UseShellExecute = true
                });
            }
        }
        catch (Exception ex)
        {
            LastError = DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("打开失败: ")) + ex.Message;
        }
    }

    private void OpenIdentityFolder()
    {
        if (string.IsNullOrWhiteSpace(_host.Settings.IdentityDirectory)) return;
        OpenFolder(_host.Settings.IdentityDirectory);
    }

    private void OpenFolder(string path)
    {
        try
        {
            if (!Directory.Exists(path)) Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            LastError = DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("打开目录失败: ")) + ex.Message;
        }
    }

    private void BrowseTor() => BrowseFile(DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("选择 tor.exe")), path => TorPath = path);
    private void BrowseCaddy() => BrowseFile(DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("选择 caddy.exe")), path => CaddyPath = path);

    private void BrowseFile(string title, Action<string> assign)
    {
        var dialog = new OpenFileDialog { Title = title, Filter = DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("可执行文件|*.exe")), CheckFileExists = true };
        if (dialog.ShowDialog() == true)
        {
            assign(dialog.FileName);
        }
    }

    private void BrowseSite()
    {
        var dialog = new OpenFolderDialog { Title = DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("选择网站目录")), Multiselect = false };
        if (dialog.ShowDialog() == true)
        {
            ExternalSiteRoot = dialog.FolderName;
            UseBuiltinSite = false;
        }
    }

    private void BrowseIdentityFolder()
    {
        var dialog = new OpenFolderDialog { Title = DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("选择身份目录")), Multiselect = false };
        if (dialog.ShowDialog() == true)
        {
            IdentityDirInput = dialog.FolderName;
            ApplyToSettings();
            Raise(nameof(IdentityDirectory));
            VerifyIdentity();
        }
    }

    // ---------- close behaviour ----------
    public Choice AskCloseBehaviorOnce()
    {
        var dialog = new Views.CloseDialog { Owner = Application.Current.MainWindow };
        bool? shown = dialog.ShowDialog();
        if (shown != true || dialog.Result == Choice.Cancel)
        {
            return Choice.Cancel;
        }

        Choice choice = dialog.Result;
        CloseBehaviorAsked = true;
        CloseToTray = choice == Choice.MinimizeToTray;
        PersistQuietly();
        return choice;
    }
    /// <summary>Adopts a freshly mined identity; services must be restarted afterwards.</summary>
    public void ApplyIdentityDirectory(string directory)
    {
        _host.Settings.IdentityDirectory = directory;
        _host.Save();
        _identityDir = directory;
        Raise(nameof(IdentityDirInput));
        VerifyIdentity();
        NavIndex = 0;
    }

    private void RefreshStatus()
    {
        TorStatus tor = _host.Tor.Status;
        WebServerStatus web = _host.Web.Status;

        if (tor.BootstrapPercent != _bootstrapPercent)
        {
            _bootstrapPercent = tor.BootstrapPercent;
            Raise(nameof(BootstrapPercent));
            Raise(nameof(BootstrapPercentText));
        }

        TimeSpan uptime = tor.Uptime > web.Uptime ? tor.Uptime : web.Uptime;
        UptimeText = uptime <= TimeSpan.Zero ? "—" : $"{(int)uptime.TotalHours:00}:{uptime.Minutes:00}:{uptime.Seconds:00}";

        bool running = tor.State == ServiceState.Running && web.State == ServiceState.Running;
        if (running != IsRunning && !IsBusy)
        {
            IsRunning = running;
        }
        Raise(nameof(TorPhase));
        Raise(nameof(WebPhase));
        Raise(nameof(WebStateText));
    }

    private void OnLogEntry(object? sender, LogEntry entry)
    {
        if (!_dispatcher.CheckAccess())
        {
            _dispatcher.BeginInvoke(() => OnLogEntry(sender, entry));
            return;
        }
        _logs.Insert(0, entry);
        while (_logs.Count > 400)
        {
            _logs.RemoveAt(_logs.Count - 1);
        }
    }
}
