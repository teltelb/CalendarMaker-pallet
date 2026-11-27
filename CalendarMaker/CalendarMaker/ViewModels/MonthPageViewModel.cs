using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using CalendarMaker.Models;

namespace CalendarMaker.ViewModels
{
    /// <summary>月ページ1枚分の表示データ。</summary>
    public class MonthPageViewModel : PageViewModelBase
    {
        public int Year { get; init; }
        public int Month { get; init; }

        /// <summary>「January」または「睦月」。</summary>
        public string MonthName { get; init; } = string.Empty;

        /// <summary>「2026年（令和8年）」または「2026」。</summary>
        public string YearText { get; init; } = string.Empty;

        public string ImagePath { get; init; } = string.Empty;

        /// <summary>写真枠の縦横比に合わせ済みの切り抜き。</summary>
        public Rect ImageCropRect { get; init; } = new(0, 0, 1, 1);

        public IReadOnlyList<DayCell> Cells { get; init; } = new List<DayCell>();

        public IReadOnlyList<WeekdayHeader> Weekdays { get; init; } = new List<WeekdayHeader>();

        public override string DisplayName => $"{Year}年 {Month}月";
    }

    /// <summary>曜日行の1マス。</summary>
    public sealed record WeekdayHeader(string Label, Brush Foreground);
}
