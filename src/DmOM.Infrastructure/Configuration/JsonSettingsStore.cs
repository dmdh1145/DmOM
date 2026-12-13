using System.Text.Json;
using DmOM.Core.Abstractions;
using DmOM.Core.Models;
using DmOM.Core.Security;

namespace DmOM.Infrastructure.Configuration;

/// <summary>JSON settings store. Writes are atomic (temp file + replace) and never contain key material.</summary>
public sealed class JsonSettingsStore : ISettingsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public JsonSettingsStore(string settingsPath)
    {
        SettingsPath = settingsPath;
        Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
    }

    public string SettingsPath { get; }

    public AppSettings Load()
    {
        if (!File.Exists(SettingsPath))
        {
            return new AppSettings();
        }

        try
        {
            string json = File.ReadAllText(SettingsPath);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, Options) ?? new AppSettings();
            Validate(settings);
            return settings;
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            throw new ConfigurationException(DmOM.Core.Localization.L.T("配置文件读取失败"), ex);
        }
    }

    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Validate(settings);

        string json = JsonSerializer.Serialize(settings, Options);
        string temp = SettingsPath + ".tmp";
        File.WriteAllText(temp, json);
        File.Move(temp, SettingsPath, overwrite: true);
    }

    public static void Validate(AppSettings settings)
    {
        if (settings.WebPort is < 1 or > 65535) throw new ConfigurationException(DmOM.Core.Localization.L.T("Web 端口无效。"));
        if (settings.ControlPort is < 1 or > 65535) throw new ConfigurationException(DmOM.Core.Localization.L.T("控制端口无效。"));
        if (settings.WebPort == settings.ControlPort) throw new ConfigurationException(DmOM.Core.Localization.L.T("Web 端口与控制端口不能相同。"));
        if (settings.HiddenServiceVirtualPort is < 1 or > 65535) throw new ConfigurationException(DmOM.Core.Localization.L.T("隐藏服务端口无效。"));
    }
}
