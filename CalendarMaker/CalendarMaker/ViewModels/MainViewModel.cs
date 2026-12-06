using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using CalendarMaker.Models;
using CalendarMaker.Services;

namespace CalendarMaker.ViewModels
{
    /// <summary>
    /// メイン画面の状態とロジック。
    /// 設定を変えるプロパティはすべて、変更後に <see cref="BuildAllPages"/> でページを作り直す。
    /// </summary>
    public class MainViewModel : INotifyPropertyChanged
    {
        private readonly NationalHolidayService _holidayService = new();
        private readonly HolidayCacheService _holidayCache = new();

        /// <summary>取得済みの祝日すべて（キャッシュまたはネット）。表示範囲で絞って Settings.Holidays に入れる。</summary>
        private List<NationalHoliday> _allHolidays = new();

        // まとめて書き換える間、行の変更通知による同期・再構築を止める
        private bool _suspendSync;

        public MainViewModel()
        {
            ImageRows.CollectionChanged += ImageRows_CollectionChanged;
            for (int i = 0; i < CalendarSettings.MonthCount; i++) ImageRows.Add(new MonthImageRow());

            LoadHolidayCache();
            ApplyProject(CreateDefaultProject());
        }

        public CalendarSettings Settings { get; } = new();

        public ObservableCollection<PageViewModelBase> Pages { get; } = new();
        public ObservableCollection<MonthImageRow> ImageRows { get; } = new();

        // ------------------------------------------------------------------
        // 選択肢
        // ------------------------------------------------------------------

        public IReadOnlyList<NamedOption<PaperPreset>> PaperOptions { get; } =
            PageSpecInfo.All.Select(p => new NamedOption<PaperPreset>(p.Preset, p.Label)).ToList();

        public IReadOnlyList<NamedOption<string>> PaperSizeOptions { get; } = new[]
        {
            new NamedOption<string>("A4", "A4（210×297mm）"),
            new NamedOption<string>("A3", "A3（297×420mm）"),
            new NamedOption<string>("A5", "A5（148×210mm）"),
        };

        public IReadOnlyList<int> YearOptions { get; } = Enumerable.Range(DateTime.Now.Year - 2, 9).ToList();

        public IReadOnlyList<NamedOption<int>> MonthOptions { get; } =
            Enumerable.Range(1, 12).Select(m => new NamedOption<int>(m, $"{m}月")).ToList();

        public IReadOnlyList<NamedOption<StartWeekday>> StartWeekdayOptions { get; } = new[]
        {
            new NamedOption<StartWeekday>(StartWeekday.Sunday, "日曜日"),
            new NamedOption<StartWeekday>(StartWeekday.Monday, "月曜日"),
            new NamedOption<StartWeekday>(StartWeekday.Tuesday, "火曜日"),
            new NamedOption<StartWeekday>(StartWeekday.Wednesday, "水曜日"),
            new NamedOption<StartWeekday>(StartWeekday.Thursday, "木曜日"),
            new NamedOption<StartWeekday>(StartWeekday.Friday, "金曜日"),
            new NamedOption<StartWeekday>(StartWeekday.Saturday, "土曜日"),
        };

        public IReadOnlyList<NamedOption<MonthNameStyle>> MonthNameStyleOptions { get; } = new[]
        {
            new NamedOption<MonthNameStyle>(MonthNameStyle.English, "英語（January）"),
            new NamedOption<MonthNameStyle>(MonthNameStyle.JapaneseTraditional, "日本語・和風月名（睦月）"),
        };

        public IReadOnlyList<NamedOption<WeekdayStyle>> WeekdayStyleOptions { get; } = new[]
        {
            new NamedOption<WeekdayStyle>(WeekdayStyle.Japanese, "日本語（日 月 火…）"),
            new NamedOption<WeekdayStyle>(WeekdayStyle.English, "英語（SUN MON TUE…）"),
        };

        public IReadOnlyList<NamedOption<CoverLayoutType>> CoverLayoutOptions { get; } = new[]
        {
            new NamedOption<CoverLayoutType>(CoverLayoutType.Auto, "自動（横用紙 6×2 / 縦用紙 3×4）"),
            new NamedOption<CoverLayoutType>(CoverLayoutType.Grid6x2, "6 列 × 2 段"),
            new NamedOption<CoverLayoutType>(CoverLayoutType.Grid4x3, "4 列 × 3 段"),
            new NamedOption<CoverLayoutType>(CoverLayoutType.Grid3x4, "3 列 × 4 段"),
        };

        public IReadOnlyList<NamedOption<PortraitCoverStyle>> PortraitCoverStyleOptions { get; } = new[]
        {
            new NamedOption<PortraitCoverStyle>(PortraitCoverStyle.Gray, "グレー（見本「縦 (2)」）"),
            new NamedOption<PortraitCoverStyle>(PortraitCoverStyle.Red, "大きめ朱色タイトル（見本「縦 A3表紙」）"),
        };

        public IReadOnlyList<NamedOption<string>> ColorOptions { get; } = new[]
        {
            new NamedOption<string>("#E8779F", "ピンク"),
            new NamedOption<string>("#222222", "黒"),
            new NamedOption<string>("#555555", "グレー"),
            new NamedOption<string>("#C62828", "赤"),
            new NamedOption<string>("#EF6C00", "オレンジ"),
            new NamedOption<string>("#2E7D32", "緑"),
            new NamedOption<string>("#1565C0", "青"),
            new NamedOption<string>("#6A1B9A", "紫"),
            new NamedOption<string>("#8D6E63", "ブラウン"),
        };

        // ------------------------------------------------------------------
        // 基本設定
        // ------------------------------------------------------------------

        public PaperPreset Paper
        {
            get => Settings.Paper;
            set
            {
                if (Settings.Paper == value) return;
                Settings.Paper = value;
                foreach (var row in ImageRows) row.UseTall = IsLandscape;
                OnPropertyChanged();
                OnPropertyChanged(nameof(PaperSize));
                OnPropertyChanged(nameof(IsLandscape));
                OnPropertyChanged(nameof(IsPortrait));
                OnPropertyChanged(nameof(CropAspectText));
                Rebuild();
            }
        }

        /// <summary>用紙サイズ（"A3"/"A4"/"A5"）。向きはそのまま。</summary>
        public string PaperSize
        {
            get => Settings.PageSpec.SizeName;
            set { if (!string.IsNullOrEmpty(value)) Paper = PageSpecInfo.Compose(value, IsLandscape); }
        }

        /// <summary>横向き（写真左・カレンダー右）なら true。サイズはそのまま。</summary>
        public bool IsLandscape
        {
            get => Settings.PageSpec.IsLandscape;
            set => Paper = PageSpecInfo.Compose(PaperSize, value);
        }

        /// <summary>縦向き（写真上・カレンダー下）なら true。ラジオボタン用。</summary>
        public bool IsPortrait
        {
            get => !IsLandscape;
            set { if (value) IsLandscape = false; }
        }

        public string CropAspectText => IsLandscape ? "縦長 2:3" : "横長 3:2";

        public int StartYear
        {
            get => Settings.StartMonth.Year;
            set => SetStartMonth(value, Settings.StartMonth.Month);
        }

        public int StartMonthNumber
        {
            get => Settings.StartMonth.Month;
            set => SetStartMonth(Settings.StartMonth.Year, value);
        }

        private void SetStartMonth(int year, int month)
        {
            if (month is < 1 or > 12) return;
            var d = new DateOnly(year, month, 1);
            if (Settings.StartMonth == d) return;
            Settings.StartMonth = d;
            UpdateImageRowDates();
            OnPropertyChanged(nameof(StartYear));
            OnPropertyChanged(nameof(StartMonthNumber));
            OnPropertyChanged(nameof(PeriodText));
            OnPropertyChanged(nameof(CoverTitlePlaceholder));
            OnPropertyChanged(nameof(HolidayStatusText));
            Rebuild();
            EnsureHolidaysForPeriod();
        }

        public string PeriodText
        {
            get
            {
                var end = Settings.StartMonth.AddMonths(CalendarSettings.MonthCount - 1);
                return $"{Settings.StartMonth.Year}年{Settings.StartMonth.Month}月 〜 {end.Year}年{end.Month}月";
            }
        }

        public StartWeekday StartWeekday
        {
            get => Settings.StartWeekday;
            set { if (Settings.StartWeekday == value) return; Settings.StartWeekday = value; OnPropertyChanged(); Rebuild(); }
        }

        public MonthNameStyle MonthNameStyle
        {
            get => Settings.MonthNameStyle;
            set { if (Settings.MonthNameStyle == value) return; Settings.MonthNameStyle = value; OnPropertyChanged(); Rebuild(); }
        }

        public WeekdayStyle WeekdayStyle
        {
            get => Settings.WeekdayStyle;
            set { if (Settings.WeekdayStyle == value) return; Settings.WeekdayStyle = value; OnPropertyChanged(); Rebuild(); }
        }

        public bool ShowEra
        {
            get => Settings.ShowEra;
            set { if (Settings.ShowEra == value) return; Settings.ShowEra = value; OnPropertyChanged(); Rebuild(); }
        }

        // ------------------------------------------------------------------
        // 表紙
        // ------------------------------------------------------------------

        public bool CoverEnabled
        {
            get => Settings.CoverEnabled;
            set
            {
                if (Settings.CoverEnabled == value) return;
                Settings.CoverEnabled = value;
                OnPropertyChanged();
                Rebuild(selectCover: value);
            }
        }

        public string CoverTitle
        {
            get => Settings.CoverTitle;
            set { value ??= string.Empty; if (Settings.CoverTitle == value) return; Settings.CoverTitle = value; OnPropertyChanged(); Rebuild(selectCover: true); }
        }

        public string CoverTitlePlaceholder => $"{Settings.StartMonth.Year} Calendar";

        public string CoverSubtitle
        {
            get => Settings.CoverSubtitle;
            set { value ??= string.Empty; if (Settings.CoverSubtitle == value) return; Settings.CoverSubtitle = value; OnPropertyChanged(); Rebuild(selectCover: true); }
        }

        public string CoverTextColor
        {
            get => Settings.CoverTextColor;
            set
            {
                value = (value ?? string.Empty).Trim();
                if (value.Length == 0) value = CalendarSettings.AutoColor;
                if (Settings.CoverTextColor == value) return;
                Settings.CoverTextColor = value;
                if (!Settings.CoverUsesSampleColors) _lastManualCoverColor = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CoverUseSampleColors));
                OnPropertyChanged(nameof(CoverColorCode));
                Rebuild(selectCover: true);
            }
        }

        private string _lastManualCoverColor = "#E8779F";

        /// <summary>見本どおりの色（縦グレー＝#999D99、縦A3表紙＝朱色＋ピンク、横＝ピンク）にするなら true。</summary>
        public bool CoverUseSampleColors
        {
            get => Settings.CoverUsesSampleColors;
            set => CoverTextColor = value ? CalendarSettings.AutoColor : _lastManualCoverColor;
        }

        /// <summary>色コード欄。見本どおりのときは空。</summary>
        public string CoverColorCode
        {
            get => Settings.CoverUsesSampleColors ? string.Empty : Settings.CoverTextColor;
            set { if (!string.IsNullOrWhiteSpace(value)) CoverTextColor = value; else OnPropertyChanged(); }
        }

        public PortraitCoverStyle PortraitCoverStyle
        {
            get => Settings.PortraitCoverStyle;
            set { if (Settings.PortraitCoverStyle == value) return; Settings.PortraitCoverStyle = value; OnPropertyChanged(); Rebuild(selectCover: true); }
        }

        public CoverLayoutType CoverLayout
        {
            get => Settings.CoverLayout;
            set { if (Settings.CoverLayout == value) return; Settings.CoverLayout = value; OnPropertyChanged(); Rebuild(selectCover: true); }
        }

        // ------------------------------------------------------------------
        // ページ
        // ------------------------------------------------------------------

        private int _selectedPageIndex = -1;
        public int SelectedPageIndex
        {
            get => _selectedPageIndex;
            set
            {
                if (_selectedPageIndex != value)
                {
                    _selectedPageIndex = value;
                    OnPropertyChanged();
                }
                CurrentPage = value >= 0 && value < Pages.Count ? Pages[value] : null;
            }
        }

        private PageViewModelBase? _currentPage;
        public PageViewModelBase? CurrentPage
        {
            get => _currentPage;
            private set
            {
                if (ReferenceEquals(_currentPage, value)) return;
                _currentPage = value;
                OnPropertyChanged();
            }
        }

        public string OutputSummary
        {
            get
            {
                int n = Pages.Count;
                string what = Settings.CoverEnabled ? "表紙＋12か月" : "12か月（表紙なし）";
                return $"{what}　全 {n} ページ／{Settings.PageSpec.Label}";
            }
        }

        private void Rebuild(bool selectCover = false)
        {
            if (_suspendSync) return;
            BuildAllPages(selectCover);
        }

        /// <summary>設定からページを全部作り直す。見ていたページはなるべく保つ。</summary>
        public void BuildAllPages(bool selectCover = false)
        {
            SyncImageRowsToSettings();
            ApplyHolidayRange();

            var previous = CurrentPage;
            var pages = PageBuilder.BuildPages(Settings);

            Pages.Clear();
            foreach (var p in pages) Pages.Add(p);

            int target = 0;
            if (selectCover && Settings.CoverEnabled)
            {
                target = 0;
            }
            else if (previous is MonthPageViewModel pm)
            {
                int idx = Pages.ToList().FindIndex(p => p is MonthPageViewModel m && m.Year == pm.Year && m.Month == pm.Month);
                if (idx >= 0) target = idx;
                else target = Settings.CoverEnabled ? 1 : 0;
            }

            _selectedPageIndex = -1;
            SelectedPageIndex = Pages.Count == 0 ? -1 : Math.Min(target, Pages.Count - 1);
            OnPropertyChanged(nameof(OutputSummary));
        }

        /// <summary>月 index（開始月から 0〜11）のページを表示する。</summary>
        public void ShowMonthPage(int monthIndex)
        {
            int idx = monthIndex + (Settings.CoverEnabled ? 1 : 0);
            if (idx >= 0 && idx < Pages.Count) SelectedPageIndex = idx;
        }

        // ------------------------------------------------------------------
        // 月別画像
        // ------------------------------------------------------------------

        public void SetMonthImagesFromIndex(int startIndex, IEnumerable<string> imagePaths)
        {
            var paths = imagePaths
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => p.Trim())
                .Where(File.Exists)
                .Where(ImageLoader.IsSupportedExtension)
                .ToList();
            if (paths.Count == 0) return;

            startIndex = Math.Clamp(startIndex, 0, ImageRows.Count - 1);
            Batch(() =>
            {
                int index = startIndex;
                foreach (var path in paths)
                {
                    if (index >= ImageRows.Count) break;
                    ImageRows[index++].ImagePath = path;
                }
            });
            ShowMonthPage(startIndex);
        }

        /// <summary>行間の移動。移動先に画像があれば入れ替え。copy なら複製。</summary>
        public void MoveMonthImage(int fromIndex, int toIndex, bool copy)
        {
            if (fromIndex < 0 || fromIndex >= ImageRows.Count) return;
            if (toIndex < 0 || toIndex >= ImageRows.Count) return;
            if (fromIndex == toIndex) return;

            var from = ImageRows[fromIndex];
            if (!from.HasImage) return;
            var to = ImageRows[toIndex];

            Batch(() =>
            {
                var (fp, fc, ft) = (from.ImagePath, from.CropRect, from.CropRectTall);
                var (tp, tc, tt) = (to.ImagePath, to.CropRect, to.CropRectTall);

                to.ImagePath = fp; to.CropRect = fc; to.CropRectTall = ft;
                if (!copy)
                {
                    from.ImagePath = tp; from.CropRect = tc; from.CropRectTall = tt;
                }
            });
        }

        public void MoveImageUp(MonthImageRow row) => MoveMonthImageRow(row, -1);
        public void MoveImageDown(MonthImageRow row) => MoveMonthImageRow(row, +1);

        private void MoveMonthImageRow(MonthImageRow row, int delta)
        {
            int index = ImageRows.IndexOf(row);
            int target = index + delta;
            if (index < 0 || target < 0 || target >= ImageRows.Count) return;
            // 行（月）そのものは動かさず、画像だけを入れ替える
            var other = ImageRows[target];
            Batch(() =>
            {
                var (p, c, t) = (row.ImagePath, row.CropRect, row.CropRectTall);
                var (op, oc, ot) = (other.ImagePath, other.CropRect, other.CropRectTall);
                row.ImagePath = op; row.CropRect = oc; row.CropRectTall = ot;
                other.ImagePath = p; other.CropRect = c; other.CropRectTall = t;
            });
        }

        public void ClearMonthImage(int index)
        {
            if (index < 0 || index >= ImageRows.Count) return;
            ImageRows[index].ImagePath = string.Empty;
        }

        public void ClearAllImages()
        {
            Batch(() =>
            {
                foreach (var row in ImageRows) row.ImagePath = string.Empty;
            });
        }

        private void UpdateImageRowDates()
        {
            for (int i = 0; i < ImageRows.Count; i++)
            {
                ImageRows[i].MonthDate = Settings.StartMonth.AddMonths(i);
            }
        }

        private void SyncImageRowsToSettings()
        {
            for (int i = 0; i < CalendarSettings.MonthCount; i++)
            {
                var row = ImageRows[i];
                if (Settings.MonthImagePaths[i] != row.ImagePath) Settings.MonthImagePaths[i] = row.ImagePath;
                if (Settings.MonthImageCropRects[i] != row.CropRect) Settings.MonthImageCropRects[i] = row.CropRect;
                if (Settings.MonthImageCropRectsTall[i] != row.CropRectTall) Settings.MonthImageCropRectsTall[i] = row.CropRectTall;
            }
        }

        private void Batch(Action action)
        {
            bool previous = _suspendSync;
            _suspendSync = true;
            try
            {
                action();
            }
            finally
            {
                _suspendSync = previous;
            }
            if (!_suspendSync) BuildAllPages();
        }

        private void ImageRows_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.OldItems != null)
                foreach (MonthImageRow row in e.OldItems) row.PropertyChanged -= MonthImageRow_PropertyChanged;
            if (e.NewItems != null)
                foreach (MonthImageRow row in e.NewItems) row.PropertyChanged += MonthImageRow_PropertyChanged;
        }

        private void MonthImageRow_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (_suspendSync) return;
            if (e.PropertyName is nameof(MonthImageRow.ImagePath) or nameof(MonthImageRow.CropRect) or nameof(MonthImageRow.CropRectTall))
            {
                BuildAllPages();
            }
        }

        // ------------------------------------------------------------------
        // 記念日
        // ------------------------------------------------------------------

        private Anniversary? _selectedAnniversary;
        public Anniversary? SelectedAnniversary
        {
            get => _selectedAnniversary;
            set { _selectedAnniversary = value; OnPropertyChanged(); }
        }

        public Anniversary? AddAnniversary(DateTime date, string label, bool yearly)
        {
            if (string.IsNullOrWhiteSpace(label)) return null;
            var item = new Anniversary { Date = DateOnly.FromDateTime(date), Label = label.Trim(), IsYearly = yearly };
            Settings.Anniversaries.Add(item);
            SortAnniversaries();
            BuildAllPages();
            return item;
        }

        public void UpdateAnniversary(Anniversary target, DateTime date, string label, bool yearly)
        {
            if (string.IsNullOrWhiteSpace(label)) return;
            int index = Settings.Anniversaries.IndexOf(target);
            if (index < 0) return;

            // DataGrid に変更を伝えるため差し替える
            var updated = new Anniversary { Date = DateOnly.FromDateTime(date), Label = label.Trim(), IsYearly = yearly };
            Settings.Anniversaries[index] = updated;
            SortAnniversaries();
            SelectedAnniversary = updated;
            BuildAllPages();
        }

        public void RemoveAnniversary(Anniversary target)
        {
            if (Settings.Anniversaries.Remove(target))
            {
                SelectedAnniversary = null;
                BuildAllPages();
            }
        }

        private void SortAnniversaries()
        {
            // 毎年のものを先に月日順、その後に日付指定のものを日付順
            var sorted = Settings.Anniversaries
                .OrderBy(a => a.IsYearly ? 0 : 1)
                .ThenBy(a => a.IsYearly ? new DateOnly(2000, a.Date.Month, a.Date.Day) : a.Date)
                .ThenBy(a => a.Label, StringComparer.CurrentCulture)
                .ToList();
            for (int i = 0; i < sorted.Count; i++)
            {
                int cur = Settings.Anniversaries.IndexOf(sorted[i]);
                if (cur != i) Settings.Anniversaries.Move(cur, i);
            }
        }

        // ------------------------------------------------------------------
        // 祝日
        // ------------------------------------------------------------------

        public bool ShowHolidays
        {
            get => Settings.ShowHolidays;
            set { if (Settings.ShowHolidays == value) return; Settings.ShowHolidays = value; OnPropertyChanged(); Rebuild(); }
        }

        public DateTimeOffset? HolidaysLastFetched => Settings.HolidaysLastFetched;
        public DateTimeOffset? HolidaysSourceLastModified => Settings.HolidaysSourceLastModified;

        public string HolidayStatusText
        {
            get
            {
                if (_allHolidays.Count == 0) return "祝日データがありません。「祝日を更新」を押してください（インターネット接続が必要）。";
                var have = _allHolidays.Select(h => h.Date.Year).ToHashSet();
                var min = have.Min();
                var max = have.Max();
                // 警告はカレンダーの期間の年だけで判定（翌月頭の月外の日だけが入る年は対象外）
                var lacking = Enumerable.Range(Settings.StartMonth.Year, Settings.EndMonthLastDay.Year - Settings.StartMonth.Year + 1)
                    .Where(y => !have.Contains(y)).ToList();
                string warn = lacking.Count > 0
                    ? $"\n※ {string.Join("・", lacking)} 年の祝日データがまだ取得元にありません（その年の祝日は入りません）。"
                    : string.Empty;
                return $"{min}〜{max} 年の祝日データを使用中。{warn}";
            }
        }

        private void LoadHolidayCache()
        {
            var cache = _holidayCache.TryLoad();
            if (cache is null) return;

            _allHolidays = cache.Holidays.Select(h => new NationalHoliday(h.Date, h.Label)).ToList();
            Settings.HolidaysLastFetched = cache.LastFetched;
            Settings.HolidaysSourceLastModified = cache.SourceLastModified;
        }

        /// <summary>取得済み祝日から、表示範囲（前後の月外の日を含む）の分を Settings.Holidays に入れる。</summary>
        private void ApplyHolidayRange()
        {
            var from = Settings.StartMonth.AddDays(-7);
            var to = Settings.EndMonthLastDay.AddDays(14);

            var list = _allHolidays
                .Where(h => h.Date >= from && h.Date <= to)
                .OrderBy(h => h.Date)
                .Select(h => new Anniversary
                {
                    Date = h.Date,
                    Label = h.Name.Contains("振替休日", StringComparison.Ordinal) ? "振替休日" : h.Name,
                    IsManagedHoliday = true
                })
                .ToList();

            bool same = list.Count == Settings.Holidays.Count
                && list.Zip(Settings.Holidays).All(p => p.First.Date == p.Second.Date && p.First.Label == p.Second.Label);
            if (same) return;

            Settings.Holidays.Clear();
            foreach (var h in list) Settings.Holidays.Add(h);
        }

        /// <summary>
        /// 祝日をネットから取り直す。成功したらキャッシュにも保存する。
        /// suppressErrors=true（起動時）は失敗しても例外を出さず false を返す。
        /// </summary>
        public async Task<bool> RefreshHolidaysAsync(bool suppressErrors = true, CancellationToken cancellationToken = default)
        {
            _refreshing = true;
            try
            {
                // date.json（前年〜翌年）＋ カレンダーの期間（前後の月外の日を含む）の年を年別データから取る。
                // データは数 KB なので毎回取り直す（条件付き取得だと、古い形式のキャッシュが更新されないため）。
                var result = await _holidayService.FetchForYearsAsync(NeededHolidayYears(), cancellationToken);
                if (result.Holidays.Count == 0) throw new InvalidOperationException("祝日データが空でした。");

                // 今回取った年は置き換え、それ以外の年は前に保存したものを残す
                var fetchedYears = result.CoveredYears.ToHashSet();
                _allHolidays = _allHolidays
                    .Where(h => !fetchedYears.Contains(h.Date.Year))
                    .Concat(result.Holidays)
                    .OrderBy(h => h.Date)
                    .ToList();
                _missingYears.Clear();
                foreach (int y in result.MissingYears) _missingYears.Add(y);
                Settings.HolidaysSourceLastModified = result.LastModified;

                Settings.HolidaysLastFetched = DateTimeOffset.Now;

                await _holidayCache.TrySaveAsync(new HolidayCacheDto(
                    Settings.HolidaysSourceLastModified,
                    Settings.HolidaysLastFetched,
                    _allHolidays.Count > 0 ? _allHolidays.Min(h => h.Date) : null,
                    _allHolidays.Count > 0 ? _allHolidays.Max(h => h.Date) : null,
                    _allHolidays.Select(h => new HolidayItemDto(h.Date, h.Name)).ToList()), cancellationToken);

                OnPropertyChanged(nameof(HolidaysLastFetched));
                OnPropertyChanged(nameof(HolidaysSourceLastModified));
                OnPropertyChanged(nameof(HolidayStatusText));
                BuildAllPages();
                return true;
            }
            catch (OperationCanceledException) when (!suppressErrors)
            {
                throw;
            }
            catch when (suppressErrors)
            {
                // 起動時の取得失敗は無視して、キャッシュ（あれば）で続ける
                return false;
            }
            finally
            {
                _refreshing = false;
            }
        }

        private bool _refreshing;

        /// <summary>取得元にまだデータが無かった年（同じ起動中に何度も取りに行かないため）。</summary>
        private readonly HashSet<int> _missingYears = new();

        /// <summary>カレンダーに出る日付（前月末・翌月頭の月外の日を含む）の年。</summary>
        private IEnumerable<int> NeededHolidayYears()
        {
            int from = Settings.StartMonth.AddDays(-7).Year;
            int to = Settings.EndMonthLastDay.AddDays(14).Year;
            return Enumerable.Range(from, to - from + 1);
        }

        /// <summary>
        /// 期間を変えて、祝日データの無い年が入ったら裏で取りに行く（失敗しても黙って続ける）。
        /// 取得元にまだ無い年は、同じ起動中には取りに行き直さない。
        /// </summary>
        private async void EnsureHolidaysForPeriod()
        {
            if (_refreshing) return;
            var have = _allHolidays.Select(h => h.Date.Year).ToHashSet();
            if (NeededHolidayYears().All(y => have.Contains(y) || _missingYears.Contains(y))) return;
            try { await RefreshHolidaysAsync(suppressErrors: true); }
            catch { /* 取得できなくても、手元のデータで続ける */ }
        }

        // ------------------------------------------------------------------
        // プロジェクト（設定）の保存・読み込み
        // ------------------------------------------------------------------

        private string? _currentFilePath;
        public string? CurrentFilePath
        {
            get => _currentFilePath;
            private set
            {
                _currentFilePath = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(WindowTitle));
            }
        }

        public string WindowTitle => CurrentFilePath is null
            ? "Calendar Maker"
            : $"Calendar Maker - {Path.GetFileName(CurrentFilePath)}";

        public void NewProject()
        {
            ApplyProject(CreateDefaultProject());
            CurrentFilePath = null;
        }

        public void SaveProject(string path)
        {
            SyncImageRowsToSettings();
            ProjectStore.Save(path, Settings);
            CurrentFilePath = path;
        }

        /// <summary>読み込む。見つからなかった画像ファイルの一覧を返す。</summary>
        public IReadOnlyList<string> LoadProject(string path, bool rememberPath = true)
        {
            var data = ProjectStore.Load(path);
            var missing = ApplyProject(data);
            if (rememberPath)
            {
                CurrentFilePath = path;
                // 開いたファイルの期間に祝日データの無い年があれば取りに行く
                // （起動時の前回状態の復元では、直後に画面側が祝日を取り直すので不要）
                EnsureHolidaysForPeriod();
            }
            OnPropertyChanged(nameof(HolidayStatusText));
            return missing;
        }

        public void SaveLastSession()
        {
            try
            {
                SyncImageRowsToSettings();
                ProjectStore.Save(ProjectStore.LastSessionPath, Settings);
            }
            catch
            {
                // 自動保存の失敗で終了を妨げない
            }
        }

        public bool TryRestoreLastSession()
        {
            try
            {
                if (!File.Exists(ProjectStore.LastSessionPath)) return false;
                LoadProject(ProjectStore.LastSessionPath, rememberPath: false);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static ProjectData CreateDefaultProject()
        {
            var d = new CalendarSettings();
            return new ProjectData
            {
                StartYear = d.StartMonth.Year,
                StartMonth = d.StartMonth.Month,
                StartWeekday = d.StartWeekday,
                Paper = d.Paper,
                MonthNameStyle = d.MonthNameStyle,
                WeekdayStyle = d.WeekdayStyle,
                ShowEra = d.ShowEra,
                ShowHolidays = d.ShowHolidays,
                CoverEnabled = d.CoverEnabled,
                CoverTitle = d.CoverTitle,
                CoverSubtitle = d.CoverSubtitle,
                CoverTextColor = d.CoverTextColor,
                PortraitCoverStyle = d.PortraitCoverStyle,
                CoverLayout = d.CoverLayout
            };
        }

        private IReadOnlyList<string> ApplyProject(ProjectData data)
        {
            var missing = new List<string>();

            Batch(() =>
            {
                int month = Math.Clamp(data.StartMonth, 1, 12);
                int year = Math.Clamp(data.StartYear, 1900, 2999);
                Settings.StartMonth = new DateOnly(year, month, 1);
                Settings.StartWeekday = data.StartWeekday;
                Settings.Paper = data.Paper;
                Settings.MonthNameStyle = data.MonthNameStyle;
                Settings.WeekdayStyle = data.WeekdayStyle;
                Settings.ShowEra = data.ShowEra;
                Settings.ShowHolidays = data.ShowHolidays;
                Settings.CoverEnabled = data.CoverEnabled;
                Settings.CoverTitle = data.CoverTitle ?? string.Empty;
                Settings.CoverSubtitle = data.CoverSubtitle ?? string.Empty;
                // 空や旧版の既定色（#E8779F）は「見本どおり」として読む
                Settings.CoverTextColor = string.IsNullOrWhiteSpace(data.CoverTextColor)
                    || string.Equals(data.CoverTextColor.Trim(), "#E8779F", StringComparison.OrdinalIgnoreCase)
                    ? CalendarSettings.AutoColor : data.CoverTextColor.Trim();
                Settings.PortraitCoverStyle = Enum.IsDefined(data.PortraitCoverStyle) ? data.PortraitCoverStyle : PortraitCoverStyle.Gray;
                Settings.CoverLayout = data.CoverLayout;

                Settings.Anniversaries.Clear();
                foreach (var a in data.Anniversaries ?? new List<AnniversaryData>())
                {
                    if (string.IsNullOrWhiteSpace(a.Label)) continue;
                    Settings.Anniversaries.Add(new Anniversary { Date = a.Date, Label = a.Label.Trim(), IsYearly = a.Yearly });
                }
                SortAnniversaries();

                for (int i = 0; i < ImageRows.Count; i++)
                {
                    var row = ImageRows[i];
                    row.UseTall = Settings.PageSpec.IsLandscape;
                    var img = data.Images is not null && i < data.Images.Count ? data.Images[i] : null;
                    var path = img?.Path ?? string.Empty;

                    row.ImagePath = path; // 切り抜きは既定に戻る
                    if (img is null || string.IsNullOrEmpty(path)) continue;

                    if (!File.Exists(path)) missing.Add(path);
                    if (ProjectStore.ToRect(img.Crop) is { } crop) row.CropRect = crop;
                    if (ProjectStore.ToRect(img.CropTall) is { } tall) row.CropRectTall = tall;
                }

                UpdateImageRowDates();
            });

            SelectedAnniversary = null;
            OnPropertyChanged(string.Empty); // すべてのプロパティを再読込させる
            return missing;
        }

        // ------------------------------------------------------------------

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
