namespace DigisensusRecorder.App.Tests;

public class LinuxMachineTests
{
    [Fact]
    public void TheDistributionIsItsNameAndVersion()
    {
        string[] ubuntu = ["PRETTY_NAME=\"Ubuntu 24.04.1 LTS\"", "NAME=\"Ubuntu\"", "VERSION_ID=\"24.04\"", "ID=ubuntu"];
        string[] rolling = ["NAME=\"Arch Linux\"", "ID=arch"];
        string[] onlyPretty = ["PRETTY_NAME=\"Some Linux\""];

        Assert.Equal("Ubuntu 24.04", LinuxMachine.DistributionName(ubuntu));
        Assert.Equal("Arch Linux", LinuxMachine.DistributionName(rolling));
        Assert.Equal("Some Linux", LinuxMachine.DistributionName(onlyPretty));
        Assert.Null(LinuxMachine.DistributionName([]));
    }

    [Fact]
    public void TheProcessorIsTheFirstModelName()
    {
        string[] intel = ["processor\t: 0", "model name\t: Intel(R) Core(TM) i7-1165G7 CPU @ 2.80GHz", "processor\t: 1", "model name\t: Other"];
        string[] arm = ["processor\t: 0", "BogoMIPS\t: 48.00", "Hardware\t: BCM2835"];

        Assert.Equal("Intel(R) Core(TM) i7-1165G7 CPU @ 2.80GHz", LinuxMachine.Processor(intel));
        Assert.Equal("BCM2835", LinuxMachine.Processor(arm));
        Assert.Null(LinuxMachine.Processor(["processor\t: 0"]));
    }

    [Fact]
    public void LocalesBecomeLanguageTags()
    {
        Assert.Equal("lt-LT", LinuxMachine.LanguageTag("lt_LT.UTF-8"));
        Assert.Equal("sr-RS", LinuxMachine.LanguageTag("sr_RS@latin"));
        Assert.Equal("de", LinuxMachine.LanguageTag("de"));
        Assert.Null(LinuxMachine.LanguageTag("C.UTF-8"));
        Assert.Null(LinuxMachine.LanguageTag("POSIX"));
    }

    [Fact]
    public void TheLanguageListComesBeforeTheLocale()
    {
        var variables = new Dictionary<string, string> { ["LANGUAGE"] = "lt:en_GB", ["LANG"] = "de_DE.UTF-8" };

        var languages = LinuxMachine.Languages(variables.GetValueOrDefault);

        Assert.Equal(["lt", "en-GB", "de-DE"], languages.Skip(languages.Count - 3));
    }
}
