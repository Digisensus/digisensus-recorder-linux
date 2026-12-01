using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DigisensusRecorder.App;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.Shots;

public static class Stage
{
    private static readonly TimeSpan SettleTime = TimeSpan.FromSeconds(1.5);
    private static readonly TimeSpan Beat = TimeSpan.FromMilliseconds(50);

    public static Window Window(Options options, AppServices services) => options.View switch
    {
        "main" => MainWindow(options, services),
        "theme" => Hosting(new ThemeSheet()),
        var name => Named(name, options, services),
    };

    public static int WholeApp(AppBuilder builder, Options options)
    {
        var taken = false;
        builder.AfterSetup(_ => DispatcherTimer.RunOnce(
            () =>
            {
                if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime lifetime) return;
                if (lifetime.Windows.FirstOrDefault(window => window.IsVisible) is { } window)
                {
                    if (window.SizeToContent == SizeToContent.Manual)
                    {
                        window.Width = options.Width;
                        window.Height = options.Height;
                    }
                    Settle();
                    Save(window, options);
                    taken = true;
                }
                lifetime.Shutdown();
            },
            SettleTime));
        builder.StartWithClassicDesktopLifetime([], ShutdownMode.OnExplicitShutdown);
        if (!taken) Console.Error.WriteLine("The app showed no window.");
        return taken ? 0 : 1;
    }

    public static void RefreshAccount(AppServices services)
    {
        if (!services.Account.IsSignedIn) return;
        var refreshed = services.Account.RefreshAsync();
        while (!refreshed.IsCompleted)
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(Beat);
        }
        if (refreshed.Exception?.InnerException is { } error and not HttpRequestException) throw error;
    }

    public static void Save(Window window, Options options)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(options.Output)!);
        using (var picture = Picture(window, options.Scale)) picture.Save(options.Output, PngBitmapEncoderOptions.Default);
        Console.WriteLine(options.Output);
    }

    public static void Settle()
    {
        var until = DateTime.UtcNow + SettleTime;
        while (DateTime.UtcNow < until)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Thread.Sleep(Beat);
        }
        Dispatcher.UIThread.RunJobs();
    }

    public static void Fetch(AppServices services)
    {
        Task.Run(() => services.Messages.PollAsync()).Wait();
        Task.Run(() => services.Account.LoadTrialOfferAsync()).Wait();
    }

    public static void OpenPrompt(Window window, Options options, AppServices services)
    {
        if (window is not MainWindow main || options.Prompt is not { } page) return;
        services.Library.TrialPrompt = new TrialPrompt();
        Settle();
        var prompt = main.FindControl<TrialPromptView>("TrialPromptCard")?.DataContext as TrialPromptViewModel;
        switch (Enum.Parse<TrialPromptPage>(page, ignoreCase: true))
        {
            case TrialPromptPage.Languages:
                prompt?.ShowLanguages();
                break;
            case TrialPromptPage.SignIn:
                prompt?.ShowSignIn();
                break;
        }
        Settle();
    }

    public static void Act(Window window, Options options)
    {
        if (options.Query is { } query && window is MainWindow { Library.Detail: { } searched })
        {
            searched.Query = query;
            Settle();
        }
        if (options.Position is { } seconds && window.GetVisualDescendants().OfType<PlayerView>().FirstOrDefault() is { DataContext: PlayerModel player })
        {
            player.Seek(seconds);
            Settle();
        }
        foreach (var (x, y) in options.Clicks)
        {
            var point = new Point(x, y);
            window.MouseMove(point);
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            Pause();
        }
        if (options.Clicks.Count > 0) Settle();
    }

    private static void Pause()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Thread.Sleep(Beat);
        Dispatcher.UIThread.RunJobs();
    }

    public static Bitmap Picture(Window window, double scale)
    {
        if (scale == 1 && window.CaptureRenderedFrame() is { } frame) return frame;
        var size = new PixelSize((int)Math.Ceiling(window.ClientSize.Width * scale), (int)Math.Ceiling(window.ClientSize.Height * scale));
        var picture = new RenderTargetBitmap(size, new Vector(96 * scale, 96 * scale));
        picture.Render(window);
        return picture;
    }

    private static Window MainWindow(Options options, AppServices services)
    {
        var window = new MainWindow(services);
        var calls = window.Library.Rows.OfType<CallRowModel>().ToList();
        if (options.Call is { } number && number >= 1 && number <= calls.Count) window.Library.Choose(calls[number - 1]);
        if (options.Tab is { } tab) window.Library.DetailTab = Enum.Parse<DetailTab>(tab, ignoreCase: true);
        if (options.Settings is { } pane) window.ShowSettings(Enum.Parse<SettingsTab>(pane, ignoreCase: true));
        return window;
    }

    private static Window Named(string name, Options options, AppServices services)
    {
        var type = typeof(RecorderApplication).Assembly.GetType($"DigisensusRecorder.App.{name}")
            ?? throw new ArgumentException($"The app has no class named {name}.");
        var library = new LibraryViewModel(services.Library, services.Recorder, Dispatcher.UIThread);
        var calls = library.Rows.OfType<CallRowModel>().ToList();
        if (calls.Count > 0) library.Choose(calls[Math.Clamp((options.Call ?? 1) - 1, 0, calls.Count - 1)]);
        if (options.Tab is { } tab) library.DetailTab = Enum.Parse<DetailTab>(tab, ignoreCase: true);
        var flow = new OnboardingFlow(services, () => { }, Dispatcher.UIThread) { Step = options.Step };
        if (options.Choice is { } choice) flow.AIChoice = Enum.Parse<AIChoice>(choice, ignoreCase: true);
        var known = new Known(services, library, flow);
        var made = Made(type, known);
        if (made is OnboardingWindow onboarding) onboarding.ShowsTray = options.Tray;
        if (made is MessagesWindow messages) messages.Select(null);
        if (made is Window window) return window;
        if (made is SettingsPage settings) Prepare(settings, options, services);
        if (made is not Control view) throw new ArgumentException($"{name} is not a view.");
        if (options.Context is not null || view.DataContext is null) view.DataContext = known.At(options.Context ?? nameof(Known.Library));
        return Hosting(view);
    }

    private static void Prepare(SettingsPage settings, Options options, AppServices services)
    {
        settings.AgentAccessHost.Content = new AgentAccessView { DataContext = services.Agents };
        if (options.Settings is { } pane) settings.Tab = Enum.Parse<SettingsTab>(pane, ignoreCase: true);
    }

    private static object Made(Type type, Known known)
    {
        foreach (var constructor in type.GetConstructors().OrderByDescending(constructor => constructor.GetParameters().Length))
        {
            var arguments = constructor.GetParameters().Select(parameter => known.Of(parameter.ParameterType)).ToArray();
            if (arguments.All(argument => argument is not null)) return constructor.Invoke(arguments);
        }
        throw new ArgumentException($"{type.Name} needs something this tool cannot give it.");
    }

    private static Window Hosting(Control view)
    {
        var window = new Window
        {
            Content = view,
            Background = Palette.Brush("Canvas"),
            Foreground = Palette.Brush("Ink"),
            FontSize = 13,
        };
        TextDirection.Apply(window);
        return window;
    }

    private sealed record Known(AppServices Services, LibraryViewModel Library, OnboardingFlow Onboarding)
    {
        public object? Of(Type type)
        {
            object?[] offered =
            [
                Services, Library, Library.Detail, Services.Recorder, Services.Permissions, Services.Agents, Services.Library,
                Services.Settings, Services.Account, Services.Language, Services.Messages, Services.Shell, Services.Log,
                Services.Updates, Dispatcher.UIThread, Onboarding,
            ];
            return offered.FirstOrDefault(candidate => candidate is not null && type.IsInstanceOfType(candidate))
                ?? (type == typeof(Action) ? () => { } : null);
        }

        public object? At(string path)
        {
            object? current = this;
            foreach (var name in path.Split('.'))
            {
                if (current is null) return null;
                var property = current.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance)
                    ?? throw new ArgumentException($"{current.GetType().Name} has no {name}.");
                current = property.GetValue(current);
            }
            return current;
        }
    }
}
