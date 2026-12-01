using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace DigisensusRecorder.App;

public static class UserActivity
{
    private static long lastInput = Environment.TickCount64;
    private static bool watching;

    public static TimeSpan Idle => TimeSpan.FromMilliseconds(Environment.TickCount64 - Interlocked.Read(ref lastInput));

    public static void Watch()
    {
        if (watching) return;
        watching = true;
        Notice(InputElement.PointerMovedEvent);
        Notice(InputElement.PointerPressedEvent);
        Notice(InputElement.PointerWheelChangedEvent);
        Notice(InputElement.KeyDownEvent);
    }

    private static void Notice<TEventArgs>(RoutedEvent<TEventArgs> input) where TEventArgs : RoutedEventArgs =>
        input.AddClassHandler<TopLevel>((_, _) => Interlocked.Exchange(ref lastInput, Environment.TickCount64),
            RoutingStrategies.Tunnel, handledEventsToo: true);
}
