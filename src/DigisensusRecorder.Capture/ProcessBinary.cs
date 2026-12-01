namespace DigisensusRecorder.Capture;

internal static class ProcessBinary
{
    private const string Replaced = " (deleted)";

    public static string Of(uint processId)
    {
        try
        {
            if (File.ResolveLinkTarget($"/proc/{processId}/exe", returnFinalTarget: false) is { } binary)
            {
                var name = binary.Name;
                return name.EndsWith(Replaced, StringComparison.Ordinal) ? name[..^Replaced.Length] : name;
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
        }
        try
        {
            return File.ReadAllText($"/proc/{processId}/comm").Trim();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return "";
        }
    }
}
