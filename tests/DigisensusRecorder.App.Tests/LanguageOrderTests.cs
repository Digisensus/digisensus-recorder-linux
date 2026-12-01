using DigisensusRecorder.Core;

namespace DigisensusRecorder.App.Tests;

public class LanguageOrderTests
{
    [Fact]
    public void LanguageNamesAreSortedAsADictionaryWouldNotByCodePoint()
    {
        var names = AppLanguage.ByNativeName.Select(AppLanguage.NativeName).ToList();

        Assert.Equal(["Bahasa Indonesia", "Čeština", "Dansk", "Deutsch", "English", "Español", "Français"], names.Take(7));
        Assert.True(names.IndexOf("Türkçe") < names.IndexOf("Русский"));
    }
}
