using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace BoxAverageTracker
{
    // Text in capitals (section labels such as the map name).
    public class UpperConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => (value as string ?? "").ToUpperInvariant();
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    // Short map name for the header (COTD, Shang, Shino...), in capitals.
    public class MapShortConverter : IValueConverter
    {
        private static readonly System.Collections.Generic.Dictionary<string, string> Short =
            new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "Nacht Der Untoten", "Nacht" }, { "Verruckt", "Verruckt" }, { "Shi No Numa", "Shino" },
                { "Der Riese", "Der Riese" }, { "Kino Der Toten", "Kino" }, { "Five", "Five" }, { "\"FIVE\"", "Five" },
                { "Ascension", "Ascension" }, { "Call of the Dead", "COTD" }, { "Shangri-La", "Shang" },
                { "Moon", "Moon" },
            };

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string name = value as string ?? "";
            return (Short.TryGetValue(name, out string s) ? s : name).ToUpperInvariant();
        }
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    // Visible when false.
    public class InverseBoolToVisConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is bool b && b ? Visibility.Collapsed : Visibility.Visible;
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    // Visible when the text is not empty.
    public class TextToVisConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => string.IsNullOrEmpty(value as string) ? Visibility.Collapsed : Visibility.Visible;
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}
