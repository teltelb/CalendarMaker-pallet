using System;
using System.Collections.Generic;

namespace CalendarMaker.Models
{
    /// <summary>出力する用紙と向きの組み合わせ。</summary>
    public enum PaperPreset
    {
        A4Portrait,
        A4Landscape,
        A3Portrait,
        A5Landscape,
        A3Landscape,
        A5Portrait
    }

    /// <summary>
    /// 用紙1種類分の寸法情報。
    /// 画面上のレイアウトは常に A4 相当の「デザインサイズ」で組み、
    /// 出力時に実際の用紙サイズへ拡大縮小する（A3 は A4 の √2 倍、A5 は 1/√2 倍で縦横比が同じ）。
    /// </summary>
    public sealed class PageSpecInfo
    {
        private const double DipPerMm = 96.0 / 25.4;

        private PageSpecInfo(PaperPreset preset, string label, double widthMm, double heightMm)
        {
            Preset = preset;
            Label = label;
            WidthMm = widthMm;
            HeightMm = heightMm;
        }

        public PaperPreset Preset { get; }
        public string Label { get; }

        /// <summary>実際の用紙サイズ（mm）。</summary>
        public double WidthMm { get; }
        public double HeightMm { get; }

        public bool IsLandscape => WidthMm > HeightMm;

        /// <summary>レイアウトを組むサイズ（A4 の縦または横, mm）。</summary>
        public double DesignWidthMm => IsLandscape ? 297 : 210;
        public double DesignHeightMm => IsLandscape ? 210 : 297;

        /// <summary>レイアウトを組むサイズ（WPF の DIP）。</summary>
        public double DesignDipW => DesignWidthMm * DipPerMm;
        public double DesignDipH => DesignHeightMm * DipPerMm;

        public int PixelWidth(int dpi) => (int)Math.Round(WidthMm / 25.4 * dpi);
        public int PixelHeight(int dpi) => (int)Math.Round(HeightMm / 25.4 * dpi);

        public static double MmToDip(double mm) => mm * DipPerMm;

        public static readonly PageSpecInfo A4Portrait = new(PaperPreset.A4Portrait, "A4 縦（写真上・カレンダー下）", 210, 297);
        public static readonly PageSpecInfo A4Landscape = new(PaperPreset.A4Landscape, "A4 横（写真左・カレンダー右）", 297, 210);
        public static readonly PageSpecInfo A3Portrait = new(PaperPreset.A3Portrait, "A3 縦（写真上・カレンダー下）", 297, 420);
        public static readonly PageSpecInfo A3Landscape = new(PaperPreset.A3Landscape, "A3 横（写真左・カレンダー右）", 420, 297);
        public static readonly PageSpecInfo A5Portrait = new(PaperPreset.A5Portrait, "A5 縦（写真上・カレンダー下）", 148, 210);
        public static readonly PageSpecInfo A5Landscape = new(PaperPreset.A5Landscape, "A5 横（写真左・カレンダー右）", 210, 148);

        public static IReadOnlyList<PageSpecInfo> All { get; } = new[] { A4Portrait, A4Landscape, A3Portrait, A3Landscape, A5Portrait, A5Landscape };

        /// <summary>用紙サイズ（"A3"/"A4"/"A5"）と向きからプリセットを得る。</summary>
        public static PaperPreset Compose(string size, bool landscape) => (size, landscape) switch
        {
            ("A3", false) => PaperPreset.A3Portrait,
            ("A3", true) => PaperPreset.A3Landscape,
            ("A5", false) => PaperPreset.A5Portrait,
            ("A5", true) => PaperPreset.A5Landscape,
            (_, true) => PaperPreset.A4Landscape,
            _ => PaperPreset.A4Portrait
        };

        /// <summary>"A3" / "A4" / "A5"。</summary>
        public string SizeName => Preset switch
        {
            PaperPreset.A3Portrait or PaperPreset.A3Landscape => "A3",
            PaperPreset.A5Portrait or PaperPreset.A5Landscape => "A5",
            _ => "A4"
        };

        public static PageSpecInfo Get(PaperPreset preset) => preset switch
        {
            PaperPreset.A4Landscape => A4Landscape,
            PaperPreset.A3Portrait => A3Portrait,
            PaperPreset.A3Landscape => A3Landscape,
            PaperPreset.A5Landscape => A5Landscape,
            PaperPreset.A5Portrait => A5Portrait,
            _ => A4Portrait
        };
    }
}
