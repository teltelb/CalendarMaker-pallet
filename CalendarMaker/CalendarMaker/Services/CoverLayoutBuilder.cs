using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using CalendarMaker.Models;
using CalendarMaker.ViewModels;

namespace CalendarMaker.Services
{
    /// <summary>
    /// 表紙の配置を計算する。数値は mm（デザインサイズ＝A4縦/A4横上）で持ち、最後に DIP へ換算する。
    /// 横表紙は見本（仕様書/カレンダー横_表紙.jpg）の実測値に合わせている。
    /// </summary>
    public static class CoverLayoutBuilder
    {
        /// <summary>表紙に並べる画像1枚分。</summary>
        public readonly record struct CoverImage(string Path, Rect CropWide, Rect CropTall, double? Aspect, string Label);

        private sealed record Template(
            double MarkY, double MarkLen, double[] MarkCentersX, double MarkThicknessDip,
            Rect CollageBox, double GapX, double GapY,
            double TitleCenterX, double TitleBaselineY, double TitleFontPt,
            double SubtitleCenterX,
            double SubtitleBaselineY, double SubtitleFontPt, FontMetrics SubtitleFont,
            Color TitleColor, Color SubtitleColor);

        /// <summary>書体の縦方向の比率（WPF の FontFamily.Baseline / LineSpacing と同じ値）。</summary>
        private readonly record struct FontMetrics(double Ascent, double LineSpacing);

        private static readonly FontMetrics Impact = new(1.0088, 1.2197);
        private static readonly FontMetrics MsPGothic = new(0.8594, 1.0);
        private static readonly FontMetrics MPlus1Code = new(1.0, 1.235);

        // A4 横 297×210mm（見本「壁掛けカレンダーA4横.pdf」の表紙から読み取った座標）
        // 見本は写真・飾り線・文字がページ中央より 2.6mm 右（中心 x 151.16mm）に寄っているので、それに合わせる。
        private static readonly Template Landscape = new(
            MarkY: 12.859, MarkLen: 5.556, MarkCentersX: new[] { 66.49, 151.16, 235.83 }, MarkThicknessDip: 1.0,
            CollageBox: new Rect(26.935, 29.739, 248.45, 118.67), GapX: 5.556, GapY: 8.334,
            TitleCenterX: 150.966, TitleBaselineY: 189.95, TitleFontPt: 68.25,
            SubtitleCenterX: 151.09, SubtitleBaselineY: 202.55, SubtitleFontPt: 17.55, SubtitleFont: MPlus1Code,
            TitleColor: Rgb(0xEC, 0x7A, 0xAC), SubtitleColor: Rgb(0xEC, 0x7A, 0xAC));

        // A4 縦 210×297mm（見本「壁掛けカレンダー縦 (2).pdf」の表紙から読み取った座標を A4 縦に換算）
        private static readonly Template PortraitGray = new(
            MarkY: 9.102, MarkLen: 6.747, MarkCentersX: new[] { 42.72, 105.03, 167.32 }, MarkThicknessDip: 0.71,
            CollageBox: new Rect(13.388, 40.614, 183.25, 168.75), GapX: 3.651, GapY: 4.128,
            TitleCenterX: 104.726, TitleBaselineY: 252.3, TitleFontPt: 56.5,
            SubtitleCenterX: 104.95, SubtitleBaselineY: 268.4, SubtitleFontPt: 20.7, SubtitleFont: MsPGothic,
            TitleColor: Rgb(0x99, 0x9D, 0x99), SubtitleColor: Rgb(0x99, 0x9D, 0x99));

        // 見本「壁掛けカレンダー縦 - A3表紙.pdf」：写真・飾り線は (2) と同じで、タイトルが 83.85pt(A3)＝59.29pt(A4) と大きく、色が違う
        private static readonly Template PortraitRed = PortraitGray with
        {
            TitleCenterX = 104.838, TitleBaselineY = 252.73, TitleFontPt = 59.29,
            SubtitleCenterX = 104.863, SubtitleBaselineY = 268.4, SubtitleFontPt = 20.68,
            TitleColor = Rgb(0xE8, 0x38, 0x20), SubtitleColor = Rgb(0xEC, 0x7A, 0xAC)
        };

        public static CoverPageViewModel Build(
            PageSpecInfo spec,
            CoverLayoutType layout,
            string title,
            string subtitle,
            PortraitCoverStyle style,
            Color? textColor,
            IReadOnlyList<CoverImage> images)
        {
            var t = spec.IsLandscape ? Landscape : style == PortraitCoverStyle.Red ? PortraitRed : PortraitGray;
            var (cols, rows) = ResolveGrid(layout, spec.IsLandscape);

            // 縦長(2:3)と横長(3:2)の両方を試し、タイルが大きくなる方を採用
            var tall = FitTiles(t, cols, rows, CropMath.Tall);
            var wide = FitTiles(t, cols, rows, CropMath.Wide);
            var (tileW, tileH, aspect) = tall.W * tall.H >= wide.W * wide.H ? tall : wide;

            double blockW = cols * tileW + (cols - 1) * t.GapX;
            double blockH = rows * tileH + (rows - 1) * t.GapY;
            double x0 = t.CollageBox.X + (t.CollageBox.Width - blockW) / 2;
            double y0 = t.CollageBox.Y + (t.CollageBox.Height - blockH) / 2;

            var tiles = new List<CoverTileViewModel>();
            for (int i = 0; i < cols * rows && i < images.Count; i++)
            {
                int c = i % cols;
                int r = i / cols;
                var img = images[i];
                tiles.Add(new CoverTileViewModel
                {
                    ImagePath = img.Path,
                    // タイルの向きに近い方の切り抜き（月別画像で調整したもの）を元にする
                    ImageCropRect = CropMath.FitToAspect(aspect < 1 ? img.CropTall : img.CropWide, img.Aspect, aspect),
                    Label = img.Label,
                    X = Dip(x0 + c * (tileW + t.GapX)),
                    Y = Dip(y0 + r * (tileH + t.GapY)),
                    W = Dip(tileW),
                    H = Dip(tileH)
                });
            }

            var lines = new List<CoverDecorLineViewModel>();
            foreach (var cx in t.MarkCentersX)
            {
                lines.Add(new CoverDecorLineViewModel
                {
                    X1 = Dip(cx - t.MarkLen / 2),
                    X2 = Dip(cx + t.MarkLen / 2),
                    Y = Dip(t.MarkY),
                    StrokeThickness = t.MarkThicknessDip
                });
            }

            // 色の指定がなければ見本どおり（タイトルとサブタイトルで違う見本もある）
            var titleBrush = new SolidColorBrush(textColor ?? t.TitleColor);
            titleBrush.Freeze();
            var subtitleBrush = new SolidColorBrush(textColor ?? t.SubtitleColor);
            subtitleBrush.Freeze();
            var markBrush = new SolidColorBrush(Color.FromRgb(0x99, 0x99, 0x99));
            markBrush.Freeze();

            return new CoverPageViewModel
            {
                Spec = spec,
                Title = title,
                Subtitle = subtitle,
                TitleBrush = titleBrush,
                SubtitleBrush = subtitleBrush,
                MarkBrush = markBrush,
                DecorLines = lines,
                Tiles = tiles,
                // 文字の枠（ページ幅）を、中心が見本の文字の中心（文字送りの中央）に来るよう置く
                TitleLeft = Dip(t.TitleCenterX) - spec.DesignDipW / 2,
                SubtitleLeft = Dip(t.SubtitleCenterX) - spec.DesignDipW / 2,
                // 文字の基準線が見本と同じ高さに来るよう、上端 = 基準線 − 文字サイズ × アセント
                TitleTop = Dip(t.TitleBaselineY) - PtToDip(t.TitleFontPt) * Impact.Ascent,
                TitleBoxHeight = PtToDip(t.TitleFontPt) * Impact.LineSpacing,
                TitleFontSize = PtToDip(t.TitleFontPt),
                SubtitleTop = Dip(t.SubtitleBaselineY) - PtToDip(t.SubtitleFontPt) * t.SubtitleFont.Ascent,
                SubtitleBoxHeight = PtToDip(t.SubtitleFontPt) * t.SubtitleFont.LineSpacing,
                SubtitleFontSize = PtToDip(t.SubtitleFontPt)
            };
        }

        public static (int Cols, int Rows) ResolveGrid(CoverLayoutType layout, bool landscape) => layout switch
        {
            CoverLayoutType.Grid6x2 => (6, 2),
            CoverLayoutType.Grid4x3 => (4, 3),
            CoverLayoutType.Grid3x4 => (3, 4),
            _ => landscape ? (6, 2) : (3, 4)
        };

        private static (double W, double H, double Aspect) FitTiles(Template t, int cols, int rows, double aspect)
        {
            double maxW = (t.CollageBox.Width - (cols - 1) * t.GapX) / cols;
            double maxH = (t.CollageBox.Height - (rows - 1) * t.GapY) / rows;
            double w = Math.Min(maxW, maxH * aspect);
            return (w, w / aspect, aspect);
        }

        private static Color Rgb(byte r, byte g, byte b) => Color.FromRgb(r, g, b);
        private static double Dip(double mm) => PageSpecInfo.MmToDip(mm);
        private static double PtToDip(double pt) => pt * 96.0 / 72.0;
    }
}
