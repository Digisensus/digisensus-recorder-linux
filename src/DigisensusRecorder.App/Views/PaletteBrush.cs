using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;

namespace DigisensusRecorder.App;

public sealed class PaletteBrush : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Palette.Brush(value as string ?? "");

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => BindingOperations.DoNothing;
}
