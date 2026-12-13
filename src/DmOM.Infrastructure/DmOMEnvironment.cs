using DmOM.Core.Models;

namespace DmOM.Infrastructure;

/// <summary>File system layout of a DmOM installation plus first-run defaults.</summary>
public sealed class DmOMEnvironment
{
    public const string DefaultIdentityRoot = @"I:\DmOM-Keys";

    public DmOMEnvironment(string? appDataRoot = null)
    {
        string root = appDataRoot ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DmOM");
        RootDirectory = root;
        LogDirectory = Path.Combine(root, "logs");
        WorkDirectory = Path.Combine(root, "work");
        RuntimeDirectory = Path.Combine(root, "runtime");
        BackupDirectory = Path.Combine(root, "backups");

        Directory.CreateDirectory(LogDirectory);
        Directory.CreateDirectory(WorkDirectory);
        Directory.CreateDirectory(RuntimeDirectory);
        Directory.CreateDirectory(BackupDirectory);
    }

    public string RootDirectory { get; }
    public string LogDirectory { get; }
    public string WorkDirectory { get; }
    public string RuntimeDirectory { get; }
    public string BackupDirectory { get; }

    public string SettingsPath => Path.Combine(RootDirectory, "settings.json");

    public string BuiltinSiteDirectory => Path.Combine(WorkDirectory, "site");

    public static string[] TorCandidates() => new[]
    {
        // Bundled with the installer: <app>\runtime\tor\tor\tor.exe
        Path.Combine(AppContext.BaseDirectory, "runtime", "tor", "tor", "tor.exe"),
        Path.Combine(AppContext.BaseDirectory, "runtime", "tor", "tor.exe"),
        // Tor Expert Bundle layout: runtime\tor\tor\tor.exe
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DmOM", "runtime", "tor", "tor", "tor.exe"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DmOM", "runtime", "tor", "tor.exe"),
        @"I:\DmOM\runtime\tor\tor\tor.exe",
        @"C:\DmOM\runtime\tor\tor\tor.exe",
        @"C:\Tor\tor.exe",
        @"D:\Tor\tor.exe",
        @"D:\Tor\tor\tor.exe",
        @"D:\DmOM\runtime\tor\tor\tor.exe"
    };

    public static string[] CaddyCandidates() => new[]
    {
        Path.Combine(AppContext.BaseDirectory, "runtime", "caddy", "caddy.exe"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DmOM", "runtime", "caddy", "caddy.exe"),
        @"I:\DmOM\runtime\caddy\caddy.exe",
        @"C:\DmOM\runtime\caddy\caddy.exe",
        @"C:\Caddy\caddy.exe",
        @"D:\Caddy\caddy.exe",
        @"D:\DmOM\runtime\caddy\caddy.exe"
    };

    public static string? DetectTor() => TorCandidates().FirstOrDefault(File.Exists);

    public static string? DetectCaddy() => CaddyCandidates().FirstOrDefault(File.Exists);

    public static string[] MinerCandidates() => new[]
    {
        @"I:\DmOM\tools\mkp224o\mkp224o.exe",
        Path.Combine(AppContext.BaseDirectory, "runtime", "mkp224o", "mkp224o.exe"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DmOM", "runtime", "mkp224o", "mkp224o.exe"),
        @"C:\Users\Administrator\dmdh-build\mkp224o-master\mkp224o.exe"
    };

    public static string? DetectMiner() => MinerCandidates().FirstOrDefault(File.Exists);

    /// <summary>Finds an existing verified-looking identity folder under the default key root.</summary>
    public static string? DetectIdentity()
    {
        if (!Directory.Exists(DefaultIdentityRoot)) return null;
        return Directory.EnumerateDirectories(DefaultIdentityRoot, "*.onion")
            .OrderByDescending(Directory.GetLastWriteTime)
            .FirstOrDefault();
    }

    public AppSettings CreateDefaultSettings()
    {
        var settings = new AppSettings
        {
            TorExecutablePath = DetectTor() ?? string.Empty,
            CaddyExecutablePath = DetectCaddy() ?? string.Empty,
            IdentityDirectory = DetectIdentity() ?? string.Empty,
            TorDataDirectory = Path.Combine(WorkDirectory, "tor-data"),
            WorkDirectory = WorkDirectory
        };
        return settings;
    }

    /// <summary>Materializes the built-in test page in the requested UI language.</summary>
    public string EnsureBuiltinSite(string? language = null)
    {
        Directory.CreateDirectory(BuiltinSiteDirectory);
        string html = ReadEmbedded("DmOM.site.index.html");
        bool zh = string.Equals(language, "zh", StringComparison.OrdinalIgnoreCase);
        html = html
            .Replace("{{LANG}}", zh ? "zh-CN" : "en")
            .Replace("{{TITLE}}", zh ? DmOM.Core.Localization.L.T("DmOM 运行中") : "DmOM is running")
            .Replace("{{HEADING}}", zh ? DmOM.Core.Localization.L.T("DmOM 运行中") : "DmOM is running")
            .Replace("{{LINE1}}", zh ? DmOM.Core.Localization.L.T("这是内置测试页，尚未配置站点目录。") : "This is the built-in test page. No site folder is configured yet.")
            .Replace("{{LINE2}}", zh ? DmOM.Core.Localization.L.T("请在「设置 → Web」中选择静态站点目录，然后重启服务。") : "Choose a static site directory in Settings → Web, then restart the service.");
        File.WriteAllText(Path.Combine(BuiltinSiteDirectory, "index.html"), html);
        return BuiltinSiteDirectory;
    }

    private static string ReadEmbedded(string resourceName)
    {
        using Stream? stream = typeof(DmOMEnvironment).Assembly.GetManifestResourceStream(resourceName);
        if (stream is null) throw new InvalidOperationException(DmOM.Core.Localization.L.T("缺少内置资源: ") + resourceName);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
    private static void WriteEmbeddedIfMissing(string resourceName, string targetPath)
    {
        if (File.Exists(targetPath)) return;

        using Stream? stream = typeof(DmOMEnvironment).Assembly.GetManifestResourceStream(resourceName);
        if (stream is null) return;

        using var file = File.Create(targetPath);
        stream.CopyTo(file);
    }


}
