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
}
