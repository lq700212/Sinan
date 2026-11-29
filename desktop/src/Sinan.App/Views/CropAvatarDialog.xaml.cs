using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Kaleidoscope.UI.Views;

namespace Sinan.App.Views;

/// <summary>
/// 头像裁剪弹窗（QQ/微信式）：注册卡与编辑资料选图后先裁剪再落盘。
///
/// 几何模型：画布 340×340，裁剪圆直径 300（圆心=画布中心）；图片按 <c>scale</c>
/// 缩放后放在 <c>offset</c>（图片左上角在画布中的位置）。约束：图片必须始终覆盖
/// 裁剪圆（minScale = 圆直径 / 短边），不允许圆内露底。缩放以圆心为锚（圆心下覆盖
/// 的原图点不动），平移后钳制回覆盖区间。
///
/// 确认裁剪：按显示坐标反算原图中"圆内接正方形"区域 → CroppedBitmap 裁出 →
/// 缩放到 256×256 → PNG 字节。调用方直接 <see cref="Result"/> 落 avatars/，
/// 不再走二次压缩（本对话框输出即最终文件）。
///
/// 注：WPF BitmapFrame 不应用 EXIF 旋转标记；与此前"选图直压 256"的旧管线行为一致，
/// 桌面端选图多来自截图/电脑图库，实际影响可忽略。
/// </summary>
public partial class CropAvatarDialog : ChromeDialogWindow
{
    protected override bool UseLayeredWindow => false;

    // ------------------------------------------------------------------
    // 几何常量
    // ------------------------------------------------------------------

    private const double CanvasSize = 340;
    private const double CropDiameter = 300;
    private const double CropRadius = CropDiameter / 2;
    private static readonly Point CanvasCenter = new(CanvasSize / 2, CanvasSize / 2);

    /// <summary>输出 PNG 边长（与原 AvatarMaxEdge 口径一致：顶栏/设置页最大 80px @2x DPI）。</summary>
    private const double OutputEdge = 256;

    /// <summary>缩放上限：minScale 的倍数（再大没有意义，且放大过度失真）。</summary>
    private const double MaxScaleFactor = 6;

    // ------------------------------------------------------------------
    // 状态
    // ------------------------------------------------------------------

    private BitmapSource? _source;
    private double _scale;
    private double _minScale;
    private double _maxScale;
    private Point _offset;

    private Point _dragOrigin; // 拖动起始锚点：鼠标位置 − 图片偏移，Move 时反推新偏移
    private bool _dragging;

    /// <summary>确认裁剪后的 PNG 字节；取消保持 null。</summary>
    public byte[]? Result { get; private set; }

    public CropAvatarDialog()
    {
        InitializeComponent();
    }

    /// <summary>加载图片并初始化几何。解码失败抛异常，由调用方提示。</summary>
    public void Load(string imagePath)
    {
        _source = BitmapFrame.Create(new Uri(Path.GetFullPath(imagePath)),
            BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        CropImage.Source = _source; // Image.Source 必须显式赋值，布局只是定尺寸与位置

        // minScale：短边恰好盖住裁剪圆；初始略放大 5%，用户打开就能直接拖。
        _minScale = CropDiameter / Math.Min(_source.PixelWidth, _source.PixelHeight);
        _maxScale = _minScale * MaxScaleFactor;
        _scale = _minScale * 1.05;

        double w = _source.PixelWidth * _scale;
        double h = _source.PixelHeight * _scale;
        _offset = new Point(CanvasCenter.X - w / 2, CanvasCenter.Y - h / 2);
        ClampOffset();
        BuildMask();

        // 滑条初值（回环调用 ZoomTo 是幂等的：同一 scale 再算一遍结果不变）。
        ZoomSlider.Value = ScaleToSlider(_scale);
        Layout();
    }

    // ------------------------------------------------------------------
    // 交互
    // ------------------------------------------------------------------

    private void OnCropMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_source == null) return;
        _dragging = true;
        CropHost.Cursor = Cursors.SizeAll;
        _dragOrigin = new Point(e.GetPosition(CropCanvas).X - _offset.X,
                                e.GetPosition(CropCanvas).Y - _offset.Y);
        CropHost.CaptureMouse();
    }

    private void OnCropMouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragging || _source == null) return;
        _offset = new Point(e.GetPosition(CropCanvas).X - _dragOrigin.X,
                            e.GetPosition(CropCanvas).Y - _dragOrigin.Y);
        ClampOffset();
        Layout();
    }

    private void OnCropMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dragging) return;
        _dragging = false;
        CropHost.Cursor = Cursors.Arrow;
        CropHost.ReleaseMouseCapture();
    }

    private void OnCropMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (_source == null) return;
        double factor = e.Delta > 0 ? 1.12 : 1 / 1.12;
        ZoomTo(_scale * factor);
    }

    private void OnZoomSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        // Load 之前 XAML 初始 Value=0 也会触发一次，判空直接返回。
        if (_source == null) return;
        ZoomTo(SliderToScale(e.NewValue));
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void OnConfirmClick(object sender, RoutedEventArgs e)
    {
        if (_source == null) return;

        // 圆内接正方形（画布坐标）→ 原图坐标，钳制到图内（offset 已保证覆盖圆，正常不会越界）。
        double srcX = (CanvasCenter.X - CropRadius - _offset.X) / _scale;
        double srcY = (CanvasCenter.Y - CropRadius - _offset.Y) / _scale;
        double srcSize = CropDiameter / _scale;

        int x = Math.Max(0, (int)Math.Floor(srcX));
        int y = Math.Max(0, (int)Math.Floor(srcY));
        int size = (int)Math.Min(srcSize, Math.Min(_source.PixelWidth - x, _source.PixelHeight - y));
        if (size <= 0)
        {
            // 覆盖约束生效时不可达；防御一下避免 CroppedBitmap 抛出难懂的异常。
            return;
        }

        var cropped = new CroppedBitmap(_source, new Int32Rect(x, y, size, size));
        double outputScale = OutputEdge / cropped.PixelWidth;
        var scaled = new TransformedBitmap(cropped, new ScaleTransform(outputScale, outputScale));

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(scaled));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        Result = stream.ToArray();

        DialogResult = true;
        Close();
    }

    // ------------------------------------------------------------------
    // 几何计算
    // ------------------------------------------------------------------

    /// <summary>以圆心为锚缩放：保持圆心下覆盖的原图点不动，缩放后钳制回覆盖区间。</summary>
    private void ZoomTo(double newScale)
    {
        if (_source == null) return;
        newScale = Math.Clamp(newScale, _minScale, _maxScale);
        if (Math.Abs(newScale - _scale) < 0.0001 && _offsetValid) return;

        // 原图点 p = (圆心 − offset) / scale；offset' = 圆心 − p × scale'
        var p = new Point((CanvasCenter.X - _offset.X) / _scale,
                          (CanvasCenter.Y - _offset.Y) / _scale);
        _scale = newScale;
        _offset = new Point(CanvasCenter.X - p.X * _scale, CanvasCenter.Y - p.Y * _scale);
        ClampOffset();
        Layout();

        _offsetValid = true;
        if (Math.Abs(ZoomSlider.Value - ScaleToSlider(_scale)) > 0.001)
        {
            ZoomSlider.Value = ScaleToSlider(_scale); // 触发的回环已幂等，只更新显示
        }
    }

    /// <summary>图片必须覆盖裁剪圆：offset 被钳在"圆右缘内 − 图宽"到"圆左缘外"之间。</summary>
    private void ClampOffset()
    {
        if (_source == null) return;
        double w = _source.PixelWidth * _scale;
        double h = _source.PixelHeight * _scale;
        _offset = new Point(
            Math.Clamp(_offset.X, CanvasCenter.X + CropRadius - w, CanvasCenter.X - CropRadius),
            Math.Clamp(_offset.Y, CanvasCenter.Y + CropRadius - h, CanvasCenter.Y - CropRadius));
        _offsetValid = true;
    }

    private void Layout()
    {
        if (_source == null) return;
        CropImage.Width = _source.PixelWidth * _scale;
        CropImage.Height = _source.PixelHeight * _scale;
        Canvas.SetLeft(CropImage, _offset.X);
        Canvas.SetTop(CropImage, _offset.Y);
    }

    /// <summary>遮罩几何只与画布/圆尺寸有关，Load 时构建一次。</summary>
    private void BuildMask()
    {
        var geometry = new PathGeometry { FillRule = FillRule.EvenOdd };
        geometry.AddGeometry(new RectangleGeometry(new Rect(0, 0, CanvasSize, CanvasSize)));
        geometry.AddGeometry(new EllipseGeometry(CanvasCenter, CropRadius, CropRadius));
        Mask.Data = geometry;
    }

    // ------------------------------------------------------------------
    // 滑条 ⇄ 缩放映射（指数：滑条线性、缩放呈几何级数，手感均匀）
    // ------------------------------------------------------------------

    /// <summary>滑条 0..100 → scale = minScale × 6^(v/100)；0 恰好是覆盖圆的最小比例。</summary>
    private double SliderToScale(double v) => _minScale * Math.Pow(MaxScaleFactor, v / 100d);

    private double ScaleToSlider(double s)
        => 100 * Math.Log(s / _minScale) / Math.Log(MaxScaleFactor);

    /// <summary>offset/scale 是否已初始化（首次 slider 触发时避免无意义回写）。</summary>
    private bool _offsetValid;
}
