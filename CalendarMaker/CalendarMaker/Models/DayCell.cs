using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace CalendarMaker.Models
{
    /// <summary>
    /// 日付セル1マス分の表示データ。
    /// ブラシは Freeze 済みのため、PDF 出力用の別スレッドからも使える。
    /// </summary>
    public class DayCell
    {
        public DateOnly Date { get; set; }
        public int Day => Date.Day;
        public bool IsCurrentMonth { get; set; }
        public bool IsHoliday { get; set; }

        /// <summary>このセルに付く名前（祝日・記念日）全件。</summary>
        public IReadOnlyList<string> AnniversaryLines { get; set; } = Array.Empty<string>();

        /// <summary>セルに表示する分だけ（月外の日は空）。</summary>
        public IReadOnlyList<string> AnniversaryDisplayLines { get; set; } = Array.Empty<string>();

        public Brush NumberBrush { get; set; } = Brushes.Black;

        public int RowIndex { get; set; }
        public int ColumnIndex { get; set; }
        public bool IsLastRow { get; set; }
        public bool IsLastColumn { get; set; }
    }
}
