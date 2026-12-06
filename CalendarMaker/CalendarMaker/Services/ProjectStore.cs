using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using CalendarMaker.Models;

namespace CalendarMaker.Services
{
    /// <summary>
    /// 設定（プロジェクト）の保存と読み込み。JSON 形式。
    /// 祝日は保存しない（祝日キャッシュ／ネットから取り直す）。
    /// </summary>
    public static class ProjectStore
    {
        public const string FileExtension = ".calmaker.json";
        public const string FileFilter = "カレンダー設定 (*.calmaker.json)|*.calmaker.json|JSON (*.json)|*.json|すべて|*.*";

        private static readonly JsonSerializerOptions Options = new()
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() }
        };

        /// <summary>終了時の自動保存先。次回起動時に復元する。</summary>
        public static string LastSessionPath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CalendarMaker", "last-session" + FileExtension);

        public static void Save(string path, CalendarSettings s)
        {
            var data = new ProjectData
            {
                StartYear = s.StartMonth.Year,
                StartMonth = s.StartMonth.Month,
                StartWeekday = s.StartWeekday,
                Paper = s.Paper,
                MonthNameStyle = s.MonthNameStyle,
                WeekdayStyle = s.WeekdayStyle,
                ShowEra = s.ShowEra,
                ShowHolidays = s.ShowHolidays,
                CoverEnabled = s.CoverEnabled,
                CoverTitle = s.CoverTitle,
                CoverSubtitle = s.CoverSubtitle,
                CoverTextColor = s.CoverTextColor,
                PortraitCoverStyle = s.PortraitCoverStyle,
                CoverLayout = s.CoverLayout,
                Images = Enumerable.Range(0, CalendarSettings.MonthCount).Select(i => new MonthImageData
                {
                    Path = s.MonthImagePaths[i],
                    Crop = ToArray(s.MonthImageCropRects[i]),
                    CropTall = ToArray(s.MonthImageCropRectsTall[i])
                }).ToList(),
                Anniversaries = s.Anniversaries.Select(a => new AnniversaryData
                {
                    Date = a.Date,
                    Label = a.Label,
                    Yearly = a.IsYearly
                }).ToList()
            };

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(data, Options));
            File.Move(tmp, path, overwrite: true);
        }

        public static ProjectData Load(string path)
        {
            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<ProjectData>(json, Options)
                ?? throw new InvalidDataException("設定ファイルの内容が読めません。");
        }

        private static double[] ToArray(Rect r) => new[] { r.X, r.Y, r.Width, r.Height };

        public static Rect? ToRect(double[]? a)
            => a is { Length: 4 } ? CropMath.Clamp(new Rect(a[0], a[1], a[2], a[3])) : null;
    }

    public sealed class ProjectData
    {
        public int Version { get; set; } = 1;
        public int StartYear { get; set; } = DateTime.Now.Year;
        public int StartMonth { get; set; } = 1;
        public StartWeekday StartWeekday { get; set; }
        public PaperPreset Paper { get; set; }
        public MonthNameStyle MonthNameStyle { get; set; }
        public WeekdayStyle WeekdayStyle { get; set; }
        public bool ShowEra { get; set; } = true;
        public bool ShowHolidays { get; set; } = true;
        public bool CoverEnabled { get; set; } = true;
        public string CoverTitle { get; set; } = string.Empty;
        public string CoverSubtitle { get; set; } = string.Empty;
        public string CoverTextColor { get; set; } = CalendarSettings.AutoColor;
        public PortraitCoverStyle PortraitCoverStyle { get; set; }
        public CoverLayoutType CoverLayout { get; set; }
        public List<MonthImageData> Images { get; set; } = new();
        public List<AnniversaryData> Anniversaries { get; set; } = new();
    }

    public sealed class MonthImageData
    {
        public string Path { get; set; } = string.Empty;
        public double[]? Crop { get; set; }
        public double[]? CropTall { get; set; }
    }

    public sealed class AnniversaryData
    {
        public DateOnly Date { get; set; }
        public string Label { get; set; } = string.Empty;
        public bool Yearly { get; set; }
    }
}
