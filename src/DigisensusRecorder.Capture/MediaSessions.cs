using System.Net.Sockets;
using Tmds.DBus.Protocol;

namespace DigisensusRecorder.Capture;

internal static class MediaSessions
{
    private const string Players = "org.mpris.MediaPlayer2.";
    private const string PlayerPath = "/org/mpris/MediaPlayer2";
    private const string Player = "org.mpris.MediaPlayer2.Player";
    private const string Properties = "org.freedesktop.DBus.Properties";
    private const string Bus = "org.freedesktop.DBus";
    private const string BusPath = "/org/freedesktop/DBus";
    private const string Title = "xesam:title";

    private static readonly Lock Gate = new();
    private static DBusConnection? shared;

    public static IReadOnlyList<string> Titles(Func<uint, bool> isOwner, TimeSpan patience)
    {
        if (DBusAddress.Session is not { Length: > 0 } address) return [];
        var connection = Connection(address);
        try
        {
            return Task.Run(() => TitlesAsync(connection, isOwner)).WaitAsync(patience).GetAwaiter().GetResult();
        }
        catch (Exception error) when (IsBusFailure(error))
        {
            Forget(connection);
            return [];
        }
    }

    private static bool IsBusFailure(Exception error) =>
        error is DBusExceptionBase or IOException or SocketException or ObjectDisposedException or InvalidOperationException or TimeoutException;

    private static DBusConnection Connection(string address)
    {
        lock (Gate) return shared ??= new DBusConnection(new DBusConnectionOptions(address) { AutoConnect = true });
    }

    private static void Forget(DBusConnection connection)
    {
        lock (Gate)
        {
            if (shared == connection) shared = null;
        }
        connection.Dispose();
    }

    private static async Task<IReadOnlyList<string>> TitlesAsync(DBusConnection connection, Func<uint, bool> isOwner)
    {
        var titles = new List<string>();
        foreach (var name in await connection.ListServicesAsync())
        {
            if (!name.StartsWith(Players, StringComparison.Ordinal)) continue;
            try
            {
                var owner = await connection.CallMethodAsync(OwnerRequest(connection, name), static (message, _) => message.GetBodyReader().ReadUInt32(), null);
                if (!isOwner(owner)) continue;
                if (await connection.CallMethodAsync(MetadataRequest(connection, name), ReadTitle, null) is { Length: > 0 } title) titles.Add(title);
            }
            catch (DBusErrorReplyException)
            {
            }
        }
        return titles;
    }

    private static string? ReadTitle(Message message, object? state)
    {
        var metadata = message.GetBodyReader().ReadVariantValue();
        if (metadata.Type != VariantValueType.Dictionary) return null;
        for (var index = 0; index < metadata.Count; index++)
        {
            var (key, value) = metadata.GetDictionaryEntry(index);
            if (key.Type != VariantValueType.String || key.GetString() != Title) continue;
            if (value.Type == VariantValueType.Variant) value = value.GetVariantValue();
            return value.Type == VariantValueType.String ? value.GetString() : null;
        }
        return null;
    }

    private static MessageBuffer OwnerRequest(DBusConnection connection, string name)
    {
        using var writer = connection.GetMessageWriter();
        writer.WriteMethodCallHeader(Bus, BusPath, Bus, "GetConnectionUnixProcessID", "s", MessageFlags.None);
        writer.WriteString(name);
        return writer.CreateMessage();
    }

    private static MessageBuffer MetadataRequest(DBusConnection connection, string name)
    {
        using var writer = connection.GetMessageWriter();
        writer.WriteMethodCallHeader(name, PlayerPath, Properties, "Get", "ss", MessageFlags.NoAutoStart);
        writer.WriteString(Player);
        writer.WriteString("Metadata");
        return writer.CreateMessage();
    }
}
