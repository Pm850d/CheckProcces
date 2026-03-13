using System.Globalization;
using System.Windows.Data;

namespace CheckProcces.Desktop.Converters;

public sealed class BytesToHumanReadableConverter : IValueConverter
{
    private static readonly string[] Units = ["B", "KB", "MB", "GB", "TB"];

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is null)
        {
            return "n/a";
        }

        var numeric = value switch
        {
            byte byteValue => byteValue,
            int intValue => intValue,
            long longValue => longValue,
            ulong ulongValue => checked((long)ulongValue),
            _ => 0L
        };

        if (numeric <= 0)
        {
            return "0 B";
        }

        var size = (double)numeric;
        var unitIndex = 0;
        while (size >= 1024 && unitIndex < Units.Length - 1)
        {
            size /= 1024;
            unitIndex++;
        }

        return $"{size:0.##} {Units[unitIndex]}";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
