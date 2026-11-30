using System.Collections.Generic;
using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Markup;
using CalendarMaker.Models;
using CalendarMaker.ViewModels;
using CalendarMaker.Views;

namespace CalendarMaker.Services
{
    /// <summary>
    /// プリンタへ印刷する。全ページを1つの印刷ジョブにまとめ、
    /// 用紙サイズと向きを設定から初期指定し、各ページを印刷可能範囲に収まるよう拡大縮小する。
    /// </summary>
    public static class Printer
    {
        /// <returns>印刷を実行したら true（キャンセルなら false）</returns>
        public static bool Print(IList<PageViewModelBase> pages)
        {
            if (pages.Count == 0) return false;
            var spec = pages[0].Spec;

            var dlg = new PrintDialog { UserPageRangeEnabled = false };
            try
            {
                dlg.PrintTicket.PageOrientation = spec.IsLandscape ? PageOrientation.Landscape : PageOrientation.Portrait;
                dlg.PrintTicket.PageMediaSize = new PageMediaSize(spec.Preset switch
                {
                    PaperPreset.A3Portrait or PaperPreset.A3Landscape => PageMediaSizeName.ISOA3,
                    PaperPreset.A5Portrait or PaperPreset.A5Landscape => PageMediaSizeName.ISOA5,
                    _ => PageMediaSizeName.ISOA4
                });
            }
            catch
            {
                // プリンタによっては指定できない。ダイアログで選んでもらう。
            }

            if (dlg.ShowDialog() != true) return false;

            double areaW = dlg.PrintableAreaWidth;
            double areaH = dlg.PrintableAreaHeight;

            var doc = new FixedDocument();
            doc.DocumentPaginator.PageSize = new Size(areaW, areaH);

            foreach (var vm in pages)
            {
                var view = PageViewFactory.Create(vm, PageSpec.PrintPixelsPerDip, isPreview: false);
                var box = new Viewbox
                {
                    Width = areaW,
                    Height = areaH,
                    Stretch = System.Windows.Media.Stretch.Uniform,
                    Child = view
                };

                var page = new FixedPage { Width = areaW, Height = areaH };
                page.Children.Add(box);
                page.Measure(new Size(areaW, areaH));
                page.Arrange(new Rect(0, 0, areaW, areaH));
                page.UpdateLayout();

                var content = new PageContent();
                ((IAddChild)content).AddChild(page);
                doc.Pages.Add(content);
            }

            dlg.PrintDocument(doc.DocumentPaginator, "Calendar Maker");
            return true;
        }
    }
}
