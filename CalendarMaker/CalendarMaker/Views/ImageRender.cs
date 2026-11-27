using System.Windows;

namespace CalendarMaker.Views
{
    /// <summary>
    /// ページ View のルートに付けて子要素へ継承させる描画条件。
    /// ・PixelsPerDip：画像を何ピクセル相当で読むか（プレビューは小さく、PDF は 300dpi 相当）
    /// ・IsPreview：画面プレビューなら true（「画像未設定」などの案内を出す。出力には出さない）
    /// </summary>
    public static class ImageRender
    {
        public const double PreviewPixelsPerDip = 2.0;

        public static readonly DependencyProperty PixelsPerDipProperty = DependencyProperty.RegisterAttached(
            "PixelsPerDip", typeof(double), typeof(ImageRender),
            new FrameworkPropertyMetadata(PreviewPixelsPerDip, FrameworkPropertyMetadataOptions.Inherits));

        public static double GetPixelsPerDip(DependencyObject d) => (double)d.GetValue(PixelsPerDipProperty);
        public static void SetPixelsPerDip(DependencyObject d, double value) => d.SetValue(PixelsPerDipProperty, value);

        public static readonly DependencyProperty IsPreviewProperty = DependencyProperty.RegisterAttached(
            "IsPreview", typeof(bool), typeof(ImageRender),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

        public static bool GetIsPreview(DependencyObject d) => (bool)d.GetValue(IsPreviewProperty);
        public static void SetIsPreview(DependencyObject d, bool value) => d.SetValue(IsPreviewProperty, value);
    }
}
