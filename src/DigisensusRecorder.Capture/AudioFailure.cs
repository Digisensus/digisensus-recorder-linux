namespace DigisensusRecorder.Capture;

public static class AudioFailure
{
    public static bool Is(Exception error) =>
        error is AudioServerException or NoMicrophoneException or DllNotFoundException or EntryPointNotFoundException
            or TimeoutException;
}
