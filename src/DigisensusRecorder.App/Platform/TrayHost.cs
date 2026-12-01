using System.Net.Sockets;
using Tmds.DBus.Protocol;

namespace DigisensusRecorder.App;

public sealed class TrayHost : IDisposable
{
    private const string Watcher = "org.kde.StatusNotifierWatcher";
    private const string WatcherPath = "/StatusNotifierWatcher";
    private const string Bus = "org.freedesktop.DBus";
    private const string BusPath = "/org/freedesktop/DBus";
    private const string Properties = "org.freedesktop.DBus.Properties";
    private const string HostIsRegistered = "IsStatusNotifierHostRegistered";
    private static readonly string[] NoWatcher = ["org.freedesktop.DBus.Error.ServiceUnknown", "org.freedesktop.DBus.Error.NameHasNoOwner"];

    private DBusConnection? bus;
    private volatile bool isAvailable;
    private volatile bool disposed;

    public event Action? Changed;

    public bool IsAvailable => isAvailable;

    public async Task WatchAsync()
    {
        if (DBusAddress.Session is not { Length: > 0 } address) return;
        try
        {
            var connection = new DBusConnection(address);
            bus = connection;
            await connection.ConnectAsync();
            await connection.WatchSignalAsync(null, WatcherPath, Watcher, "StatusNotifierHostRegistered", AskAgain, ObserverFlags.None, false, null);
            await connection.WatchSignalAsync(null, WatcherPath, Watcher, "StatusNotifierHostUnregistered", AskAgain, ObserverFlags.None, false, null);
            await connection.AddMatchAsync(WatcherOwnerChanged, AskAgain, false, ObserverFlags.None, null);
            await AskAsync(connection);
        }
        catch (Exception error) when (IsBusFailure(error))
        {
            Show(false);
        }
    }

    public void Dispose()
    {
        disposed = true;
        bus?.Dispose();
    }

    private static MatchRule WatcherOwnerChanged => new()
    {
        Type = MessageType.Signal,
        Sender = Bus,
        Path = BusPath,
        Interface = Bus,
        Member = "NameOwnerChanged",
        Arg0 = Watcher,
    };

    private static bool IsBusFailure(Exception error) =>
        error is DBusExceptionBase or IOException or SocketException or ObjectDisposedException or InvalidOperationException;

    private void AskAgain(Notification signal)
    {
        if (!disposed && bus is { } connection) _ = AskQuietlyAsync(connection);
    }

    private async Task AskQuietlyAsync(DBusConnection connection)
    {
        try
        {
            await AskAsync(connection);
        }
        catch (Exception error) when (IsBusFailure(error))
        {
            Show(false);
        }
    }

    private async Task AskAsync(DBusConnection connection)
    {
        try
        {
            Show(await connection.CallMethodAsync(Question(connection), static (message, _) => message.GetBodyReader().ReadVariantValue().GetBool(), null));
        }
        catch (DBusErrorReplyException refused)
        {
            Show(!NoWatcher.Contains(refused.ErrorName));
        }
    }

    private static MessageBuffer Question(DBusConnection connection)
    {
        using var writer = connection.GetMessageWriter();
        writer.WriteMethodCallHeader(Watcher, WatcherPath, Properties, "Get", "ss", MessageFlags.NoAutoStart);
        writer.WriteString(Watcher);
        writer.WriteString(HostIsRegistered);
        return writer.CreateMessage();
    }

    private void Show(bool available)
    {
        if (available == isAvailable) return;
        isAvailable = available;
        Changed?.Invoke();
    }
}
