using System;
using System.Windows;

namespace CalendarMaker.Services
{
    /// <summary>
    /// 切り抜き矩形（画像全体を 0〜1 とした割合）の計算。
    /// 縦横比は「実寸の幅 ÷ 実寸の高さ」で扱う。割合の w/h に画像の縦横比を掛けると実寸比になる。
    /// </summary>
    public static class CropMath
    {
        public static readonly Rect Full = new(0, 0, 1, 1);

        public const double Wide = 3.0 / 2.0;
        public const double Tall = 2.0 / 3.0;

        /// <summary>画像に収まる最大の target 比の矩形を中央に置く。</summary>
        public static Rect DefaultCrop(double imageAspect, double targetAspect)
        {
            if (imageAspect <= 0 || targetAspect <= 0) return Full;

            if (imageAspect >= targetAspect)
            {
                double width = targetAspect / imageAspect;
                return new Rect((1 - width) / 2, 0, width, 1);
            }

            double height = imageAspect / targetAspect;
            return new Rect(0, (1 - height) / 2, 1, height);
        }

        /// <summary>
        /// 切り抜きを別の縦横比へ合わせる。中心と高さをなるべく保ち、画像からはみ出す分は縮める。
        /// </summary>
        public static Rect FitToAspect(Rect crop, double? imageAspect, double targetAspect)
        {
            if (imageAspect is not double a || a <= 0) return crop;
            crop = Clamp(crop);

            double real = crop.Width * a / crop.Height;
            if (Math.Abs(real - targetAspect) < 0.005) return crop;

            double cx = crop.X + crop.Width / 2;
            double cy = crop.Y + crop.Height / 2;

            double h = crop.Height;
            double w = h * targetAspect / a;
            if (w > 1)
            {
                w = 1;
                h = w * a / targetAspect;
            }
            if (h > 1)
            {
                h = 1;
                w = targetAspect / a;
            }

            return Clamp(new Rect(cx - w / 2, cy - h / 2, w, h));
        }

        /// <summary>矩形を 0〜1 の範囲に押し込む（大きさは保ち、位置をずらす）。</summary>
        public static Rect Clamp(Rect rect)
        {
            double x = double.IsNaN(rect.X) ? 0 : rect.X;
            double y = double.IsNaN(rect.Y) ? 0 : rect.Y;
            double w = double.IsNaN(rect.Width) ? 1 : rect.Width;
            double h = double.IsNaN(rect.Height) ? 1 : rect.Height;

            w = Math.Clamp(w, 0.01, 1);
            h = Math.Clamp(h, 0.01, 1);
            x = Math.Clamp(x, 0, 1 - w);
            y = Math.Clamp(y, 0, 1 - h);

            return new Rect(x, y, w, h);
        }
    }
}
