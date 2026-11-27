using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using CalendarMaker.Services;

namespace CalendarMaker.Converters
{
    /// <summary>
    /// [画像パス, 切り抜き Rect, PixelsPerDip] → 切り抜き済み画像。
    /// ConverterParameter に画像枠のおおよその幅（DIP）を渡すと、必要な解像度だけ読む。
    /// </summary>
    public sealed class CroppedImageConverter : IMultiValueConverter
    {
        public object? Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values.Length < 1 || values[0] is not string path || string.IsNullOrWhiteSpace(path)) return null;

            var crop = values.Length > 1 && values[1] is Rect r ? r : CropMath.Full;
            double ppd = values.Length > 2 && values[2] is double p && p > 0 ? p : 2.0;

            double slotDip = 800;
            if (parameter != null && double.TryParse(parameter.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var s) && s > 0)
            {
                slotDip = s;
            }

            int targetPx = (int)Math.Ceiling(slotDip * ppd);
            return ImageLoader.Load(path, crop, targetPx);
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }
}
