using System.Globalization;
using System.Windows.Data;
using CheckProcces.Core.Models;

namespace CheckProcces.Desktop.Converters;

public sealed class DetailCategoryLabelConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not DetailCategory category)
        {
            return string.Empty;
        }

        var label = category switch
        {
            DetailCategory.Network => "СЕТЬ",
            DetailCategory.Disk => "ДИСК",
            DetailCategory.Video => "ВИДЕО",
            DetailCategory.Threads => "ПОТОКИ",
            DetailCategory.Files => "ФАЙЛЫ",
            DetailCategory.Journal => "ЖУРНАЛ",
            _ => category.ToString().ToUpperInvariant()
        };

        return string.Equals(parameter?.ToString(), "Plain", StringComparison.OrdinalIgnoreCase)
            ? label
            : $"[{label}]";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
