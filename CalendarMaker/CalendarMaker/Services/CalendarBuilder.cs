using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Media;
using CalendarMaker.Models;

namespace CalendarMaker.Services
{
    /// <summary>
    /// 月の日付グリッドと見出し文字列を作る。状態を持たない純粋な処理だけを置く。
    /// </summary>
    public static class CalendarBuilder
    {
        private const int WeeksToDisplay = 6;
        private const int DaysPerWeek = 7;

        // 日付の色（見本 PDF から実測）。月内 / 月外（薄い色）。
        private static readonly Brush WeekdayBrush = Frozen(0x00, 0x00, 0x00);
        private static readonly Brush SundayBrush = Frozen(0xFF, 0x00, 0x00);
        private static readonly Brush SaturdayBrush = Frozen(0x42, 0x85, 0xF4);
        private static readonly Brush OutWeekdayBrush = Frozen(0xB7, 0xB7, 0xB7);
        private static readonly Brush OutSundayBrush = Frozen(0xFF, 0x99, 0x99);
        private static readonly Brush OutSaturdayBrush = Frozen(0xA6, 0xC6, 0xFA);

        private static readonly string[] WeekdaysJp = { "日", "月", "火", "水", "木", "金", "土" };
        private static readonly string[] WeekdaysEn = { "SUN", "MON", "TUE", "WED", "THU", "FRI", "SAT" };

        private static readonly string[] TraditionalMonthNames =
        {
            "睦月", "如月", "弥生", "卯月", "皐月", "水無月", "文月", "葉月", "長月", "神無月", "霜月", "師走"
        };

        /// <summary>
        /// 指定年月の 6×7 グリッドを作る。
        /// </summary>
        /// <param name="labels">日付ごとの表示名（祝日・記念日）</param>
        /// <param name="holidays">祝日として赤くする日付</param>
        /// <param name="maxDisplayLines">1セルに表示する名前の最大行数</param>
        public static List<DayCell> BuildMonthGrid(
            int year,
            int month,
            DayOfWeek firstDayOfWeek,
            IReadOnlyDictionary<DateOnly, List<string>> labels,
            IReadOnlySet<DateOnly> holidays,
            int maxDisplayLines = 3)
        {
            var first = new DateOnly(year, month, 1);
            int daysInMonth = DateTime.DaysInMonth(year, month);
            int offset = ((int)first.DayOfWeek - (int)firstDayOfWeek + DaysPerWeek) % DaysPerWeek;
            int cellCount = Math.Max(WeeksToDisplay * DaysPerWeek, (int)Math.Ceiling((offset + daysInMonth) / (double)DaysPerWeek) * DaysPerWeek);

            var cells = new List<DayCell>(cellCount);
            var gridStart = first.AddDays(-offset);
            int rowCount = cellCount / DaysPerWeek;

            for (int i = 0; i < cellCount; i++)
            {
                var date = gridStart.AddDays(i);
                bool current = date.Month == month && date.Year == year;
                bool isHoliday = holidays.Contains(date);

                labels.TryGetValue(date, out var lines);
                var filtered = (lines ?? new List<string>())
                    .Where(l => !string.IsNullOrWhiteSpace(l))
                    .Select(l => l.Trim())
                    .Distinct()
                    .ToList();

                cells.Add(new DayCell
                {
                    Date = date,
                    IsCurrentMonth = current,
                    IsHoliday = isHoliday,
                    AnniversaryLines = filtered,
                    AnniversaryDisplayLines = current ? filtered.Take(maxDisplayLines).ToList() : Array.Empty<string>(),
                    NumberBrush = PickBrush(date.DayOfWeek, isHoliday, current),
                    RowIndex = i / DaysPerWeek,
                    ColumnIndex = i % DaysPerWeek,
                    IsLastRow = i / DaysPerWeek == rowCount - 1,
                    IsLastColumn = i % DaysPerWeek == DaysPerWeek - 1
                });
            }

            return cells;
        }

        /// <summary>祝日 ＞ 日曜 ＞ 土曜 ＞ 平日 の順で色を決める。月外は同じ規則の薄い色。</summary>
        public static Brush PickBrush(DayOfWeek dow, bool isHoliday, bool currentMonth)
        {
            if (isHoliday || dow == DayOfWeek.Sunday) return currentMonth ? SundayBrush : OutSundayBrush;
            if (dow == DayOfWeek.Saturday) return currentMonth ? SaturdayBrush : OutSaturdayBrush;
            return currentMonth ? WeekdayBrush : OutWeekdayBrush;
        }

        /// <summary>曜日行の文字色（列の曜日で決まる）。</summary>
        public static Brush WeekdayHeaderBrush(DayOfWeek dow) => PickBrush(dow, false, true);

        /// <summary>「2026年（令和8年）」。</summary>
        public static string FormatEraText(DateOnly d)
        {
            var culture = new CultureInfo("ja-JP") { DateTimeFormat = { Calendar = new JapaneseCalendar() } };
            var dt = new DateTime(d.Year, d.Month, d.Day);
            var wareki = dt.ToString("ggy年", culture);
            return $"{d.Year}年（{wareki}）";
        }

        public static string FormatMonthName(int month, MonthNameStyle style) => style switch
        {
            MonthNameStyle.JapaneseTraditional => TraditionalMonthNames[month - 1],
            _ => CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(month)
        };

        public static string[] BuildWeekdayLabels(StartWeekday start, WeekdayStyle style = WeekdayStyle.Japanese)
        {
            var src = style == WeekdayStyle.English ? WeekdaysEn : WeekdaysJp;
            var result = new string[DaysPerWeek];
            int s = (int)start;
            for (int i = 0; i < DaysPerWeek; i++) result[i] = src[(s + i) % DaysPerWeek];
            return result;
        }

        private static Brush Frozen(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }
    }
}
