using System.Globalization;
using System.Windows.Data;

namespace CheckProcces.Desktop.Converters;

public sealed class TimeSpanToCompactConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not TimeSpan timeSpan)
        {
            return "n/a";
        }

        if (timeSpan.TotalDays >= 1)
        {
            return $"{(int)timeSpan.TotalDays}d {timeSpan:hh\\:mm\\:ss}";
        }

        return timeSpan.ToString(@"hh\:mm\:ss", culture);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
