namespace DmOM.Core.Models;

/// <summary>Persisted application settings. Serialized as JSON, never contains key material.</summary>
public sealed class AppSettings
{
    public string TorExecutablePath { get; set; } = string.Empty;
    public string CaddyExecutablePath { get; set; } = string.Empty;

    public string IdentityDirectory { get; set; } = string.Empty;
    public string TorDataDirectory { get; set; } = string.Empty;
    public string WorkDirectory { get; set; } = string.Empty;

    public int WebPort { get; set; } = 18080;
    public int ControlPort { get; set; } = 19051;
    public int HiddenServiceVirtualPort { get; set; } = 80;

    /// <summary>"builtin" or "external".</summary>
    public string WebsiteMode { get; set; } = "builtin";
    public string ExternalWebsiteRoot { get; set; } = string.Empty;

    /// <summary>When set (e.g. 127.0.0.1:3111), Caddy reverse-proxies to this local site server.</summary>
    public string WebProxyTarget { get; set; } = string.Empty;

    /// <summary>Optional site server process that DmOM starts/stops together with the services.</summary>
    public string SiteExecutablePath { get; set; } = string.Empty;
    public string SiteArguments { get; set; } = string.Empty;
    public string SiteWorkingDirectory { get; set; } = string.Empty;
    public int SiteStartupTimeoutSeconds { get; set; } = 60;

    public string Theme { get; set; } = "dark";
    /// <summary>Accent preset: green | blue | purple | amber | red | cyan.</summary>
    public string Accent { get; set; } = "blue";
    /// <summary>Whether the first-close behaviour dialog has been answered.</summary>
    public bool CloseBehaviorAsked { get; set; }
    public bool CloseToTray { get; set; }

    /// <summary>Start tor/caddy/site automatically when DmOM launches.</summary>
    /// <summary>UI language: zh, en, or empty to follow the system.</summary>
    public string Language { get; set; } = string.Empty;

    public bool OnboardingCompleted { get; set; }

    public bool AutoStartServices { get; set; }

    /// <summary>Hide the main window on launch (runs in the tray).</summary>
    public bool StartMinimized { get; set; } = true;
    public bool MinimizeToTray { get; set; }
    /// <summary>Optional local SOCKS5 proxy for Tor's own connections, e.g. "127.0.0.1:7897". Empty = direct.</summary>
    public string TorSocksProxy { get; set; } = string.Empty;

    /// <summary>system | manual | none</summary>
    public string TorProxyMode { get; set; } = "system";

    [System.Text.Json.Serialization.JsonIgnore]
    public string EffectiveSocksProxy { get; set; } = string.Empty;

    [System.Text.Json.Serialization.JsonIgnore]
    public string EffectiveHttpProxy { get; set; } = string.Empty;

    public string MinerExecutablePath { get; set; } = string.Empty;
    public string VanityDirectory { get; set; } = @"I:\DmOM-Keys\vanity";
    public string VanityPrefix { get; set; } = "dmdh";
    public int VanityCount { get; set; } = 1;
    public int VanityThreads { get; set; } = 3;
    public int BootstrapTimeoutSeconds { get; set; } = 300;
    public int HealthTimeoutSeconds { get; set; } = 30;
    public int StopTimeoutSeconds { get; set; } = 45;

    public TimeSpan BootstrapTimeout => TimeSpan.FromSeconds(Math.Clamp(BootstrapTimeoutSeconds, 10, 1800));
    public TimeSpan HealthTimeout => TimeSpan.FromSeconds(Math.Clamp(HealthTimeoutSeconds, 3, 300));
    public TimeSpan StopTimeout => TimeSpan.FromSeconds(Math.Clamp(StopTimeoutSeconds, 5, 600));

    public AppSettings Clone() => (AppSettings)MemberwiseClone();
}
