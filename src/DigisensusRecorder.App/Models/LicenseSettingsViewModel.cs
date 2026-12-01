using System.Windows.Input;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public sealed record LicensedPackage(string Name, string Version, string Use, string License, string File, string Link)
{
    public string VersionSuffix => " " + Version;
}

public sealed class LicenseSettingsViewModel
{
    public const string AppNotice = "DigisensusRecorder-NOTICE.txt";

    private const string SourceCode = "https://github.com/Digisensus/digisensus-recorder";

    private readonly ILinkOpener links;

    public LicenseSettingsViewModel(AppVersion appVersion, ILinkOpener links)
    {
        this.links = links;
        VersionSuffix = " " + appVersion.Version;
        ViewAppLicense = new Command(() => Open(AppNotice, SourceCode));
        OpenDigisensus = new Command(() => links.Open("https://digisensus.com"));
        OpenSourceCode = new Command(() => links.Open(SourceCode));
    }

    public string VersionSuffix { get; }

    public ICommand ViewAppLicense { get; }

    public ICommand OpenDigisensus { get; }

    public ICommand OpenSourceCode { get; }

    public IReadOnlyList<LicensedPackage> Packages { get; } =
    [
        new("Concentus", "2.2.3", L.T("Audio compression for recordings"), "BSD", "Concentus-2.2.3.txt",
            "https://github.com/lostromb/concentus"),
        new("SQLite", "3.53.4", L.T("Recording library, transcripts and search"), "Public domain", "SQLite-3.53.4.txt",
            "https://sqlite.org/copyright.html"),
        new("Microsoft.Data.Sqlite", "11.0.0", L.T("Recording library, transcripts and search"), "MIT", "Microsoft.Data.Sqlite-11.0.0.txt",
            "https://github.com/dotnet/efcore"),
        new("SQLitePCLRaw", "3.0.5", L.T("Recording library, transcripts and search"), "Apache-2.0", "SQLitePCLRaw-3.0.5.txt",
            "https://github.com/ericsink/SQLitePCL.raw"),
        new(".NET", Environment.Version.ToString(2), L.T("Runs the app and draws its windows"), "MIT", "dotnet.txt",
            "https://github.com/dotnet/runtime"),
        new("Avalonia", "12.2.0", L.T("Runs the app and draws its windows"), "MIT", "Avalonia-12.2.0.txt",
            "https://github.com/AvaloniaUI/Avalonia"),
        new("SkiaSharp", "3.119.4", L.T("Runs the app and draws its windows"), "MIT", "SkiaSharp-3.119.4.txt",
            "https://github.com/mono/SkiaSharp"),
        new("HarfBuzzSharp", "8.3.1.3", L.T("Runs the app and draws its windows"), "MIT", "HarfBuzzSharp-8.3.1.3.txt",
            "https://github.com/mono/SkiaSharp"),
        new("Tmds.DBus.Protocol", "0.94.1", L.T("Runs the app and draws its windows"), "MIT", "Tmds.DBus.Protocol-0.94.1.txt",
            "https://github.com/tmds/Tmds.DBus"),
        new("MicroCom", "0.11.7", L.T("Runs the app and draws its windows"), "MIT", "MicroCom-0.11.7.txt",
            "https://github.com/kekekeks/MicroCom"),
        new("ICU", "72.1", L.T("Runs the app and draws its windows"), "Unicode-DFS-2016", "ICU-72.1.txt",
            "https://github.com/microsoft/icu"),
        new("Inter", "3.19", L.T("Runs the app and draws its windows"), "OFL-1.1", "Inter-3.19.txt",
            "https://github.com/rsms/inter"),
        new("Lucide", "0.427.0", L.T("Runs the app and draws its windows"), "ISC", "Lucide-0.427.0.txt",
            "https://github.com/lucide-icons/lucide"),
    ];

    public void View(LicensedPackage package) => Open(package.File, package.Link);

    private void Open(string file, string link)
    {
        var bundled = Path.Combine(AppContext.BaseDirectory, "Licenses", file);
        if (File.Exists(bundled)) links.OpenFile(bundled);
        else links.Open(link);
    }
}
