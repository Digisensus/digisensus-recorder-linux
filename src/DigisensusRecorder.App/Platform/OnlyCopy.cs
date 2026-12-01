using System.Net.Sockets;
using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public sealed class OnlyCopy : IDisposable
{
    private static readonly byte[] ShowRequest = "show\n"u8.ToArray();
    private static readonly TimeSpan AnswerWait = TimeSpan.FromSeconds(2);

    private readonly string folder;
    private readonly FileStream? claimed;
    private readonly Socket? asked;
    private readonly CancellationTokenSource listening = new();

    private OnlyCopy(string folder, FileStream? claimed, Action show, IAppLog log)
    {
        this.folder = folder;
        this.claimed = claimed;
        if (claimed is null)
        {
            log.Write($"one running copy: {folder} cannot be written, so a second copy is not noticed");
            return;
        }
        try
        {
            File.Delete(SocketPath(folder));
            asked = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            asked.Bind(new UnixDomainSocketEndPoint(SocketPath(folder)));
            asked.Listen();
            _ = Task.Run(() => ListenAsync(asked, show, listening.Token));
        }
        catch (Exception error) when (error is SocketException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            asked?.Dispose();
            asked = null;
            log.Write($"one running copy: no socket at {SocketPath(folder)}, so a second launch cannot bring this window forward: {Log.Describe(error)}");
        }
    }

    public static OnlyCopy? Claim(Action show) => Claim(AppPaths.Runtime, show, new FileLog(AppPaths.Log));

    public static OnlyCopy? Claim(string folder, Action show, IAppLog? log = null)
    {
        log ??= NoLog.Instance;
        try
        {
            PrivateFiles.CreateFolder(folder);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return new OnlyCopy(folder, null, show, log);
        }
        try
        {
            return new OnlyCopy(folder, new FileStream(LockPath(folder), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None), show, log);
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return new OnlyCopy(folder, null, show, log);
        }
    }

    public static void AskTheRunningCopyToShow() => AskTheRunningCopyToShow(AppPaths.Runtime);

    public static void AskTheRunningCopyToShow(string folder)
    {
        try
        {
            using var other = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified) { SendTimeout = (int)AnswerWait.TotalMilliseconds };
            other.Connect(new UnixDomainSocketEndPoint(SocketPath(folder)));
            other.Send(ShowRequest);
        }
        catch (Exception error) when (error is SocketException or IOException or UnauthorizedAccessException or ArgumentException)
        {
        }
    }

    public void Dispose()
    {
        listening.Cancel();
        if (asked is not null)
        {
            asked.Dispose();
            TryDelete(SocketPath(folder));
        }
        claimed?.Dispose();
    }

    private static string LockPath(string folder) => Path.Combine(folder, "app.lock");

    private static string SocketPath(string folder) => Path.Combine(folder, "app.sock");

    private static async Task ListenAsync(Socket asked, Action show, CancellationToken stopping)
    {
        var request = new byte[ShowRequest.Length];
        while (!stopping.IsCancellationRequested)
        {
            try
            {
                using var other = await asked.AcceptAsync(stopping);
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(stopping);
                limit.CancelAfter(AnswerWait);
                if (await other.ReceiveAsync(request, limit.Token) > 0) show();
            }
            catch (OperationCanceledException) when (stopping.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error) when (error is SocketException or OperationCanceledException)
            {
            }
            catch (ObjectDisposedException)
            {
                return;
            }
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
        }
    }
}
