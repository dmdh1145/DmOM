using DmOM.Core.Models;
using DmOM.Core.Tor;
using DmOM.Core.Web;
using Xunit;

namespace DmOM.Tests;

public sealed class ConfigBuilderTests
{
    [Fact]
    public void Caddyfile_ReverseProxiesWhenTargetConfigured()
    {
        string caddyfile = CaddyfileBuilder.Build(new CaddyConfigOptions
        {
            ListenPort = 18080,
            SiteRoot = @"I:\DmOM\work\site",
            ProxyTarget = "127.0.0.1:3111"
        });

        Assert.Contains("reverse_proxy 127.0.0.1:3111", caddyfile);
        Assert.DoesNotContain("file_server", caddyfile);
    }

    [Fact]
    public void Torrc_BindsControlPortToLoopbackWithCookieAuth()
    {
        string torrc = TorrcBuilder.Build(new TorConfigOptions
        {
            DataDirectory = @"D:\DmOM\work\tor-data",
            HiddenServiceDirectory = @"D:\DmOM-Keys\dmdh.onion",
            ControlPort = 19051,
            LocalWebPort = 18080,
            HiddenServiceVirtualPort = 80,
            CookieAuthFilePath = @"D:\DmOM\work\tor-data\control_auth_cookie"
        });

        Assert.Contains("ControlPort 127.0.0.1:19051", torrc);
        Assert.Contains("CookieAuthentication 1", torrc);
        Assert.Contains("SocksPort 0", torrc);
        Assert.Contains("Log notice stdout", torrc);
        Assert.Contains("HiddenServiceVersion 3", torrc);
        Assert.Contains("HiddenServicePort 80 127.0.0.1:18080", torrc);
        // Native paths are emitted unquoted: Tor treats backslash as an escape inside quotes.
        Assert.Contains(@"CookieAuthFile D:\DmOM\work\tor-data\control_auth_cookie", torrc);
        Assert.Contains(@"HiddenServiceDir D:\DmOM-Keys\dmdh.onion", torrc);
        Assert.DoesNotContain("\"D:", torrc);
        Assert.DoesNotContain("0.0.0.0", torrc);
        Assert.DoesNotContain("ControlPort 19051", torrc);
    }


    [Fact]
    public void Torrc_QuotesPathsWithSpacesUsingForwardSlashes()
    {
        string quoted = TorrcBuilder.FormatPath(@"C:\Users\Some User\DmOM\work");
        Assert.Equal("\"C:/Users/Some User/DmOM/work\"", quoted);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(65536)]
    [InlineData(-1)]
    public void Torrc_RejectsInvalidPorts(int port)
    {
        Assert.Throws<ConfigurationException>(() => TorrcBuilder.Build(new TorConfigOptions
        {
            DataDirectory = "x",
            HiddenServiceDirectory = "y",
            ControlPort = port,
            LocalWebPort = 18080
        }));
    }


    [Fact]
    public void Torrc_RejectsQuotesInPaths()
    {
        Assert.Throws<ConfigurationException>(() => TorrcBuilder.Build(new TorConfigOptions
        {
            DataDirectory = "C:\\bad\"path",
            HiddenServiceDirectory = "y",
            ControlPort = 19051,
            LocalWebPort = 18080
        }));
    }


    [Fact]
    public void Caddyfile_BindsLoopbackAndDisablesAdmin()
    {
        string caddyfile = CaddyfileBuilder.Build(new CaddyConfigOptions
        {
            ListenPort = 18080,
            SiteRoot = @"D:\site",
            AccessLogPath = @"D:\DmOM\logs\caddy-access.log"
        });

        Assert.Contains(":18080 {", caddyfile);
        Assert.Contains("bind 127.0.0.1", caddyfile);
        Assert.Contains("admin off", caddyfile);
        Assert.Contains("auto_https off", caddyfile);
        Assert.Contains("persist_config off", caddyfile);
        Assert.Contains("file_server", caddyfile);
        Assert.Contains("D:/site", caddyfile);
        Assert.DoesNotContain("0.0.0.0", caddyfile);
    }


    [Fact]
    public void Caddyfile_RejectsPathWithQuote()
    {
        Assert.Throws<ConfigurationException>(() => CaddyfileBuilder.Build(new CaddyConfigOptions
        {
            ListenPort = 18080,
            SiteRoot = "C:\\bad\"dir"
        }));
    }
}
