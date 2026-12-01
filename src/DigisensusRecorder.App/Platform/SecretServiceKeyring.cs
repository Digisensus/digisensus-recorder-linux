using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using Tmds.DBus.Protocol;

namespace DigisensusRecorder.App;

public sealed class SecretServiceKeyring(string application, string folder) : IKeyring, IDisposable
{
    private const string Name = "org.freedesktop.secrets";
    private const string ServicePath = "/org/freedesktop/secrets";
    private const string Service = "org.freedesktop.Secret.Service";
    private const string Collection = "org.freedesktop.Secret.Collection";
    private const string Item = "org.freedesktop.Secret.Item";
    private const string Prompt = "org.freedesktop.Secret.Prompt";
    private const string Properties = "org.freedesktop.DBus.Properties";
    private const string Nothing = "/";
    private const string PlainText = "text/plain; charset=utf8";
    private const string IsLocked = "org.freedesktop.Secret.Error.IsLocked";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan AsksAgainAfter = TimeSpan.FromSeconds(60);
    private static readonly string[] NoService =
    [
        "org.freedesktop.DBus.Error.ServiceUnknown",
        "org.freedesktop.DBus.Error.NameHasNoOwner",
        "org.freedesktop.DBus.Error.Spawn.ExecFailed",
        "org.freedesktop.DBus.Error.Spawn.ChildExited",
        "org.freedesktop.DBus.Error.Spawn.ServiceNotFound",
        "org.freedesktop.DBus.Error.UnknownMethod",
        "org.freedesktop.DBus.Error.UnknownObject",
    ];

    private sealed record Opened(KeyringState State, string Session, string Collection);

    private readonly Lock gate = new();
    private readonly Stopwatch sinceAsked = new();
    private DBusConnection? bus;
    private Opened? opened;
    private bool failed;

    public KeyringState State
    {
        get
        {
            lock (gate) return Current().State;
        }
    }

    public string? Get(string key)
    {
        lock (gate) return Ask((connection, at) => GetAsync(connection, at, key));
    }

    public void Set(string key, string value)
    {
        lock (gate) Ask((connection, at) => SetAsync(connection, at, key, value));
    }

    public void Delete(string key)
    {
        lock (gate) Ask((connection, at) => DeleteAsync(connection, at, key));
    }

    public void Dispose()
    {
        lock (gate)
        {
            failed = true;
            Close(KeyringState.Absent);
        }
    }

    private static bool IsBusFailure(Exception error) =>
        error is DBusExceptionBase or IOException or SocketException or ObjectDisposedException or InvalidOperationException
            or TimeoutException or KeyringException;

    private static T Within<T>(Func<Task<T>> work) => Task.Run(work).WaitAsync(Patience).GetAwaiter().GetResult();

    private Opened Current()
    {
        if (opened is { State: KeyringState.Open }) return opened;
        if (opened is not null && (failed || sinceAsked.Elapsed < AsksAgainAfter)) return opened;
        sinceAsked.Restart();
        if (DBusAddress.Session is not { Length: > 0 } address) return opened = new Opened(KeyringState.Absent, Nothing, Nothing);
        var connection = new DBusConnection(address);
        try
        {
            opened = Within(() => OpenAsync(connection));
        }
        catch (Exception error) when (IsBusFailure(error))
        {
            opened = new Opened(StateAfter(error), Nothing, Nothing);
        }
        if (opened.State == KeyringState.Open) bus = connection;
        else connection.Dispose();
        return opened;
    }

    private static KeyringState StateAfter(Exception error) =>
        error is DBusErrorReplyException refused && !NoService.Contains(refused.ErrorName) || error is TimeoutException or KeyringException
            ? KeyringState.Closed
            : KeyringState.Absent;

    private T Ask<T>(Func<DBusConnection, Opened, Task<T>> question)
    {
        var at = Current();
        if (at.State != KeyringState.Open || bus is not { } connection) throw new KeyringException($"The keyring is {at.State}.");
        try
        {
            return Within(() => question(connection, at));
        }
        catch (Exception error) when (IsBusFailure(error))
        {
            failed = true;
            Close(KeyringState.Closed);
            throw new KeyringException(Core.Log.Describe(error), error);
        }
    }

    private void Close(KeyringState state)
    {
        bus?.Dispose();
        bus = null;
        opened = new Opened(state, Nothing, Nothing);
        sinceAsked.Restart();
    }

    private static async Task<Opened> OpenAsync(DBusConnection connection)
    {
        await connection.ConnectAsync();
        var session = await connection.CallMethodAsync(SessionRequest(connection), static (message, _) =>
        {
            var reader = message.GetBodyReader();
            reader.ReadVariantValue();
            return reader.ReadObjectPathAsString();
        }, null);
        var collection = await connection.CallMethodAsync(AliasRequest(connection), ReadPath, null);
        if (collection == Nothing) return new Opened(KeyringState.Absent, Nothing, Nothing);
        var locked = await connection.CallMethodAsync(LockedRequest(connection, collection),
            static (message, _) => message.GetBodyReader().ReadVariantValue().GetBool(), null);
        if (locked && !await UnlocksWithoutAskingAsync(connection, collection)) return new Opened(KeyringState.Closed, Nothing, Nothing);
        return new Opened(KeyringState.Open, session, collection);
    }

    private static async Task<bool> UnlocksWithoutAskingAsync(DBusConnection connection, string collection)
    {
        var (unlocked, prompt) = await connection.CallMethodAsync(UnlockRequest(connection, collection), static (message, _) =>
        {
            var reader = message.GetBodyReader();
            var paths = reader.ReadArrayOfObjectPath();
            return (paths.Select(path => path.ToString()).ToList(), reader.ReadObjectPathAsString());
        }, null);
        if (prompt == Nothing) return unlocked.Contains(collection);
        await DismissAsync(connection, prompt);
        return false;
    }

    private static async Task DismissAsync(DBusConnection connection, string prompt)
    {
        try
        {
            await connection.CallMethodAsync(PromptDismissal(connection, prompt));
        }
        catch (DBusErrorReplyException)
        {
        }
    }

    private async Task<string?> GetAsync(DBusConnection connection, Opened at, string key)
    {
        var items = await ItemsAsync(connection, at, key);
        if (items.Count == 0) return null;
        var secret = await connection.CallMethodAsync(SecretRequest(connection, items[0], at.Session), static (message, _) =>
        {
            var reader = message.GetBodyReader();
            reader.AlignStruct();
            reader.ReadObjectPathAsString();
            reader.ReadArrayOfByte();
            return reader.ReadArrayOfByte();
        }, null);
        return Encoding.UTF8.GetString(secret);
    }

    private async Task<bool> SetAsync(DBusConnection connection, Opened at, string key, string value)
    {
        var prompt = await connection.CallMethodAsync(ItemCreation(connection, at, key, value), static (message, _) =>
        {
            var reader = message.GetBodyReader();
            reader.ReadObjectPathAsString();
            return reader.ReadObjectPathAsString();
        }, null);
        if (prompt == Nothing) return true;
        await DismissAsync(connection, prompt);
        throw new KeyringException("The keyring asks the user before it stores a secret.");
    }

    private async Task<bool> DeleteAsync(DBusConnection connection, Opened at, string key)
    {
        foreach (var item in await ItemsAsync(connection, at, key))
        {
            var prompt = await connection.CallMethodAsync(ItemDeletion(connection, item), ReadPath, null);
            if (prompt == Nothing) continue;
            await DismissAsync(connection, prompt);
            throw new KeyringException("The keyring asks the user before it deletes a secret.");
        }
        return true;
    }

    private async Task<IReadOnlyList<string>> ItemsAsync(DBusConnection connection, Opened at, string key)
    {
        try
        {
            return await connection.CallMethodAsync(ItemSearch(connection, at.Collection, Attributes(key)),
                static (message, _) => message.GetBodyReader().ReadArrayOfObjectPath().Select(path => path.ToString()).ToList(), null);
        }
        catch (DBusErrorReplyException refused) when (refused.ErrorName == IsLocked)
        {
            throw new KeyringException("The keyring is locked.", refused);
        }
    }

    private Dictionary<string, string> Attributes(string key) =>
        new() { ["application"] = application, ["folder"] = folder, ["account"] = key };

    private static string ReadPath(Message message, object? state) => message.GetBodyReader().ReadObjectPathAsString();

    private static MessageBuffer SessionRequest(DBusConnection connection)
    {
        using var writer = connection.GetMessageWriter();
        writer.WriteMethodCallHeader(Name, ServicePath, Service, "OpenSession", "sv", MessageFlags.None);
        writer.WriteString("plain");
        writer.WriteVariantString("");
        return writer.CreateMessage();
    }

    private static MessageBuffer AliasRequest(DBusConnection connection)
    {
        using var writer = connection.GetMessageWriter();
        writer.WriteMethodCallHeader(Name, ServicePath, Service, "ReadAlias", "s", MessageFlags.None);
        writer.WriteString("default");
        return writer.CreateMessage();
    }

    private static MessageBuffer LockedRequest(DBusConnection connection, string collection)
    {
        using var writer = connection.GetMessageWriter();
        writer.WriteMethodCallHeader(Name, collection, Properties, "Get", "ss", MessageFlags.None);
        writer.WriteString(Collection);
        writer.WriteString("Locked");
        return writer.CreateMessage();
    }

    private static MessageBuffer UnlockRequest(DBusConnection connection, string collection)
    {
        using var writer = connection.GetMessageWriter();
        writer.WriteMethodCallHeader(Name, ServicePath, Service, "Unlock", "ao", MessageFlags.None);
        writer.WriteArray(new[] { new ObjectPath(collection) });
        return writer.CreateMessage();
    }

    private static MessageBuffer PromptDismissal(DBusConnection connection, string prompt)
    {
        using var writer = connection.GetMessageWriter();
        writer.WriteMethodCallHeader(Name, prompt, Prompt, "Dismiss", null, MessageFlags.None);
        return writer.CreateMessage();
    }

    private static MessageBuffer ItemSearch(DBusConnection connection, string collection, Dictionary<string, string> attributes)
    {
        using var writer = connection.GetMessageWriter();
        writer.WriteMethodCallHeader(Name, collection, Collection, "SearchItems", "a{ss}", MessageFlags.None);
        var start = writer.WriteDictionaryStart();
        foreach (var (name, text) in attributes)
        {
            writer.WriteDictionaryEntryStart();
            writer.WriteString(name);
            writer.WriteString(text);
        }
        writer.WriteDictionaryEnd(start);
        return writer.CreateMessage();
    }

    private static MessageBuffer SecretRequest(DBusConnection connection, string item, string session)
    {
        using var writer = connection.GetMessageWriter();
        writer.WriteMethodCallHeader(Name, item, Item, "GetSecret", "o", MessageFlags.None);
        writer.WriteObjectPath(session);
        return writer.CreateMessage();
    }

    private MessageBuffer ItemCreation(DBusConnection connection, Opened at, string key, string value)
    {
        using var writer = connection.GetMessageWriter();
        writer.WriteMethodCallHeader(Name, at.Collection, Collection, "CreateItem", "a{sv}(oayays)b", MessageFlags.None);
        writer.WriteDictionary(new Dictionary<string, VariantValue>
        {
            [Item + ".Label"] = VariantValue.String($"{AppPaths.AppName}: {key}"),
            [Item + ".Attributes"] = new Dict<string, string>(Attributes(key)),
        });
        writer.WriteStructureStart();
        writer.WriteObjectPath(at.Session);
        writer.WriteArray(Array.Empty<byte>());
        writer.WriteArray(Encoding.UTF8.GetBytes(value));
        writer.WriteString(PlainText);
        writer.WriteBool(true);
        return writer.CreateMessage();
    }

    private static MessageBuffer ItemDeletion(DBusConnection connection, string item)
    {
        using var writer = connection.GetMessageWriter();
        writer.WriteMethodCallHeader(Name, item, Item, "Delete", null, MessageFlags.None);
        return writer.CreateMessage();
    }
}
