using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;

namespace CalendarMaker.Models
{
    // System.DayOfWeek と同じ数値。キャストで相互変換できる。
    public enum StartWeekday { Sunday = 0, Monday, Tuesday, Wednesday, Thursday, Friday, Saturday }

    /// <summary>カレンダーに表示する記念日（または祝日）。</summary>
    public class Anniversary
    {
        public DateOnly Date { get; set; }
        public string Label { get; set; } = string.Empty;

        /// <summary>true なら毎年同じ月日に表示する（誕生日など）。</summary>
        public bool IsYearly { get; set; }

        /// <summary>祝日データから取り込んだものなら true。</summary>
        public bool IsManagedHoliday { get; set; }

        public string DateText => IsYearly ? $"毎年 {Date.Month}/{Date.Day}" : Date.ToString("yyyy-MM-dd");

        public override string ToString() => $"{DateText}: {Label}";
    }

    /// <summary>
    /// アプリ全体の状態。プロジェクトファイルへの保存・読み込みもこのクラスの内容が対象。
    /// </summary>
    public class CalendarSettings
    {
        public const int MonthCount = 12;
        private static readonly Rect FullRect = new(0, 0, 1, 1);

        // ---- 基本 ----
        public DateOnly StartMonth { get; set; } = new(DateTime.Now.Year + (DateTime.Now.Month >= 10 ? 1 : 0), 1, 1);
        public StartWeekday StartWeekday { get; set; } = StartWeekday.Sunday;
        public PaperPreset Paper { get; set; } = PaperPreset.A4Portrait;
        public MonthNameStyle MonthNameStyle { get; set; } = MonthNameStyle.English;
        public WeekdayStyle WeekdayStyle { get; set; } = WeekdayStyle.Japanese;
        public bool ShowEra { get; set; } = true;

        // ---- 表紙 ----
        public bool CoverEnabled { get; set; } = true;
        /// <summary>空なら「{開始年} Calendar」を表示。</summary>
        public string CoverTitle { get; set; } = string.Empty;
        public string CoverSubtitle { get; set; } = string.Empty;
        /// <summary>"auto" なら見本どおりの色（タイトルとサブタイトルで違うこともある）。それ以外は #RRGGBB で両方に使う。</summary>
        public string CoverTextColor { get; set; } = AutoColor;
        public PortraitCoverStyle PortraitCoverStyle { get; set; } = PortraitCoverStyle.Gray;

        public const string AutoColor = "auto";
        public bool CoverUsesSampleColors => string.Equals(CoverTextColor, AutoColor, System.StringComparison.OrdinalIgnoreCase);
        public CoverLayoutType CoverLayout { get; set; } = CoverLayoutType.Auto;

        // ---- 祝日・記念日 ----
        public bool ShowHolidays { get; set; } = true;
        public ObservableCollection<Anniversary> Anniversaries { get; } = new();
        /// <summary>表示範囲に入る祝日（取得データから絞り込んだもの）。</summary>
        public ObservableCollection<Anniversary> Holidays { get; } = new();

        public DateTimeOffset? HolidaysLastFetched { get; set; }
        public DateTimeOffset? HolidaysSourceLastModified { get; set; }

        // ---- 月別画像（開始月からの順番 0〜11） ----
        public ObservableCollection<string> MonthImagePaths { get; } = new(Enumerable.Repeat(string.Empty, MonthCount));
        /// <summary>横長 3:2 用の切り抜き（縦レイアウトの写真）。0〜1 の割合。</summary>
        public ObservableCollection<Rect> MonthImageCropRects { get; } = new(Enumerable.Repeat(FullRect, MonthCount));
        /// <summary>縦長 2:3 用の切り抜き（横レイアウトの写真）。0〜1 の割合。</summary>
        public ObservableCollection<Rect> MonthImageCropRectsTall { get; } = new(Enumerable.Repeat(FullRect, MonthCount));

        public PageSpecInfo PageSpec => PageSpecInfo.Get(Paper);

        public DateOnly EndMonthLastDay => StartMonth.AddMonths(MonthCount).AddDays(-1);
    }
}
