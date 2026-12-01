namespace DigisensusRecorder.App;

public sealed partial class AppServices
{
    private Permissions? permissions;
    private IUpdateController? updates;

    public Permissions Permissions => permissions ??= new Permissions();

    public IUpdateController Updates
    {
        get => updates ??= new NoUpdateController();
        set => updates = value;
    }
}
