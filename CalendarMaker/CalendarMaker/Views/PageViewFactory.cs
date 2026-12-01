using System;
using System.Windows;
using CalendarMaker.ViewModels;

namespace CalendarMaker.Views
{
    /// <summary>
    /// ページの VM に合う View を作る。プレビュー・PDF・印刷で共通に使う。
    /// View は常にデザインサイズ（A4 縦/横の DIP）で作られる。
    /// </summary>
    public static class PageViewFactory
    {
        public static FrameworkElement Create(PageViewModelBase vm, double pixelsPerDip, bool isPreview)
        {
            FrameworkElement view = vm switch
            {
                CoverPageViewModel => new CoverPageView(),
                MonthPageViewModel when vm.Spec.IsLandscape => new MonthPageLandscapeView(),
                MonthPageViewModel => new MonthPageView(),
                _ => throw new NotSupportedException(vm.GetType().Name)
            };

            ImageRender.SetPixelsPerDip(view, pixelsPerDip);
            ImageRender.SetIsPreview(view, isPreview);
            view.DataContext = vm;
            view.Width = vm.DesignDipW;
            view.Height = vm.DesignDipH;
            // 画面プレビューは画素に揃えてくっきり見せる。
            // PDF・印刷は 1 DIP 単位に丸めると見本の座標から最大 0.5 DIP ずれるので、丸めない。
            view.UseLayoutRounding = isPreview;
            view.SnapsToDevicePixels = isPreview;
            return view;
        }

        /// <summary>デザインサイズで Measure / Arrange まで済ませる（画面外で描画するとき用）。</summary>
        public static FrameworkElement CreateArranged(PageViewModelBase vm, double pixelsPerDip)
        {
            var view = Create(vm, pixelsPerDip, isPreview: false);
            var size = new Size(vm.DesignDipW, vm.DesignDipH);
            view.Measure(size);
            view.Arrange(new Rect(size));
            view.UpdateLayout();
            return view;
        }
    }
}
