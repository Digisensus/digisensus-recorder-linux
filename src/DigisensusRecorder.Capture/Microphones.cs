namespace DigisensusRecorder.Capture;

public sealed record Microphone(string Id, string Name, bool IsDefault);

public sealed class NoMicrophoneException() : Exception("No microphone found.");

public static class Microphones
{
    public static IReadOnlyList<Microphone> All()
    {
        var connection = PulseConnection.Shared;
        var preferred = connection.Server().DefaultInput;
        return connection.InputDevices()
            .Where(input => input.MonitorOfSink is null)
            .Select(input => new Microphone(input.Name, input.Description, input.Name == preferred))
            .ToList();
    }

    internal static ICaptureSource Open(string? deviceId)
    {
        var all = All();
        if (all.Count == 0) throw new NoMicrophoneException();
        var chosen = deviceId is not null && all.Any(microphone => microphone.Id == deviceId) ? deviceId
            : all.Any(microphone => microphone.IsDefault) ? null
            : all[0].Id;
        return new DeviceCapture("microphone", chosen, needsMicrophone: true);
    }
}
