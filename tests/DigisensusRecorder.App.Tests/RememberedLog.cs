using DigisensusRecorder.Core;

namespace DigisensusRecorder.App.Tests;

public sealed class RememberedLog : IAppLog
{
    private readonly List<string> lines = [];

    public IReadOnlyList<string> Lines
    {
        get
        {
            lock (lines) return [.. lines];
        }
    }

    public void Write(string message)
    {
        lock (lines) lines.Add(message);
    }
}
