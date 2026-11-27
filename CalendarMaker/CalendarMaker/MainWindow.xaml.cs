using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CalendarMaker.Models;
using CalendarMaker.Services;
using CalendarMaker.ViewModels;
using CalendarMaker.Views;
using Microsoft.Win32;

namespace CalendarMaker
{
    /// <summary>
    /// メインウィンドウ。マウス操作・ドラッグ＆ドロップ・ダイアログなど UI 固有の処理を持つ。
    /// 設定やページ生成のロジックは MainViewModel 側。
    /// </summary>
    public partial class MainWindow : Window
    {
        private const double ZoomStep = 0.1;
        private const string MonthImageRowDragFormat = "CalendarMaker.MonthImageRowIndex";
        private const string ImageFileFilter = "画像ファイル|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff|すべて|*.*";

        private Point _monthImagesDragStart;
        private bool _monthImagesMaybeDragging;
        private bool _isPanning;
        private Point _panStart;
        private Point _panOrigin;
        private bool? _lastPreviewLandscape;

        public MainViewModel VM => (MainViewModel)DataContext;

        public MainWindow()
        {
            InitializeComponent();
            PreviewScroll.Focusable = false;
            VM.PropertyChanged += VM_PropertyChanged;
            Loaded += MainWindow_Loaded;
            PreviewScroll.SizeChanged += (_, __) => FitZoomToWindow();
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            VM.TryRestoreLastSession();
            UpdatePreview();
            FitZoomToWindow();

            try
            {
                await VM.RefreshHolidaysAsync(suppressErrors: true);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Holiday fetch failed: {ex}");
            }
        }

        private void MainWindow_Closing(object? sender, CancelEventArgs e) => VM.SaveLastSession();

        private void VM_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(MainViewModel.CurrentPage))
            {
                UpdatePreview();
            }
        }

        // ------------------------------------------------------------------
        // プレビュー
        // ------------------------------------------------------------------

        private void UpdatePreview()
        {
            var page = VM.CurrentPage;
            PageHost.Content = page is null ? null : PageViewFactory.Create(page, ImageRender.PreviewPixelsPerDip, isPreview: true);

            // 用紙の向きが変わったら全体表示に合わせ直す
            bool? landscape = page?.Spec.IsLandscape;
            if (landscape != _lastPreviewLandscape)
            {
                _lastPreviewLandscape = landscape;
                Dispatcher.BeginInvoke(new Action(FitZoomToWindow), System.Windows.Threading.DispatcherPriority.Loaded);
            }
        }

        private void FitZoomToWindow()
        {
            var page = VM.CurrentPage;
            if (page is null) return;
            if (PreviewScroll.ViewportWidth <= 0 || PreviewScroll.ViewportHeight <= 0) return;

            double pad = 40;
            double sx = (PreviewScroll.ViewportWidth - pad) / page.DesignDipW;
            double sy = (PreviewScroll.ViewportHeight - pad) / page.DesignDipH;
            ZoomSlider.Value = Math.Clamp(Math.Min(sx, sy), ZoomSlider.Minimum, ZoomSlider.Maximum);
        }

        private void FitZoom_Click(object sender, RoutedEventArgs e) => FitZoomToWindow();

        private void PrevPage_Click(object sender, RoutedEventArgs e) => MovePage(-1);
        private void NextPage_Click(object sender, RoutedEventArgs e) => MovePage(+1);

        private void MovePage(int delta)
        {
            if (VM.Pages.Count == 0) return;
            VM.SelectedPageIndex = Math.Clamp(VM.SelectedPageIndex + delta, 0, VM.Pages.Count - 1);
        }

        private void ShowCover_Click(object sender, RoutedEventArgs e)
        {
            if (VM.Pages.Count > 0 && VM.Pages[0] is CoverPageViewModel) VM.SelectedPageIndex = 0;
        }

        // ズーム：カーソル位置を中心に拡大縮小
        private void PreviewScroll_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            double oldZoom = ZoomSlider.Value;
            double newZoom = Math.Clamp(oldZoom + (e.Delta > 0 ? ZoomStep : -ZoomStep), ZoomSlider.Minimum, ZoomSlider.Maximum);
            if (Math.Abs(newZoom - oldZoom) < 0.0001) return;

            Point cursorInScroll = e.GetPosition(PreviewScroll);
            Point cursorOnContent = e.GetPosition(ZoomHost);

            ZoomSlider.Value = newZoom;
            PreviewScroll.UpdateLayout();

            double ratio = newZoom / oldZoom;
            ScrollTo(cursorOnContent.X * ratio - cursorInScroll.X, cursorOnContent.Y * ratio - cursorInScroll.Y);
            e.Handled = true;
        }

        // パン：左ドラッグ
        private void PreviewScroll_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // スクロールバー操作は邪魔しない
            if (e.OriginalSource is DependencyObject d && FindVisualParent<System.Windows.Controls.Primitives.ScrollBar>(d) != null) return;

            PreviewScroll.Focus();
            _isPanning = true;
            _panStart = e.GetPosition(PreviewScroll);
            _panOrigin = new Point(PreviewScroll.HorizontalOffset, PreviewScroll.VerticalOffset);
            PreviewScroll.CaptureMouse();
            PreviewScroll.Cursor = Cursors.Hand;
            e.Handled = true;
        }

        private void PreviewScroll_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (!_isPanning || e.LeftButton != MouseButtonState.Pressed) return;
            Vector delta = e.GetPosition(PreviewScroll) - _panStart;
            ScrollTo(_panOrigin.X - delta.X, _panOrigin.Y - delta.Y);
            e.Handled = true;
        }

        private void PreviewScroll_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e) => EndPan();

        private void PreviewScroll_MouseLeave(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed) EndPan();
        }

        private void PreviewScroll_LostMouseCapture(object sender, MouseEventArgs e) => EndPan();

        private void EndPan()
        {
            if (!_isPanning) return;
            _isPanning = false;
            if (PreviewScroll.IsMouseCaptured) PreviewScroll.ReleaseMouseCapture();
            PreviewScroll.Cursor = Cursors.Arrow;
        }

        private void ScrollTo(double x, double y)
        {
            PreviewScroll.ScrollToHorizontalOffset(Math.Clamp(x, 0, Math.Max(0, PreviewScroll.ScrollableWidth)));
            PreviewScroll.ScrollToVerticalOffset(Math.Clamp(y, 0, Math.Max(0, PreviewScroll.ScrollableHeight)));
        }

        // ------------------------------------------------------------------
        // キーボード
        // ------------------------------------------------------------------

        private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);

            if (ctrl && e.Key == Key.S) { SaveProject(saveAs: Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)); e.Handled = true; return; }
            if (ctrl && e.Key == Key.O) { OpenProject_Click(sender, e); e.Handled = true; return; }
            if (ctrl && e.Key == Key.P) { Print_Click(sender, e); e.Handled = true; return; }
            if (ctrl && e.Key == Key.E) { ExportPdf_Click(sender, e); e.Handled = true; return; }

            // テキスト入力中はページ送りしない
            if (Keyboard.FocusedElement is TextBox or DatePicker) return;
            if (e.Key == Key.PageUp) { MovePage(-1); e.Handled = true; }
            else if (e.Key == Key.PageDown) { MovePage(+1); e.Handled = true; }
        }

        private void CommitOnEnter_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && sender is TextBox tb)
            {
                tb.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
            }
        }

        // ------------------------------------------------------------------
        // ファイル（設定の保存・読み込み）
        // ------------------------------------------------------------------

        private void NewProject_Click(object sender, RoutedEventArgs e)
        {
            var r = MessageBox.Show(this, "設定を初期状態に戻します。よろしいですか？\n（保存していない変更は失われます）",
                "新規", MessageBoxButton.OKCancel, MessageBoxImage.Question);
            if (r != MessageBoxResult.OK) return;
            VM.NewProject();
        }

        private void OpenProject_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = ProjectStore.FileFilter, Title = "設定を開く" };
            if (dlg.ShowDialog(this) != true) return;

            try
            {
                var missing = VM.LoadProject(dlg.FileName);
                if (missing.Count > 0)
                {
                    MessageBox.Show(this,
                        "次の写真が見つかりませんでした。「月別画像」で選び直してください。\n\n" + string.Join("\n", missing.Take(12)),
                        "開く", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "設定ファイルを開けませんでした。\n" + ex.Message, "開く", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void SaveProject_Click(object sender, RoutedEventArgs e) => SaveProject(saveAs: false);
        private void SaveProjectAs_Click(object sender, RoutedEventArgs e) => SaveProject(saveAs: true);

        private void SaveProject(bool saveAs)
        {
            string? path = VM.CurrentFilePath;
            if (saveAs || path is null)
            {
                var dlg = new SaveFileDialog
                {
                    Filter = ProjectStore.FileFilter,
                    Title = "設定を保存",
                    FileName = $"calendar_{VM.StartYear}{ProjectStore.FileExtension}"
                };
                if (dlg.ShowDialog(this) != true) return;
                path = dlg.FileName;
            }

            try
            {
                VM.SaveProject(path);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "保存できませんでした。\n" + ex.Message, "保存", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ------------------------------------------------------------------
        // 出力
        // ------------------------------------------------------------------

        private void Print_Click(object sender, RoutedEventArgs e)
        {
            if (VM.Pages.Count == 0) return;
            if (!ConfirmMissingImages()) return;

            try
            {
                Mouse.OverrideCursor = Cursors.Wait;
                Printer.Print(VM.Pages.ToList());
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "印刷でエラーが発生しました。\n" + ex.Message, "印刷", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                Mouse.OverrideCursor = null;
            }
        }

        private async void ExportPdf_Click(object sender, RoutedEventArgs e)
        {
            if (VM.Pages.Count == 0) return;
            if (!ConfirmMissingImages()) return;

            var sfd = new SaveFileDialog
            {
                Filter = "PDF ファイル (*.pdf)|*.pdf",
                FileName = $"calendar_{VM.StartYear}.pdf",
                Title = "PDF 出力"
            };
            if (sfd.ShowDialog(this) != true) return;

            var pages = VM.Pages.ToList();
            var path = sfd.FileName;
            var win = new ProgressWindow { Owner = this };
            win.Show();
            IsEnabled = false;

            try
            {
                await RunOnStaThreadAsync(() => PdfExporter.Export(pages, path, win.Reporter, win.Token));
                win.Close();

                var r = MessageBox.Show(this, $"PDF を書き出しました（{pages.Count} ページ）。\n{path}\n\n今すぐ開きますか？",
                    "PDF 出力", MessageBoxButton.YesNo, MessageBoxImage.Information);
                if (r == MessageBoxResult.Yes) OpenWithShell(path);
            }
            catch (OperationCanceledException)
            {
                MessageBox.Show(this, "出力をキャンセルしました。", "PDF 出力");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "PDF 出力でエラーが発生しました。\n" + ex.Message, "PDF 出力", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                IsEnabled = true;
                if (win.IsVisible) win.Close();
            }
        }

        /// <summary>写真が入っていない月があれば確認する。続けるなら true。</summary>
        private bool ConfirmMissingImages()
        {
            var empty = VM.ImageRows.Where(r => !r.HasImage || !File.Exists(r.ImagePath)).Select(r => r.MonthLabel).ToList();
            if (empty.Count == 0) return true;

            var r = MessageBox.Show(this,
                $"写真が入っていない月があります：\n{string.Join("、", empty)}\n\nこのまま続けますか？（その月の写真枠は白紙になります）",
                "確認", MessageBoxButton.YesNo, MessageBoxImage.Question);
            return r == MessageBoxResult.Yes;
        }

        private static void OpenWithShell(string path)
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch
            {
                // 既定のアプリが無い場合は何もしない
            }
        }

        /// <summary>WPF の描画は STA スレッドが必要。UI を止めないよう専用の STA スレッドで実行する。</summary>
        private static Task RunOnStaThreadAsync(Action action)
        {
            var tcs = new TaskCompletionSource<object?>();
            var th = new Thread(() =>
            {
                try { action(); tcs.SetResult(null); }
                catch (OperationCanceledException) { tcs.SetCanceled(); }
                catch (Exception ex) { tcs.SetException(ex); }
            })
            {
                IsBackground = true
            };
            th.SetApartmentState(ApartmentState.STA);
            th.Start();
            return tcs.Task;
        }

        // ------------------------------------------------------------------
        // 月別画像
        // ------------------------------------------------------------------

        private int SelectedImageIndex => MonthImagesGrid.SelectedItem is MonthImageRow row ? VM.ImageRows.IndexOf(row) : -1;

        private void MonthImagesGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (SelectedImageIndex >= 0) VM.ShowMonthPage(SelectedImageIndex);
        }

        private void AddImages_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = ImageFileFilter, Multiselect = true, Title = "写真を選ぶ（複数可）" };
            if (dlg.ShowDialog(this) != true) return;

            var names = dlg.FileNames.OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList();
            VM.SetMonthImagesFromIndex(Math.Max(0, SelectedImageIndex), names);
        }

        private void ClearAllImages_Click(object sender, RoutedEventArgs e)
        {
            if (VM.ImageRows.All(r => !r.HasImage)) return;
            var r = MessageBox.Show(this, "すべての月の写真を外します。よろしいですか？", "すべてクリア", MessageBoxButton.OKCancel, MessageBoxImage.Question);
            if (r == MessageBoxResult.OK) VM.ClearAllImages();
        }

        private void ImageBrowseRow_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.Tag is not MonthImageRow row) return;
            var dlg = new OpenFileDialog { Filter = ImageFileFilter, Title = $"{row.MonthLabel} の写真を選ぶ" };
            if (dlg.ShowDialog(this) == true) row.ImagePath = dlg.FileName;
        }

        private void ImageCropRow_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.Tag is MonthImageRow row) OpenCropWindow(row);
        }

        private void ImageUpRow_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.Tag is MonthImageRow row) VM.MoveImageUp(row);
        }

        private void ImageDownRow_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.Tag is MonthImageRow row) VM.MoveImageDown(row);
        }

        private void ImageClearRow_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.Tag is MonthImageRow row) VM.ClearMonthImage(VM.ImageRows.IndexOf(row));
        }

        private void OpenCropWindow(MonthImageRow row)
        {
            if (!row.HasImage || !File.Exists(row.ImagePath)) return;
            VM.ShowMonthPage(VM.ImageRows.IndexOf(row));
            new ImageCropWindow(row) { Owner = this }.ShowDialog();
        }

        private void MonthImagesGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is DependencyObject d && FindVisualParent<Button>(d) != null) return;
            if (MonthImagesGrid.SelectedItem is MonthImageRow row) OpenCropWindow(row);
        }

        private void MonthImagesGrid_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Delete) return;
            if (SelectedImageIndex < 0) return;
            VM.ClearMonthImage(SelectedImageIndex);
            e.Handled = true;
        }

        private void MonthImagesGrid_PreviewDragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.Copy;
            }
            else if (e.Data.GetDataPresent(MonthImageRowDragFormat))
            {
                e.Effects = e.KeyStates.HasFlag(DragDropKeyStates.ControlKey) ? DragDropEffects.Copy : DragDropEffects.Move;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }
            e.Handled = true;
        }

        private void MonthImagesGrid_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _monthImagesDragStart = e.GetPosition(null);
            _monthImagesMaybeDragging = e.OriginalSource is DependencyObject d && FindVisualParent<Button>(d) == null;
        }

        private void MonthImagesGrid_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (!_monthImagesMaybeDragging) return;
            if (e.LeftButton != MouseButtonState.Pressed) { _monthImagesMaybeDragging = false; return; }

            var pos = e.GetPosition(null);
            if (Math.Abs(pos.X - _monthImagesDragStart.X) < SystemParameters.MinimumHorizontalDragDistance
                && Math.Abs(pos.Y - _monthImagesDragStart.Y) < SystemParameters.MinimumVerticalDragDistance)
            {
                return;
            }

            _monthImagesMaybeDragging = false;
            if (MonthImagesGrid.SelectedItem is not MonthImageRow row || !row.HasImage) return;

            var data = new DataObject();
            data.SetData(MonthImageRowDragFormat, VM.ImageRows.IndexOf(row));
            DragDrop.DoDragDrop(MonthImagesGrid, data, DragDropEffects.Move | DragDropEffects.Copy);
        }

        private void MonthImagesGrid_Drop(object sender, DragEventArgs e)
        {
            int targetIndex = 0;
            var hit = MonthImagesGrid.InputHitTest(e.GetPosition(MonthImagesGrid)) as DependencyObject;
            if (FindVisualParent<DataGridRow>(hit)?.Item is MonthImageRow dropItem)
            {
                targetIndex = VM.ImageRows.IndexOf(dropItem);
            }
            else if (SelectedImageIndex >= 0)
            {
                targetIndex = SelectedImageIndex;
            }

            if (e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] paths)
            {
                var sorted = paths.OrderBy(p => p, StringComparer.CurrentCultureIgnoreCase).ToList();
                VM.SetMonthImagesFromIndex(targetIndex, sorted);
            }
            else if (e.Data.GetDataPresent(MonthImageRowDragFormat) && e.Data.GetData(MonthImageRowDragFormat) is int fromIndex)
            {
                VM.MoveMonthImage(fromIndex, targetIndex, e.KeyStates.HasFlag(DragDropKeyStates.ControlKey));
                MonthImagesGrid.SelectedIndex = targetIndex;
            }

            e.Handled = true;
        }

        private static T? FindVisualParent<T>(DependencyObject? child) where T : DependencyObject
        {
            while (child != null)
            {
                if (child is T t) return t;
                child = child is Visual or System.Windows.Media.Media3D.Visual3D
                    ? VisualTreeHelper.GetParent(child)
                    : LogicalTreeHelper.GetParent(child);
            }
            return null;
        }

        // ------------------------------------------------------------------
        // 記念日
        // ------------------------------------------------------------------

        private void AnnivGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (AnnivGrid.SelectedItem is not Anniversary a) return;
            AnnivDate.SelectedDate = a.Date.ToDateTime(TimeOnly.MinValue);
            AnnivLabel.Text = a.Label;
            AnnivYearly.IsChecked = a.IsYearly;
        }

        private bool TryReadAnnivInput(out DateTime date, out string label, out bool yearly)
        {
            date = AnnivDate.SelectedDate ?? default;
            label = AnnivLabel.Text.Trim();
            yearly = AnnivYearly.IsChecked == true;

            if (AnnivDate.SelectedDate is null)
            {
                MessageBox.Show(this, "日付を選んでください。", "記念日", MessageBoxButton.OK, MessageBoxImage.Information);
                AnnivDate.Focus();
                return false;
            }
            if (label.Length == 0)
            {
                MessageBox.Show(this, "名称を入力してください。", "記念日", MessageBoxButton.OK, MessageBoxImage.Information);
                AnnivLabel.Focus();
                return false;
            }
            return true;
        }

        private void AddAnniv_Click(object sender, RoutedEventArgs e)
        {
            if (!TryReadAnnivInput(out var date, out var label, out var yearly)) return;
            VM.AddAnniversary(date, label, yearly);
            AnnivLabel.Text = string.Empty;
            AnnivLabel.Focus();
        }

        private void AnnivLabel_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) AddAnniv_Click(sender, e);
        }

        private void UpdateAnniv_Click(object sender, RoutedEventArgs e)
        {
            if (VM.SelectedAnniversary is not Anniversary target) return;
            if (!TryReadAnnivInput(out var date, out var label, out var yearly)) return;
            VM.UpdateAnniversary(target, date, label, yearly);
        }

        private void DeleteAnniv_Click(object sender, RoutedEventArgs e)
        {
            if (VM.SelectedAnniversary is not Anniversary target) return;
            var r = MessageBox.Show(this, $"「{target.Label}」（{target.DateText}）を削除しますか？", "記念日", MessageBoxButton.OKCancel, MessageBoxImage.Question);
            if (r != MessageBoxResult.OK) return;
            VM.RemoveAnniversary(target);
            ClearAnnivInput_Click(sender, e);
        }

        private void AnnivGrid_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Delete) return;
            DeleteAnniv_Click(sender, e);
            e.Handled = true;
        }

        private void ClearAnnivInput_Click(object sender, RoutedEventArgs e)
        {
            AnnivGrid.SelectedItem = null;
            AnnivDate.SelectedDate = null;
            AnnivLabel.Text = string.Empty;
            AnnivYearly.IsChecked = true;
        }

        // ------------------------------------------------------------------
        // 表紙・祝日
        // ------------------------------------------------------------------

        private void ColorSwatch_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.Tag is string color) VM.CoverTextColor = color;
        }

        private async void RefreshHolidays_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button b) b.IsEnabled = false;
            try
            {
                await VM.RefreshHolidaysAsync(suppressErrors: false);
                MessageBox.Show(this, "祝日を更新しました。", "祝日");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "祝日を取得できませんでした。インターネット接続を確認してください。\n" + ex.Message,
                    "祝日", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally
            {
                if (sender is Button b2) b2.IsEnabled = true;
            }
        }
    }
}
