using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;

namespace DigisensusRecorder.App;

public sealed class ShownWhen : IValueConverter
{
    public bool Inverted { get; set; }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var shown = value switch
        {
            bool flag => flag,
            string text => text.Length > 0,
            null => false,
            _ => true,
        };
        return shown != Inverted;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => BindingOperations.DoNothing;
}

public sealed class Negated : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
}

public sealed class LevelWidth : IValueConverter
{
    public double Full { get; set; } = 100;

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var level = value is float peak ? peak : 0f;
        var decibels = level > 0 ? 20 * Math.Log10(level) : -100;
        return Math.Clamp((decibels + 60) / 60, 0, 1) * Full;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => BindingOperations.DoNothing;
}
