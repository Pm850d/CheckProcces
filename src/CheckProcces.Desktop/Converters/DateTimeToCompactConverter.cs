using System.Globalization;
using System.Windows.Data;

namespace CheckProcces.Desktop.Converters;

public sealed class DateTimeToCompactConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value switch
        {
            DateTime dateTime => dateTime.ToString("dd.MM.yyyy HH:mm:ss", culture),
            DateTimeOffset offset => offset.ToString("dd.MM.yyyy HH:mm:ss", culture),
            _ => "n/a"
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
