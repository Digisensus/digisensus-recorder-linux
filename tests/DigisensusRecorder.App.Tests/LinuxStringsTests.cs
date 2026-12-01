using System.Text.Json;
using System.Text.RegularExpressions;
using DigisensusRecorder.Core;
using DigisensusRecorder.Localize;

namespace DigisensusRecorder.App.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ActiveLanguageCollection
{
    public const string Name = "Active language";
}

[Collection(ActiveLanguageCollection.Name)]
public sealed partial class LinuxStringsTests : IDisposable
{
    private const string English = "en";
    private static readonly string[] Translated = [.. AppLanguage.Codes.Where(code => code != English)];
    private static readonly string[] BuildFolders = ["bin", "obj"];
    private static readonly string[] SharedSets = ["Strings", "WindowsStrings"];
    private static readonly string[] SharedProjects = ["DigisensusRecorder.Core", "DigisensusRecorder.Cli", "DigisensusRecorder.Audio"];
    private static readonly string Repository = RepositoryFolder();
    private static readonly string Shared = Path.Combine(Repository, "shared", "src");
    private static readonly string LinuxFolder = Path.Combine(Repository, "src", "DigisensusRecorder.App", "Language", LinuxStrings.Set);

    [GeneratedRegex(@"\{([0-9]+)[^{}]*\}")]
    private static partial Regex FormatItem();

    [GeneratedRegex(@"%(?:[0-9]+\$)?(?:\.[0-9]+)?(?:ll|l|h)?[@dDuUxXfFeEgGsScC]")]
    private static partial Regex PrintfItem();

    [GeneratedRegex(@"\[[^\]]*\]\(([^)]*)\)")]
    private static partial Regex Link();

    public void Dispose()
    {
        L.UsePlatformStrings(null);
        L.Use(English);
    }

    [Fact]
    public void EveryLanguageHasItsLinuxStrings()
    {
        Assert.All(AppLanguage.Codes, code =>
        {
            Assert.True(File.Exists(LinuxFile(code)), $"{code}: no file");
            using var built = LinuxStrings.In(code);
            Assert.True(built is not null, $"{code}: not built into the app");
        });
        var files = Directory.EnumerateFiles(LinuxFolder, "*.json").Select(Path.GetFileNameWithoutExtension).Order(StringComparer.Ordinal);
        Assert.Equal(AppLanguage.Codes.Order(StringComparer.Ordinal), files);
    }

    [Fact]
    public void EveryLinuxStringIsTranslatedIntoEveryLanguage()
    {
        var keys = Translated.SelectMany(code => Linux(code).Keys).ToHashSet(StringComparer.Ordinal);
        Assert.NotEmpty(keys);
        var missing = Translated.SelectMany(code => keys.Where(key => !Linux(code).ContainsKey(key)).Select(key => $"{code}: {key}")).ToList();
        Assert.True(missing.Count == 0, $"{missing.Count} missing, e.g. {string.Join("; ", missing.Take(5))}");
        var empty = AppLanguage.Codes.SelectMany(code => Linux(code).Where(entry => Texts(entry.Value).Any(string.IsNullOrWhiteSpace))
            .Select(entry => $"{code}: {entry.Key}")).ToList();
        Assert.True(empty.Count == 0, string.Join("; ", empty.Take(5)));
    }

    [Fact]
    public void EnglishHoldsOnlyTheSharedTextsThatLinuxWordsDifferently()
    {
        var english = Linux(English);
        var translated = Linux("lt");
        Assert.NotEmpty(english);
        Assert.All(english, entry =>
        {
            Assert.True(translated.ContainsKey(entry.Key), $"not translated: {entry.Key}");
            Assert.True(SharedStrings("lt").ContainsKey(entry.Key), $"not a shared text: {entry.Key}");
            Assert.DoesNotContain(entry.Key, Texts(entry.Value));
        });
    }

    [Fact]
    public void EveryLinuxStringStandsForATextTheCodeUses()
    {
        var used = UsedTexts([Path.Combine(Repository, "src"), .. SharedProjects.Select(project => Path.Combine(Shared, project))]);
        Assert.True(used.Count > 400);
        var unused = AppLanguage.Codes.SelectMany(code => Linux(code).Keys.Where(key => !used.Contains(key)).Select(key => $"{code}: {key}")).ToList();
        Assert.True(unused.Count == 0, $"{unused.Count} not used, e.g. {string.Join("; ", unused.Take(5))}");
    }

    [Fact]
    public void EveryTextOfTheLinuxAppIsTranslatedIntoEveryLanguage()
    {
        var used = UsedTexts([Path.Combine(Repository, "src")]);
        Assert.True(used.Count > 300);
        var missing = Translated.SelectMany(code =>
        {
            var shared = SharedStrings(code);
            var linux = Linux(code);
            return used.Where(text => !shared.ContainsKey(text) && !linux.ContainsKey(text)).Select(text => $"{code}: {text}");
        }).ToList();
        Assert.True(missing.Count == 0, $"{missing.Count} missing, e.g. {string.Join("; ", missing.Take(5))}");
    }

    [Fact]
    public void PlaceholdersAreTheOnesOfTheSourceText()
    {
        var mismatched = AppLanguage.Codes.SelectMany(code => Linux(code).SelectMany(entry => Texts(entry.Value)
            .Where(text => !Placeholders(text).SequenceEqual(Placeholders(entry.Key)))
            .Select(text => $"{code}: {entry.Key} → {text}"))).ToList();
        Assert.True(mismatched.Count == 0, string.Join("; ", mismatched.Take(5)));
    }

    [Fact]
    public void PluralFormsAreTheOnesTheSharedStringHas()
    {
        var mismatched = Translated.SelectMany(code =>
        {
            var shared = SharedStrings(code);
            return Linux(code).Where(entry => shared.TryGetValue(entry.Key, out var known) && !Forms(known).SequenceEqual(Forms(entry.Value)))
                .Select(entry => $"{code}: {entry.Key}");
        }).ToList();
        Assert.True(mismatched.Count == 0, string.Join("; ", mismatched.Take(5)));
    }

    [Theory]
    [InlineData("{0} of {1}", new[] { "{0}", "{1}" })]
    [InlineData("{1} из {0:N1}", new[] { "{0}", "{1}" })]
    [InlineData("{{braces}} stay", new string[0])]
    [InlineData("%@ of %lld, 100% sure", new[] { "%@", "%lld" })]
    [InlineData("%2$@ of %1$d", new[] { "%1$d", "%2$@" })]
    [InlineData("I accept the [Terms]({0}) and the [Policy]({1}).", new[] { "({0})", "({1})", "{0}", "{1}" })]
    [InlineData("Sutinku su [sąlygomis]({1})", new[] { "({1})", "{1}" })]
    public void PlaceholdersAreRecognised(string text, string[] expected) => Assert.Equal(expected, Placeholders(text));

    [Fact]
    public void TheLinuxWordingIsShownAndEverythingElseStaysAsItWas()
    {
        var replaced = Linux(English).First(entry => entry.Value.ValueKind == JsonValueKind.String);
        var shared = AppLanguage.Codes.ToDictionary(code => code, code => Spoken(code, replaced.Key, "Stop"));
        Assert.Equal((replaced.Key, "Stop"), shared[English]);

        L.UsePlatformStrings(LinuxStrings.In);

        Assert.All(AppLanguage.Codes, code =>
        {
            var (reworded, kept) = Spoken(code, replaced.Key, "Stop");
            Assert.Equal(Linux(code)[replaced.Key].GetString(), reworded);
            Assert.Equal(shared[code].Kept, kept);
        });
        L.Use("fi-FI");
        Assert.Equal(replaced.Value.GetString(), L.T(replaced.Key));
    }

    private static (string Reworded, string Kept) Spoken(string code, string reworded, string kept)
    {
        L.Use(code);
        return (L.T(reworded), L.T(kept));
    }

    private static string[] Placeholders(string text)
    {
        var plain = text.Replace("{{", "").Replace("}}", "").Replace("%%", "");
        return
        [
            .. FormatItem().Matches(plain).Select(match => $"{{{match.Groups[1].Value}}}")
                .Concat(PrintfItem().Matches(plain).Select(match => match.Value))
                .Concat(Link().Matches(plain).Select(match => $"({match.Groups[1].Value})"))
                .Order(StringComparer.Ordinal),
        ];
    }

    private static IEnumerable<string> Texts(JsonElement written) => written.ValueKind switch
    {
        JsonValueKind.String => [written.GetString() ?? ""],
        JsonValueKind.Object => written.EnumerateObject().SelectMany(form => Texts(form.Value)),
        _ => [""],
    };

    private static string[] Forms(JsonElement written) => written.ValueKind == JsonValueKind.Object
        ? [.. written.EnumerateObject().SelectMany(form => Forms(form.Value).Select(inner => $"{form.Name}.{inner}").DefaultIfEmpty(form.Name))
            .Order(StringComparer.Ordinal)]
        : [];

    private static string LinuxFile(string code) => Path.Combine(LinuxFolder, $"{code}.json");

    private static Dictionary<string, JsonElement> Linux(string code) => Read(LinuxFile(code));

    private static Dictionary<string, JsonElement> SharedStrings(string code)
    {
        var strings = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var set in SharedSets)
        {
            foreach (var entry in Read(Path.Combine(Shared, "DigisensusRecorder.Core", "Language", set, $"{code}.json"))) strings[entry.Key] = entry.Value;
        }
        return strings;
    }

    private static Dictionary<string, JsonElement> Read(string file)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(file));
        return document.RootElement.EnumerateObject().ToDictionary(entry => entry.Name, entry => entry.Value.Clone(), StringComparer.Ordinal);
    }

    private static HashSet<string> UsedTexts(IEnumerable<string> folders)
    {
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in folders.SelectMany(folder => Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)))
        {
            if (Path.GetRelativePath(Repository, file).Split(Path.DirectorySeparatorChar).Any(BuildFolders.Contains)) continue;
            var found = Path.GetExtension(file).ToLowerInvariant() switch
            {
                ".cs" => SourceStrings.InCSharp(File.ReadAllText(file), file),
                ".axaml" or ".xaml" => SourceStrings.InXaml(File.ReadAllText(file), file),
                _ => [],
            };
            used.UnionWith(found.Select(use => use.Text).OfType<string>());
        }
        return used;
    }

    private static string RepositoryFolder()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "DigisensusRecorder.slnx"))) folder = Path.GetDirectoryName(folder)!;
        return folder;
    }
}
