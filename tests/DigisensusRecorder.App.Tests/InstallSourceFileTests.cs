using DigisensusRecorder.Core;

namespace DigisensusRecorder.App.Tests;

public sealed class InstallSourceFileTests : IDisposable
{
    private readonly TemporaryFolder folder = new();

    public void Dispose() => folder.Dispose();

    private string Distribution() =>
        InstallSource.Distribution(LinuxAppInfo.LinuxDirect, "linux", LinuxAppInfo.WrittenSource(folder.Path));

    [Fact]
    public void ACopyWithoutTheFileIsADirectOne() => Assert.Equal("linux-direct", Distribution());

    [Theory]
    [InlineData("aur\n", "linux-aur")]
    [InlineData("nix", "linux-nix")]
    [InlineData("AUR\nsecond line\n", "linux-aur")]
    [InlineData("", "linux-direct")]
    [InlineData("not a name\n", "linux-direct")]
    public void ThePackageThatInstalledTheAppNamesItself(string written, string expected)
    {
        File.WriteAllText(folder.File(LinuxAppInfo.SourceFile), written);
        Assert.Equal(expected, Distribution());
    }
}
