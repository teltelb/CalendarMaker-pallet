using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CalendarMaker.ViewModels;
using CalendarMaker.Views;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace CalendarMaker.Services
{
    /// <summary>
    /// PDF 出力。各ページを WPF で 300dpi の画像に描画し、用紙サイズの PDF ページへ1枚ずつ貼る。
    /// WPF の部品を作るため、STA スレッドから呼ぶこと（UI スレッドでなくてよい）。
    /// </summary>
    public static class PdfExporter
    {
        public static void Export(IList<PageViewModelBase> pages, string filePath, IProgress<int>? progress = null, CancellationToken token = default)
        {
            if (pages.Count == 0) throw new InvalidOperationException("出力するページがありません。");

            var spec = pages[0].Spec;
            int dpi = PageSpec.PdfDpi;
            int pxW = spec.PixelWidth(dpi);
            int pxH = spec.PixelHeight(dpi);

            var images = new List<byte[]>(pages.Count);
            for (int i = 0; i < pages.Count; i++)
            {
                token.ThrowIfCancellationRequested();
                images.Add(RenderPage(pages[i], pxW, pxH));
                progress?.Report((i + 1) * 90 / pages.Count);
            }

            token.ThrowIfCancellationRequested();

            var doc = Document.Create(container =>
            {
                foreach (var img in images)
                {
                    container.Page(page =>
                    {
                        page.Size((float)spec.WidthMm, (float)spec.HeightMm, Unit.Millimetre);
                        page.Margin(0);
                        // ページ画像は 300dpi の JPEG として作ってあるので、再圧縮・再サンプリングせずそのまま埋め込む
                        page.Content().Image(img).FitArea().UseOriginalImage();
                    });
                }
            });

            try
            {
                doc.GeneratePdf(filePath);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("PDF の生成に失敗しました。ファイルが他のアプリで開かれていないか確認してください。", ex);
            }

            progress?.Report(100);
        }

        /// <summary>1ページを指定ピクセルで描画して JPEG にする。</summary>
        public static byte[] RenderPage(PageViewModelBase vm, int pxW, int pxH)
        {
            double pixelsPerDip = pxW / vm.DesignDipW;
            var view = PageViewFactory.CreateArranged(vm, pixelsPerDip);

            double dpiX = 96.0 * pxW / vm.DesignDipW;
            double dpiY = 96.0 * pxH / vm.DesignDipH;
            var rtb = new RenderTargetBitmap(pxW, pxH, dpiX, dpiY, PixelFormats.Pbgra32);
            rtb.Render(view);
            rtb.Freeze();

            // 透明部分を白にしてから JPEG 化
            var flattened = new FormatConvertedBitmap(rtb, PixelFormats.Bgr24, null, 0);
            var encoder = new JpegBitmapEncoder { QualityLevel = PageSpec.JpegQuality };
            encoder.Frames.Add(BitmapFrame.Create(flattened));
            using var ms = new MemoryStream();
            encoder.Save(ms);
            return ms.ToArray();
        }
    }
}
