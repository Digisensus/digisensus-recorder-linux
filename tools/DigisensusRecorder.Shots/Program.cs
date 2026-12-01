using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using DigisensusRecorder.App;
using DigisensusRecorder.Core;
using DigisensusRecorder.Shots;

if (Options.Parse(args) is not { } options)
{
    Console.Error.WriteLine(Options.Usage);
    return 2;
}
if (!StandInHome.IsSafe(options.Home))
{
    Console.Error.WriteLine("--home must be a folder of its own, never the real home folder.");
    return 2;
}

StandInHome.Use(options.Home, options.Server);
if (StandInHome.PathsOutside(options.Home) is { Count: > 0 } outside)
{
    Console.Error.WriteLine($"Nothing was done: the app would use folders outside --home: {string.Join(", ", outside)}");
    return 2;
}
if (options.Demo is { } demo) StandInHome.CopyDemo(demo);
var settings = new JsonFileSettingsStore(AppPaths.Settings);
var machine = new LinuxMachine();
new AppLanguageSettings(settings, machine).Apply(options.Language);

var builder = AppBuilder.Configure<RecorderApplication>()
    .UseSkia()
    .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
    .WithInterFont()
    .AfterSetup(_ => Application.Current!.RequestedThemeVariant = options.Dark ? ThemeVariant.Dark : ThemeVariant.Light);
if (options.View == "app")
{
    if (options.OnboardingIsDue) settings.Remove(OnboardingFlow.DoneKey);
    else settings.Set(OnboardingFlow.DoneKey, true);
    return Stage.WholeApp(builder, options);
}
builder.SetupWithoutStarting();

using var services = new AppServices(Dispatcher.UIThread, settings, machine, new AppLanguageSettings(settings, machine));
services.Library.SyncFolderAsync().Wait();
Stage.RefreshAccount(services);
if (options.HasServer) Stage.Fetch(services);
var window = Stage.Window(options, services);
if (window.SizeToContent == SizeToContent.Manual)
{
    window.Width = options.Width;
    window.Height = options.Height;
}
window.Show();
Stage.Settle();
Stage.OpenPrompt(window, options, services);
Stage.Act(window, options);
Stage.Save(window, options);
window.Close();
Stage.Settle();
return 0;
