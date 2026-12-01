using Avalonia;
using Avalonia.VisualTree;

namespace DigisensusRecorder.App;

public sealed class VisibilityWatch
{
    private readonly Visual watched;
    private readonly Action<bool> changed;
    private readonly List<Visual> followed = [];
    private bool isVisible;

    private VisibilityWatch(Visual watched, Action<bool> changed)
    {
        this.watched = watched;
        this.changed = changed;
        watched.AttachedToVisualTree += (_, _) => Follow();
        watched.DetachedFromVisualTree += (_, _) => Follow();
        Follow();
    }

    public static void Of(Visual watched, Action<bool> changed) => _ = new VisibilityWatch(watched, changed);

    private void Follow()
    {
        foreach (var visual in followed) visual.PropertyChanged -= Changed;
        followed.Clear();
        followed.AddRange(watched.GetSelfAndVisualAncestors());
        foreach (var visual in followed) visual.PropertyChanged += Changed;
        Report();
    }

    private void Changed(object? sender, AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == Visual.IsVisibleProperty) Report();
    }

    private void Report()
    {
        var visible = watched.IsAttachedToVisualTree() && followed.All(visual => visual.IsVisible);
        if (visible == isVisible) return;
        isVisible = visible;
        changed(visible);
    }
}
