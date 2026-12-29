using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace PS5DebugToast.WinUI.Converters;

public sealed class BoolToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }

    public object Convert(object value, Type targetType, object parameter, string language)
    {
        bool flag = value is bool b && b;
        if (Invert) flag = !flag;
        return flag ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
    {
        bool visible = value is Visibility v && v == Visibility.Visible;
        return Invert ? !visible : visible;
    }
}

public sealed class StringToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language) =>
        value is string s && !string.IsNullOrWhiteSpace(s) ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException();
}

public static class ColorHexHelper
{
    public static SolidColorBrush BrushFromHex(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex))
        {
            return new SolidColorBrush(Color.FromArgb(0xFF, 0x2E, 0x8B, 0xFF));
        }
        string clean = hex.Trim().TrimStart('#');
        try
        {
            if (clean.Length == 6)
            {
                return new SolidColorBrush(Color.FromArgb(
                    0xFF,
                    Convert.ToByte(clean[..2], 16),
                    Convert.ToByte(clean[2..4], 16),
                    Convert.ToByte(clean[4..6], 16)));
            }
            if (clean.Length == 8)
            {
                return new SolidColorBrush(Color.FromArgb(
                    Convert.ToByte(clean[..2], 16),
                    Convert.ToByte(clean[2..4], 16),
                    Convert.ToByte(clean[4..6], 16),
                    Convert.ToByte(clean[6..8], 16)));
            }
        }
        catch { }
        return new SolidColorBrush(Color.FromArgb(0xFF, 0x2E, 0x8B, 0xFF));
    }

    public static SolidColorBrush SubtleTintFromHex(string? hex, byte alpha = 0x28)
    {
        SolidColorBrush solid = BrushFromHex(hex);
        Color c = solid.Color;
        return new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));
    }
}
