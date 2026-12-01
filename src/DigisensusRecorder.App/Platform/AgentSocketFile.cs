namespace DigisensusRecorder.App;

public static class AgentSocketFile
{
    public static void Prepare(string name)
    {
        if (!Path.IsPathRooted(name)) return;
        if (Path.GetDirectoryName(name) is { Length: > 0 } folder) PrivateFiles.CreateFolder(folder);
        File.Delete(name);
    }
}
