using DigisensusRecorder.Core;

namespace DigisensusRecorder.App;

public sealed class T(string english)
{
    public string ProvideValue(IServiceProvider serviceProvider) => L.T(english);
}
