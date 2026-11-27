using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using CalendarMaker.Services;

namespace CalendarMaker.ViewModels
{
    /// <summary>
    /// 「月別画像」タブの1行。画像パスと、2種類の切り抜き（横長 3:2 / 縦長 2:3）を持つ。
    /// どちらを使うかは今の用紙の向きで決まる（<see cref="UseTall"/>）。
    /// </summary>
    public class MonthImageRow : INotifyPropertyChanged
    {
        private const int ThumbnailPx = 240;

        private DateOnly _monthDate;
        public DateOnly MonthDate
        {
            get => _monthDate;
            set { _monthDate = value; OnPropertyChanged(); OnPropertyChanged(nameof(MonthLabel)); }
        }

        public string MonthLabel => $"{MonthDate.Year}/{MonthDate.Month:00}";

        private string _imagePath = string.Empty;
        /// <summary>設定すると切り抜きは既定（中央の最大範囲）に戻る。</summary>
        public string ImagePath
        {
            get => _imagePath;
            set
            {
                value ??= string.Empty;
                if (_imagePath == value) return;
                _imagePath = value;
                AspectRatio = ImageLoader.GetAspect(_imagePath);
                ResetCropToDefault();
                OnPropertyChanged();
                OnPropertyChanged(nameof(ImageName));
                OnPropertyChanged(nameof(HasImage));
                OnPropertyChanged(nameof(Preview));
            }
        }

        public string ImageName => string.IsNullOrEmpty(_imagePath) ? "（未設定）" : Path.GetFileName(_imagePath);
        public bool HasImage => !string.IsNullOrEmpty(_imagePath);

        /// <summary>回転補正後の 幅÷高さ。読めなければ null。</summary>
        public double? AspectRatio { get; private set; }

        private Rect _cropRect = CropMath.Full;
        /// <summary>横長 3:2 の切り抜き（縦レイアウト用）。</summary>
        public Rect CropRect
        {
            get => _cropRect;
            set
            {
                value = CropMath.Clamp(value);
                if (_cropRect == value) return;
                _cropRect = value;
                OnPropertyChanged();
                if (!UseTall) OnActiveCropChanged();
            }
        }

        private Rect _cropRectTall = CropMath.Full;
        /// <summary>縦長 2:3 の切り抜き（横レイアウト用）。</summary>
        public Rect CropRectTall
        {
            get => _cropRectTall;
            set
            {
                value = CropMath.Clamp(value);
                if (_cropRectTall == value) return;
                _cropRectTall = value;
                OnPropertyChanged();
                if (UseTall) OnActiveCropChanged();
            }
        }

        private bool _useTall;
        /// <summary>true なら横レイアウト（写真が縦長 2:3）。</summary>
        public bool UseTall
        {
            get => _useTall;
            set
            {
                if (_useTall == value) return;
                _useTall = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ThumbWidth));
                OnActiveCropChanged();
            }
        }

        public double TargetAspect => UseTall ? CropMath.Tall : CropMath.Wide;

        public Rect ActiveCrop
        {
            get => UseTall ? CropRectTall : CropRect;
            set { if (UseTall) CropRectTall = value; else CropRect = value; }
        }

        /// <summary>一覧のサムネイル（今の向きの切り抜きを反映）。</summary>
        public ImageSource? Preview => HasImage ? ImageLoader.Load(_imagePath, ActiveCrop, ThumbnailPx) : null;

        /// <summary>サムネイル枠の幅（高さ 50 固定）。</summary>
        public double ThumbWidth => UseTall ? 34 : 75;

        public void ResetCropToDefault()
        {
            if (AspectRatio is double a && a > 0)
            {
                _cropRect = CropMath.DefaultCrop(a, CropMath.Wide);
                _cropRectTall = CropMath.DefaultCrop(a, CropMath.Tall);
            }
            else
            {
                _cropRect = CropMath.Full;
                _cropRectTall = CropMath.Full;
            }

            OnPropertyChanged(nameof(CropRect));
            OnPropertyChanged(nameof(CropRectTall));
            OnActiveCropChanged();
        }

        private void OnActiveCropChanged()
        {
            OnPropertyChanged(nameof(ActiveCrop));
            OnPropertyChanged(nameof(Preview));
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
