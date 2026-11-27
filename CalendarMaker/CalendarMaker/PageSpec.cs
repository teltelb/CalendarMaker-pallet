namespace CalendarMaker
{
    /// <summary>
    /// 出力品質の定数。用紙サイズは Models/PaperPreset.cs（PageSpecInfo）で管理する。
    /// </summary>
    public static class PageSpec
    {
        /// <summary>PDF に埋め込むページ画像の解像度。上げると画質↑・ファイルサイズ↑。</summary>
        public const int PdfDpi = 300;

        /// <summary>PDF に埋め込む JPEG の品質（1〜100）。</summary>
        public const int JpegQuality = 92;

        /// <summary>印刷時に画像を読む解像度（DIP あたりのピクセル数）。</summary>
        public const double PrintPixelsPerDip = 3.0;
    }
}
