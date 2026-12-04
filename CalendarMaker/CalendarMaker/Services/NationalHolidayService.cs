using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace CalendarMaker.Services
{
    public sealed class NationalHolidayService
    {
        private static readonly Uri DataUri = new("https://holidays-jp.github.io/api/v1/date.json");
        private static readonly HttpClient Http = CreateClient();

        private static HttpClient CreateClient()
        {
            return new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(10)
            };
        }

        public async Task<HolidayFetchResult> FetchHolidaysAsync(
            int startYear,
            int endYear,
            DateTimeOffset? lastModified = null,
            CancellationToken cancellationToken = default)
        {
            if (startYear > endYear)
            {
                (startYear, endYear) = (endYear, startYear);
            }

            using var request = new HttpRequestMessage(HttpMethod.Get, DataUri);
            if (lastModified.HasValue)
            {
                request.Headers.IfModifiedSince = lastModified.Value.UtcDateTime;
            }

            using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.NotModified)
            {
                return new HolidayFetchResult(Array.Empty<NationalHoliday>(), lastModified, true);
            }

            response.EnsureSuccessStatusCode();

            var newLastModified = response.Content.Headers.LastModified ?? response.Headers.Date;

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);

            var results = new List<NationalHoliday>();

            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (!DateTime.TryParseExact(property.Name, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
                {
                    continue;
                }

                if (dt.Year < startYear || dt.Year > endYear) continue;

                var name = property.Value.GetString();
                if (string.IsNullOrWhiteSpace(name)) continue;

                results.Add(new NationalHoliday(DateOnly.FromDateTime(dt), name.Trim()));
            }

            results.Sort(NationalHolidayComparer.Instance);
            return new HolidayFetchResult(results, newLastModified, false);
        }

        /// <summary>
        /// 祝日を取得する。date.json（前年〜翌年の 3 年分）に加えて、<paramref name="years"/> のうち
        /// そこに含まれない年を年別のデータ（/api/v1/{年}/date.json）から取る。
        /// 年別データがまだ無い年（404）は <see cref="HolidayYearsResult.MissingYears"/> に入れて続ける。
        /// それ以外の失敗（接続できない等）は例外。
        /// </summary>
        public async Task<HolidayYearsResult> FetchForYearsAsync(IEnumerable<int> years, CancellationToken cancellationToken = default)
        {
            var baseResult = await FetchHolidaysAsync(1900, 2999, null, cancellationToken).ConfigureAwait(false);
            var all = new List<NationalHoliday>(baseResult.Holidays);
            var covered = new HashSet<int>();
            foreach (var h in all) covered.Add(h.Date.Year);

            var missing = new List<int>();
            foreach (int year in new SortedSet<int>(years))
            {
                if (covered.Contains(year)) continue;

                var uri = new Uri($"https://holidays-jp.github.io/api/v1/{year}/date.json");
                using var response = await Http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    missing.Add(year);
                    continue;
                }
                response.EnsureSuccessStatusCode();

                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
                using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
                int before = all.Count;
                foreach (var property in document.RootElement.EnumerateObject())
                {
                    if (!DateTime.TryParseExact(property.Name, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt)) continue;
                    if (dt.Year != year) continue;
                    var name = property.Value.GetString();
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    all.Add(new NationalHoliday(DateOnly.FromDateTime(dt), name.Trim()));
                }
                if (all.Count == before) missing.Add(year);
                else covered.Add(year);
            }

            all.Sort(NationalHolidayComparer.Instance);
            return new HolidayYearsResult(all, covered, missing, baseResult.LastModified);
        }

        private sealed class NationalHolidayComparer : IComparer<NationalHoliday>
        {
            public static NationalHolidayComparer Instance { get; } = new();

            public int Compare(NationalHoliday? x, NationalHoliday? y)
            {
                if (ReferenceEquals(x, y)) return 0;
                if (x is null) return -1;
                if (y is null) return 1;

                int cmp = x.Date.CompareTo(y.Date);
                if (cmp != 0) return cmp;
                return string.CompareOrdinal(x.Name, y.Name);
            }
        }
    }

    public sealed record NationalHoliday(DateOnly Date, string Name);

    public sealed record HolidayFetchResult(IReadOnlyList<NationalHoliday> Holidays, DateTimeOffset? LastModified, bool NotModified);

    /// <param name="Holidays">取得できた祝日すべて（日付順）</param>
    /// <param name="CoveredYears">祝日データがあった年</param>
    /// <param name="MissingYears">頼んだが取得元にまだデータが無かった年</param>
    public sealed record HolidayYearsResult(
        IReadOnlyList<NationalHoliday> Holidays,
        IReadOnlyCollection<int> CoveredYears,
        IReadOnlyList<int> MissingYears,
        DateTimeOffset? LastModified);
}

