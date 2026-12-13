using System.Globalization;
using System.Windows.Data;

namespace DmOM.App.Converters;

/// <summary>Two-way: string value equals parameter → true; true → parameter, false → DoNothing.</summary>
public sealed class LangToBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return string.Equals(value as string, parameter as string, StringComparison.OrdinalIgnoreCase);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is true) return parameter as string ?? string.Empty;
        return System.Windows.Data.Binding.DoNothing;
    }
}
