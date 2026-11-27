using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CalendarMaker.Services
{
    /// <summary>
    /// 画像の読み込み。
    /// ・EXIF の回転情報（スマホ写真）を反映する
    /// ・必要な大きさまで縮小して読む（メモリと速度のため）
    /// ・切り抜きを済ませた Freeze 済み画像を返す（別スレッドからも使える）
    /// 小さい画像（プレビュー用）はキャッシュする。
    /// </summary>
    public static class ImageLoader
    {
        private const int CacheMaxPixels = 2400;
        private const int CacheMaxEntries = 64;

        private static readonly object Gate = new();
        private static readonly Dictionary<string, (DateTime Stamp, ImageInfo Info)> InfoCache = new(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<(string, Rect, int), BitmapSource> BitmapCache = new();

        /// <summary>回転を反映した後の大きさと、元画像の回転角。</summary>
        public readonly record struct ImageInfo(int Width, int Height, int RawWidth, int RawHeight, double Rotation)
        {
            public double Aspect => Height > 0 ? (double)Width / Height : 1;
        }

        public static bool IsSupportedExtension(string path)
        {
            var ext = Path.GetExtension(path);
            return ext.Equals(".png", StringComparison.OrdinalIgnoreCase)
                || ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase)
                || ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase)
                || ext.Equals(".bmp", StringComparison.OrdinalIgnoreCase)
                || ext.Equals(".tif", StringComparison.OrdinalIgnoreCase)
                || ext.Equals(".tiff", StringComparison.OrdinalIgnoreCase);
        }

        public static ImageInfo? GetInfo(string? path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;

            try
            {
                var stamp = File.GetLastWriteTimeUtc(path);
                lock (Gate)
                {
                    if (InfoCache.TryGetValue(path, out var hit) && hit.Stamp == stamp) return hit.Info;
                }

                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                var decoder = BitmapDecoder.Create(fs, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None);
                var frame = decoder.Frames[0];
                int rawW = frame.PixelWidth;
                int rawH = frame.PixelHeight;
                double rotation = ReadRotation(frame);
                bool swap = rotation is 90 or 270;

                var info = new ImageInfo(swap ? rawH : rawW, swap ? rawW : rawH, rawW, rawH, rotation);
                lock (Gate) InfoCache[path] = (stamp, info);
                return info;
            }
            catch
            {
                return null;
            }
        }

        public static double? GetAspect(string? path) => GetInfo(path)?.Aspect;

        /// <summary>
        /// 切り抜き済みの画像を返す。targetWidthPx は「切り抜いた部分」を何ピクセル幅で使うか。
        /// </summary>
        public static BitmapSource? Load(string? path, Rect crop, int targetWidthPx)
        {
            if (GetInfo(path) is not ImageInfo info || path is null) return null;
            if (targetWidthPx <= 0) targetWidthPx = 1;
            crop = CropMath.Clamp(crop);

            bool cacheable = targetWidthPx <= CacheMaxPixels;
            var key = (path, crop, targetWidthPx);
            if (cacheable)
            {
                lock (Gate)
                {
                    if (BitmapCache.TryGetValue(key, out var hit)) return hit;
                }
            }

            try
            {
                var result = LoadCore(path, info, crop, targetWidthPx);
                if (result is null) return null;

                if (cacheable)
                {
                    lock (Gate)
                    {
                        if (BitmapCache.Count >= CacheMaxEntries) BitmapCache.Clear();
                        BitmapCache[key] = result;
                    }
                }

                return result;
            }
            catch
            {
                return null;
            }
        }

        private static BitmapSource? LoadCore(string path, ImageInfo info, Rect crop, int targetWidthPx)
        {
            double cropPxW = crop.Width * info.Width;
            double scale = cropPxW > 0 ? Math.Min(1.0, targetWidthPx / cropPxW) : 1.0;
            bool swap = info.Rotation is 90 or 270;

            var bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bi.UriSource = new Uri(path, UriKind.Absolute);
            if (scale < 0.999)
            {
                // 回転前の座標で縮小サイズを指定する（片方だけ指定すれば縦横比は保たれる）
                if (swap) bi.DecodePixelHeight = Math.Max(1, (int)Math.Ceiling(info.RawHeight * scale));
                else bi.DecodePixelWidth = Math.Max(1, (int)Math.Ceiling(info.RawWidth * scale));
            }
            bi.EndInit();
            bi.Freeze();

            BitmapSource oriented = bi;
            if (info.Rotation != 0)
            {
                var tb = new TransformedBitmap(bi, new RotateTransform(info.Rotation));
                tb.Freeze();
                oriented = tb;
            }

            if (crop == CropMath.Full) return oriented;

            int x = (int)Math.Floor(crop.X * oriented.PixelWidth);
            int y = (int)Math.Floor(crop.Y * oriented.PixelHeight);
            int w = (int)Math.Round(crop.Width * oriented.PixelWidth);
            int h = (int)Math.Round(crop.Height * oriented.PixelHeight);
            w = Math.Clamp(w, 1, oriented.PixelWidth - x);
            h = Math.Clamp(h, 1, oriented.PixelHeight - y);

            var cb = new CroppedBitmap(oriented, new Int32Rect(x, y, w, h));
            cb.Freeze();
            return cb;
        }

        private static double ReadRotation(BitmapFrame frame)
        {
            try
            {
                if (frame.Metadata is BitmapMetadata md && md.ContainsQuery("System.Photo.Orientation"))
                {
                    var value = md.GetQuery("System.Photo.Orientation");
                    int orientation = value is null ? 1 : Convert.ToInt32(value);
                    return orientation switch
                    {
                        3 or 4 => 180,
                        5 or 6 => 90,
                        7 or 8 => 270,
                        _ => 0
                    };
                }
            }
            catch
            {
                // 回転情報が読めない画像はそのまま
            }

            return 0;
        }
    }
}
