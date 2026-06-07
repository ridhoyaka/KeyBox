using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace KeyBoxDesktop.Converters;

/// <summary>bool → Visibility (true = Visible, false = Collapsed)</summary>
public class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c) =>
        value is true ? Visibility.Visible : Visibility.Collapsed;
    public object ConvertBack(object value, Type t, object p, CultureInfo c) =>
        value is Visibility.Visible;
}

/// <summary>bool → Visibility (true = Collapsed, false = Visible)</summary>
public class BoolToInverseVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c) =>
        value is true ? Visibility.Collapsed : Visibility.Visible;
    public object ConvertBack(object value, Type t, object p, CultureInfo c) =>
        value is Visibility.Collapsed;
}

/// <summary>bool → bool inverted</summary>
public class BoolInvertConverter : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c) =>
        value is bool b && !b;
    public object ConvertBack(object value, Type t, object p, CultureInfo c) =>
        value is bool b && !b;
}

/// <summary>
/// int (count) → Visibility.
/// ConverterParameter="hide" → Visible when count == 0 (show empty state).
/// Default → Visible when count > 0.
/// </summary>
public class CountToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c)
    {
        int count = value is int i ? i : 0;
        bool hideWhenEmpty = p?.ToString() == "hide";
        return hideWhenEmpty
            ? (count == 0 ? Visibility.Visible : Visibility.Collapsed)
            : (count > 0 ? Visibility.Visible : Visibility.Collapsed);
    }
    public object ConvertBack(object value, Type t, object p, CultureInfo c) =>
        Binding.DoNothing;
}

/// <summary>string (non-empty) → Visibility.Visible, else Collapsed</summary>
public class StringToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c) =>
        !string.IsNullOrWhiteSpace(value?.ToString())
            ? Visibility.Visible : Visibility.Collapsed;
    public object ConvertBack(object value, Type t, object p, CultureInfo c) =>
        Binding.DoNothing;
}

/// <summary>bool SecretRevealed → button label text</summary>
public class BoolToRevealTextConverter : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c) =>
        value is true ? "🙈 Sembunyikan" : "👁 Tampilkan Secret";
    public object ConvertBack(object value, Type t, object p, CultureInfo c) =>
        Binding.DoNothing;
}

/// <summary>bool IsError → Brush (true = red, false = green)</summary>
public class BoolToColorConverter : IValueConverter
{
    private static readonly SolidColorBrush Red   = new(Color.FromRgb(220, 38, 38));
    private static readonly SolidColorBrush Green = new(Color.FromRgb(22, 163, 74));

    public object Convert(object value, Type t, object p, CultureInfo c) =>
        value is true ? Red : Green;
    public object ConvertBack(object value, Type t, object p, CultureInfo c) =>
        Binding.DoNothing;
}
