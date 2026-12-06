namespace CalendarMaker.Models
{
    /// <summary>表紙コラージュの並べ方（列×行）。</summary>
    public enum CoverLayoutType
    {
        /// <summary>横用紙は 6×2、縦用紙は 3×4。</summary>
        Auto,
        Grid6x2,
        Grid4x3,
        Grid3x4
    }

    /// <summary>縦用紙の表紙の見本（タイトルの大きさ・高さと、見本どおりの色が変わる）。</summary>
    public enum PortraitCoverStyle
    {
        /// <summary>見本「壁掛けカレンダー縦 (2).pdf」：タイトル・サブタイトルともグレー。</summary>
        Gray,
        /// <summary>見本「壁掛けカレンダー縦 - A3表紙.pdf」：タイトルが大きめで朱色、サブタイトルはピンク。</summary>
        Red
    }
}
