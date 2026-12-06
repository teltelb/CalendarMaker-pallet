using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using CalendarMaker.Models;
using CalendarMaker.ViewModels;

namespace CalendarMaker.Services
{
    /// <summary>
    /// 設定からページ（表紙＋12か月）の表示データを作る。
    /// </summary>
    public static class PageBuilder
    {
        public static List<PageViewModelBase> BuildPages(CalendarSettings s)
        {
            var spec = s.PageSpec;
            var pages = new List<PageViewModelBase>(CalendarSettings.MonthCount + 1);

            var (labels, holidayDates) = CollectLabels(s);
            var weekdays = BuildWeekdayHeaders(s.StartWeekday, s.WeekdayStyle);
            double photoAspect = spec.IsLandscape ? CropMath.Tall : CropMath.Wide;
            int maxLines = spec.IsLandscape ? 2 : 3;

            var aspects = Enumerable.Range(0, CalendarSettings.MonthCount)
                .Select(i => ImageLoader.GetAspect(s.MonthImagePaths[i]))
                .ToList();

            if (s.CoverEnabled)
            {
                var images = new List<CoverLayoutBuilder.CoverImage>();
                for (int i = 0; i < CalendarSettings.MonthCount; i++)
                {
                    var month = s.StartMonth.AddMonths(i);
                    images.Add(new CoverLayoutBuilder.CoverImage(
                        s.MonthImagePaths[i],
                        s.MonthImageCropRects[i],
                        s.MonthImageCropRectsTall[i],
                        aspects[i],
                        month.Month.ToString()));
                }

                string title = string.IsNullOrWhiteSpace(s.CoverTitle) ? $"{s.StartMonth.Year} Calendar" : s.CoverTitle.Trim();
                Color? color = s.CoverUsesSampleColors ? null : ParseColor(s.CoverTextColor);
                pages.Add(CoverLayoutBuilder.Build(spec, s.CoverLayout, title, s.CoverSubtitle?.Trim() ?? string.Empty,
                    s.PortraitCoverStyle, color, images));
            }

            for (int i = 0; i < CalendarSettings.MonthCount; i++)
            {
                var month = s.StartMonth.AddMonths(i);
                var cells = CalendarBuilder.BuildMonthGrid(month.Year, month.Month, (DayOfWeek)s.StartWeekday, labels, holidayDates, maxLines);

                pages.Add(new MonthPageViewModel
                {
                    Spec = spec,
                    Year = month.Year,
                    Month = month.Month,
                    MonthName = CalendarBuilder.FormatMonthName(month.Month, s.MonthNameStyle),
                    YearText = s.ShowEra ? CalendarBuilder.FormatEraText(month) : month.Year.ToString(),
                    ImagePath = s.MonthImagePaths[i] ?? string.Empty,
                    ImageCropRect = CropMath.FitToAspect(SourceCrop(s, i, spec.IsLandscape), aspects[i], photoAspect),
                    Cells = cells,
                    Weekdays = weekdays
                });
            }

            return pages;
        }

        /// <summary>今のレイアウト向きで使う切り抜き（縦レイアウト＝3:2、横レイアウト＝2:3）。</summary>
        private static Rect SourceCrop(CalendarSettings s, int index, bool landscape)
            => landscape ? s.MonthImageCropRectsTall[index] : s.MonthImageCropRects[index];

        /// <summary>
        /// 表示範囲の日付ごとの名前と、祝日の日付集合を作る。
        /// 毎年の記念日は表示範囲に入る各年へ展開する。
        /// </summary>
        public static (Dictionary<DateOnly, List<string>> Labels, HashSet<DateOnly> Holidays) CollectLabels(CalendarSettings s)
        {
            var labels = new Dictionary<DateOnly, List<string>>();
            var holidays = new HashSet<DateOnly>();

            void Add(DateOnly d, string label)
            {
                if (string.IsNullOrWhiteSpace(label)) return;
                if (!labels.TryGetValue(d, out var list)) labels[d] = list = new List<string>();
                list.Add(label);
            }

            if (s.ShowHolidays)
            {
                foreach (var h in s.Holidays)
                {
                    holidays.Add(h.Date);
                    Add(h.Date, h.Label);
                }
            }

            // グリッドには前月末・翌月頭も出るので少し広めに
            var from = s.StartMonth.AddDays(-7);
            var to = s.EndMonthLastDay.AddDays(14);

            foreach (var a in s.Anniversaries)
            {
                if (!a.IsYearly)
                {
                    Add(a.Date, a.Label);
                    continue;
                }

                for (int year = from.Year; year <= to.Year; year++)
                {
                    // 2/29 の毎年記念日は平年には出さない
                    if (a.Date.Month == 2 && a.Date.Day == 29 && !DateTime.IsLeapYear(year)) continue;
                    var d = new DateOnly(year, a.Date.Month, a.Date.Day);
                    if (d >= from && d <= to) Add(d, a.Label);
                }
            }

            return (labels, holidays);
        }

        public static List<WeekdayHeader> BuildWeekdayHeaders(StartWeekday start, WeekdayStyle style)
        {
            var names = CalendarBuilder.BuildWeekdayLabels(start, style);
            var list = new List<WeekdayHeader>(7);
            for (int i = 0; i < 7; i++)
            {
                var dow = (DayOfWeek)(((int)start + i) % 7);
                list.Add(new WeekdayHeader(names[i], CalendarBuilder.WeekdayHeaderBrush(dow)));
            }
            return list;
        }

        public static Color ParseColor(string? text)
        {
            if (!string.IsNullOrWhiteSpace(text))
            {
                try
                {
                    if (ColorConverter.ConvertFromString(text.Trim()) is Color c) return c;
                }
                catch (FormatException)
                {
                }
            }
            return Colors.Black;
        }
    }
}
