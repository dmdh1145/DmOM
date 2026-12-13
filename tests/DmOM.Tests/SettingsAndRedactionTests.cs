using DmOM.Core.Abstractions;
using DmOM.Core.Models;
using DmOM.Core.Security;
using DmOM.Infrastructure.Configuration;
using Xunit;

namespace DmOM.Tests;

public sealed class SettingsAndRedactionTests
{
    [Fact]
    public void Settings_RoundTripsThroughJson()
    {
        string path = Path.Combine(Path.GetTempPath(), "dmom-settings-" + Guid.NewGuid().ToString("N"), "settings.json");
        try
        {
            var store = new JsonSettingsStore(path);
            var settings = new AppSettings
            {
                TorExecutablePath = @"C:\tor\tor.exe",
                CaddyExecutablePath = @"C:\caddy\caddy.exe",
                IdentityDirectory = @"D:\DmOM-Keys\abc.onion",
                WebPort = 18081,
                ControlPort = 19052,
                BootstrapTimeoutSeconds = 120
            };
            store.Save(settings);

            var loaded = store.Load();
            Assert.Equal(settings.TorExecutablePath, loaded.TorExecutablePath);
            Assert.Equal(18081, loaded.WebPort);
            Assert.Equal(19052, loaded.ControlPort);
            Assert.Equal(120, loaded.BootstrapTimeoutSeconds);
            Assert.True(File.Exists(path));
        }
        finally
        {
            string? dir = Path.GetDirectoryName(path);
            if (dir is not null && Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Settings_RejectsSameWebAndControlPort()
    {
        string path = Path.Combine(Path.GetTempPath(), "dmom-settings-" + Guid.NewGuid().ToString("N"), "settings.json");
        try
        {
            var store = new JsonSettingsStore(path);
            var settings = new AppSettings { WebPort = 18080, ControlPort = 18080 };
            Assert.Throws<ConfigurationException>(() => store.Save(settings));
        }
        finally
        {
            string? dir = Path.GetDirectoryName(path);
            if (dir is not null && Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Redactor_MasksKeyMaterial()
    {
        string hex = new string('a', 64);
        string redacted = SecretRedactor.Redact("key " + hex);
        Assert.DoesNotContain(hex, redacted);
        Assert.Contains("[redacted", redacted);

        string redacted2 = SecretRedactor.Redact("secret: abcdef123456");
        Assert.DoesNotContain("abcdef123456", redacted2);
    }

    [Fact]
    public void Redactor_KeepsOrdinaryText()
    {
        const string text = "Tor bootstrap 100% done";
        Assert.Equal(text, SecretRedactor.Redact(text));
    }

    [Fact]
    public void Redactor_KeepsPublicOnionAddress()
    {
        const string address = "dmdhwbqvuhydaj72snewozrlq3gl7mgj2yo7ebv5ig7y26smckdqh6qd.onion";
        string redacted = SecretRedactor.Redact("身份验证通过: " + address);
        Assert.Contains(address, redacted);
        Assert.DoesNotContain("[redacted", redacted);
    }

    [Fact]
    public void PathGuard_DetectsTraversal()
    {
        string root = Path.Combine(Path.GetTempPath(), "dmom-root");
        Directory.CreateDirectory(root);
        try
        {
            Assert.True(PathGuard.IsUnder(root, Path.Combine(root, "child")));
            Assert.False(PathGuard.IsUnder(root, Path.Combine(root, "..", "escape")));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void LogSink_RedactsBeforePersisting()
    {
        string dir = Path.Combine(Path.GetTempPath(), "dmom-log-" + Guid.NewGuid().ToString("N"));
        try
        {
            var logger = new Infrastructure.Logging.JsonFileLogger(dir);
            string secretish = new string('f', 64);
            logger.Info("test", "value=" + secretish);

            string content = File.ReadAllText(logger.CurrentLogFile);
            Assert.DoesNotContain(secretish, content);
            Assert.Single(logger.Recent);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }
}
