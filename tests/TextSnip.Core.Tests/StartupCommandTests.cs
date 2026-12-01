using TextSnip.Core;

namespace TextSnip.Core.Tests;

public class StartupCommandTests
{
    [Fact]
    public void Build_quotes_the_path_so_spaces_do_not_break_it()
    {
        var command = StartupCommand.Build(@"C:\Program Files\TextSnip\TextSnip.exe");

        Assert.Equal("\"C:\\Program Files\\TextSnip\\TextSnip.exe\" --startup", command);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Build_rejects_an_empty_path(string? path)
    {
        Assert.ThrowsAny<ArgumentException>(() => StartupCommand.Build(path!));
    }

    [Theory]
    [InlineData("--startup", true)]
    [InlineData("--STARTUP", true)]
    [InlineData("--other", false)]
    public void IsStartupLaunch_detects_the_startup_argument(string argument, bool expected)
    {
        Assert.Equal(expected, StartupCommand.IsStartupLaunch(new[] { argument }));
    }

    [Fact]
    public void IsStartupLaunch_is_false_without_arguments()
    {
        Assert.False(StartupCommand.IsStartupLaunch(Array.Empty<string>()));
    }
}
