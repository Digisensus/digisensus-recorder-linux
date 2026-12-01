using System.Net.Sockets;
using DigisensusRecorder.Core;
using Tmds.DBus.Protocol;

namespace DigisensusRecorder.App;

public sealed class SystemNotifications(INotifier inApp, Action bringForward, Action<Action> onInterface, IAppLog log) : INotifier, IDisposable
{
    private const string Name = "org.freedesktop.Notifications";
    private const string ServicePath = "/org/freedesktop/Notifications";
    private const string Bus = "org.freedesktop.DBus";
    private const string BusPath = "/org/freedesktop/DBus";
    private const string DefaultAction = "default";
    private const string ActionsCapability = "actions";
    private const string MarkupCapability = "body-markup";
    private const int ServerChoosesHowLong = -1;
    private const int MostRemembered = 32;
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(3);

    private readonly Lock gate = new();
    private readonly Dictionary<uint, Action> whenClicked = [];
    private DBusConnection? bus;
    private volatile IReadOnlyList<string>? capabilities;
    private volatile bool disposed;

    public bool AreOn => capabilities is not null;

    public static string AsMarkup(string text) =>
        text.Replace("&", "&amp;", StringComparison.Ordinal).Replace("<", "&lt;", StringComparison.Ordinal).Replace(">", "&gt;", StringComparison.Ordinal);

    public async Task WatchAsync()
    {
        if (DBusAddress.Session is not { Length: > 0 } address)
        {
            log.Write("notifications: shown in the app, there is no session bus");
            return;
        }
        var connection = new DBusConnection(address);
        bus = connection;
        try
        {
            await connection.ConnectAsync().AsTask().WaitAsync(Patience);
            await connection.WatchSignalAsync(null, ServicePath, Name, "ActionInvoked", ReadAction, Clicked, ObserverFlags.None, false, null);
            await connection.WatchSignalAsync(null, ServicePath, Name, "NotificationClosed", ReadClosed, Closed, ObserverFlags.None, false, null);
            await connection.AddMatchAsync(ServiceOwnerChanged, AskAgain, false, ObserverFlags.None, null);
            await AskAsync(connection);
        }
        catch (Exception error) when (IsBusFailure(error))
        {
            SwitchOff(error);
        }
    }

    public void Notify(string title, string body, Action? opened = null)
    {
        if (capabilities is { } able && bus is { } connection && !disposed) _ = SendAsync(connection, able, title, body, opened);
        else inApp.Notify(title, body, opened);
    }

    public void Dispose()
    {
        disposed = true;
        capabilities = null;
        bus?.Dispose();
    }

    private static MatchRule ServiceOwnerChanged => new()
    {
        Type = MessageType.Signal,
        Sender = Bus,
        Path = BusPath,
        Interface = Bus,
        Member = "NameOwnerChanged",
        Arg0 = Name,
    };

    private static bool IsBusFailure(Exception error) =>
        error is DBusExceptionBase or IOException or SocketException or ObjectDisposedException or InvalidOperationException or TimeoutException;

    private static (uint Id, string Action) ReadAction(Message message, object? state)
    {
        var reader = message.GetBodyReader();
        return (reader.ReadUInt32(), reader.ReadString());
    }

    private static uint ReadClosed(Message message, object? state) => message.GetBodyReader().ReadUInt32();

    private async Task SendAsync(DBusConnection connection, IReadOnlyList<string> able, string title, string body, Action? opened)
    {
        try
        {
            var id = await connection.CallMethodAsync(Request(connection, able, title, body), static (message, _) => message.GetBodyReader().ReadUInt32(), null)
                .WaitAsync(Patience);
            Remember(id, opened ?? bringForward);
        }
        catch (Exception error) when (IsBusFailure(error))
        {
            SwitchOff(error);
            inApp.Notify(title, body, opened);
        }
    }

    private void Remember(uint id, Action clicked)
    {
        lock (gate)
        {
            if (whenClicked.Count >= MostRemembered) whenClicked.Remove(whenClicked.Keys.Min());
            whenClicked[id] = clicked;
        }
    }

    private void Clicked(Notification<(uint Id, string Action)> signal)
    {
        if (disposed || !signal.HasValue) return;
        Action? clicked;
        lock (gate) whenClicked.Remove(signal.Value.Id, out clicked);
        if (clicked is not null) onInterface(clicked);
    }

    private void Closed(Notification<uint> signal)
    {
        if (!signal.HasValue) return;
        lock (gate) whenClicked.Remove(signal.Value);
    }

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
            SwitchOff(error);
        }
    }

    private async Task AskAsync(DBusConnection connection)
    {
        var answered = await connection.CallMethodAsync(CapabilitiesRequest(connection), static (message, _) => message.GetBodyReader().ReadArrayOfString(), null)
            .WaitAsync(Patience);
        if (capabilities is null) log.Write($"notifications: the desktop shows them ({string.Join(", ", answered)})");
        capabilities = answered;
    }

    private void SwitchOff(Exception error)
    {
        if (!disposed) log.Write($"notifications: shown in the app, the desktop does not answer: {Log.Describe(error)}");
        capabilities = null;
        lock (gate) whenClicked.Clear();
    }

    private static MessageBuffer CapabilitiesRequest(DBusConnection connection)
    {
        using var writer = connection.GetMessageWriter();
        writer.WriteMethodCallHeader(Name, ServicePath, Name, "GetCapabilities", null, MessageFlags.None);
        return writer.CreateMessage();
    }

    private static MessageBuffer Request(DBusConnection connection, IReadOnlyList<string> able, string title, string body)
    {
        using var writer = connection.GetMessageWriter();
        writer.WriteMethodCallHeader(Name, ServicePath, Name, "Notify", "susssasa{sv}i", MessageFlags.None);
        writer.WriteString(AppPaths.AppName);
        writer.WriteUInt32(0);
        writer.WriteString(AppPaths.AppId);
        writer.WriteString(title);
        writer.WriteString(able.Contains(MarkupCapability) ? AsMarkup(body) : body);
        writer.WriteArray(able.Contains(ActionsCapability) ? [DefaultAction, L.T("Open")] : Array.Empty<string>());
        writer.WriteDictionary(new Dictionary<string, VariantValue> { ["desktop-entry"] = VariantValue.String(AppPaths.AppId) });
        writer.WriteInt32(ServerChoosesHowLong);
        return writer.CreateMessage();
    }
}
