namespace DigisensusRecorder.Capture;

public sealed record MicrophoneSession(uint ProcessId, string Binary, string ApplicationName, string MediaName, string Device, bool IsActive);

public static class MicrophoneUse
{
    public static IReadOnlyList<MicrophoneSession> Sessions()
    {
        var connection = PulseConnection.Shared;
        var microphones = connection.InputDevices()
            .Where(input => input.MonitorOfSink is null)
            .ToDictionary(input => input.Index, input => input.Description);
        var own = (uint)Environment.ProcessId;
        return connection.RecordingStreams()
            .Where(stream => microphones.ContainsKey(stream.Source) && stream.ProcessId != own)
            .Select(stream => new MicrophoneSession(
                stream.ProcessId, stream.Binary, stream.ApplicationName, stream.MediaName, microphones[stream.Source], !stream.Corked))
            .ToList();
    }

    public static IReadOnlyList<MicrophoneSession> Recording() =>
        Sessions().Where(session => session.IsActive && !IsLevelMeter(session)).ToList();

    private static bool IsLevelMeter(MicrophoneSession session) =>
        session.MediaName.Contains("Peak detect", StringComparison.OrdinalIgnoreCase);
}
