namespace DigisensusRecorder.Capture;

public sealed record AudioApplication(uint ProcessId, string Binary, string Name);

public static class AudioApplications
{
    public static IReadOnlyList<AudioApplication> All()
    {
        var connection = PulseConnection.Shared;
        var own = (uint)Environment.ProcessId;
        return connection.PlaybackStreams()
            .Select(stream => new AudioApplication(stream.ProcessId, stream.Binary, stream.ApplicationName))
            .Concat(connection.RecordingStreams()
                .Select(stream => new AudioApplication(stream.ProcessId, stream.Binary, stream.ApplicationName)))
            .Where(application => application.ProcessId != own && application.Binary.Length > 0)
            .DistinctBy(application => application.Binary, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
