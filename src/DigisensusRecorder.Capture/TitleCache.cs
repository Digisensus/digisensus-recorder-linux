using System.Diagnostics;

namespace DigisensusRecorder.Capture;

internal sealed class TitleCache(Func<string, IReadOnlyList<string>> lookUp, TimeSpan patience, TimeSpan fresh)
{
    private const int StillBetterThanNothing = 4;

    private sealed record Answer(IReadOnlyList<string> Titles, TimeSpan At);

    private sealed record Question(Task<IReadOnlyList<string>> Lookup, TimeSpan Since);

    private readonly Lock gate = new();
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly Dictionary<string, Answer> answers = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Question> asking = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<string> Of(string binary)
    {
        Task<IReadOnlyList<string>>? awaited = null;
        lock (gate)
        {
            if (NotOlderThan(fresh, binary) is { } known) return known;
            if (!asking.TryGetValue(binary, out var question))
            {
                question = new Question(Task.Run(() => Ask(binary)), clock.Elapsed);
                asking[binary] = question;
            }
            if (clock.Elapsed - question.Since < patience) awaited = question.Lookup;
        }
        if (awaited is not null && awaited.Wait(patience)) return awaited.Result;
        lock (gate) return NotOlderThan(fresh * StillBetterThanNothing, binary) ?? [];
    }

    private IReadOnlyList<string>? NotOlderThan(TimeSpan age, string binary) =>
        answers.TryGetValue(binary, out var answer) && clock.Elapsed - answer.At < age ? answer.Titles : null;

    private IReadOnlyList<string> Ask(string binary)
    {
        IReadOnlyList<string> titles = [];
        try
        {
            titles = lookUp(binary);
        }
        catch (Exception)
        {
        }
        lock (gate)
        {
            answers[binary] = new Answer(titles, clock.Elapsed);
            asking.Remove(binary);
        }
        return titles;
    }
}
