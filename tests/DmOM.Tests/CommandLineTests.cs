using DmOM.Core.Processes;
using Xunit;

namespace DmOM.Tests;

public sealed class CommandLineTests
{
    [Fact]
    public void Split_HandlesQuotesAndSpaces()
    {
        IReadOnlyList<string> args = CommandLine.Split("node_modules/next/dist/bin/next start -p 3111 -H 127.0.0.1");
        Assert.Equal(new[] { "node_modules/next/dist/bin/next", "start", "-p", "3111", "-H", "127.0.0.1" }, args);
    }

    [Fact]
    public void Split_KeepsQuotedPathsTogether()
    {
        IReadOnlyList<string> args = CommandLine.Split("\"C:\\Program Files\\node.exe\" \"my script.js\" --flag");
        Assert.Equal(new[] { "C:\\Program Files\\node.exe", "my script.js", "--flag" }, args);
    }

    [Fact]
    public void Split_EmptyInputYieldsNothing()
    {
        Assert.Empty(CommandLine.Split(null));
        Assert.Empty(CommandLine.Split("   "));
    }
}
