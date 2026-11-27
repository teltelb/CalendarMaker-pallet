using CalendarMaker.Models;

namespace CalendarMaker.ViewModels
{
    /// <summary>
    /// 1ページ分の表示データの共通部分（表紙・月ページ）。
    /// ページの VM は作ったら変更しない。設定が変わったら作り直す。
    /// </summary>
    public abstract class PageViewModelBase
    {
        public PageSpecInfo Spec { get; init; } = PageSpecInfo.A4Portrait;

        public double DesignDipW => Spec.DesignDipW;
        public double DesignDipH => Spec.DesignDipH;

        /// <summary>ページ選択コンボに出す名前。</summary>
        public abstract string DisplayName { get; }
    }
}
