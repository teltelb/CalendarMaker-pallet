using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace CalendarMaker.ViewModels
{
    /// <summary>
    /// 表紙の表示データ。位置と大きさはすべてデザインサイズ上の DIP（絶対配置）。
    /// 配置の計算は <see cref="Services.CoverLayoutBuilder"/> が行う。
    /// </summary>
    public class CoverPageViewModel : PageViewModelBase
    {
        public override string DisplayName => "表紙";

        public string Title { get; init; } = string.Empty;
        public string Subtitle { get; init; } = string.Empty;

        /// <summary>Freeze 済み（PDF 出力スレッドからも使う）。</summary>
        public Brush TitleBrush { get; init; } = Brushes.Black;
        public Brush SubtitleBrush { get; init; } = Brushes.Black;
        public Brush MarkBrush { get; init; } = Brushes.Gray;

        public IReadOnlyList<CoverDecorLineViewModel> DecorLines { get; init; } = new List<CoverDecorLineViewModel>();
        public IReadOnlyList<CoverTileViewModel> Tiles { get; init; } = new List<CoverTileViewModel>();

        /// <summary>タイトル・サブタイトルの枠（幅はページ幅）の左端。見本どおり中心をずらすために使う。</summary>
        public double TitleLeft { get; init; }
        public double SubtitleLeft { get; init; }

        public double TitleTop { get; init; }
        public double TitleBoxHeight { get; init; }
        public double TitleFontSize { get; init; }

        public double SubtitleTop { get; init; }
        public double SubtitleBoxHeight { get; init; }
        public double SubtitleFontSize { get; init; }
    }

    public class CoverDecorLineViewModel
    {
        public double X1 { get; init; }
        public double X2 { get; init; }
        public double Y { get; init; }
        public double StrokeThickness { get; init; }
    }

    public class CoverTileViewModel
    {
        public string ImagePath { get; init; } = string.Empty;

        /// <summary>タイルの縦横比に合わせ済みの切り抜き。</summary>
        public Rect ImageCropRect { get; init; } = new(0, 0, 1, 1);

        public string Label { get; init; } = string.Empty;

        public double X { get; init; }
        public double Y { get; init; }
        public double W { get; init; }
        public double H { get; init; }
    }
}
