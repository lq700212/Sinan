using System;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace Sinan.App.Controls;

/// <summary>
/// 线性图标控件（2026-12 主色/图标重设计）：
/// 用 24×24 网格的矢量 Geometry 按描边渲染（圆头圆角，SF Symbols 气质），
/// 取代原来的 Unicode 几何字符（⌂ ◈ ▤ ⇥ ▦ ⚙ 等）——字符在 Win10/Win11 上
/// 依赖 Segoe UI Symbol 回退字形，粗细和风格都不可控。
///
/// 颜色继承父级 TextElement.Foreground（与 TextBlock 同一条继承链），
/// 所以导航选中态、状态色、明暗主题都不需要在图标上单独绑 Brush：
/// 外层 StackPanel 用 Style + DataTrigger 切 TextElement.Foreground 即可同时改图标与文字。
///
/// 用法：&lt;ctl:GlyphIcon Data="{StaticResource Ico.Clock}" Size="12"
///        TextElement.Foreground="{DynamicResource Brush.Primary}"/&gt;
/// </summary>
public sealed class GlyphIcon : FrameworkElement
{
    /// <summary>图标几何（坐标系固定 24×24，与设计稿 SVG viewBox 一致）。</summary>
    public static readonly DependencyProperty DataProperty = DependencyProperty.Register(
        nameof(Data), typeof(Geometry), typeof(GlyphIcon),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>图标边长（像素）。默认 14。</summary>
    public static readonly DependencyProperty SizeProperty = DependencyProperty.Register(
        nameof(Size), typeof(double), typeof(GlyphIcon),
        new FrameworkPropertyMetadata(14.0,
            FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>屏幕描边宽度（像素，默认 1.25）；不随 Size 变粗变细，保证同页细线一致。</summary>
    public static readonly DependencyProperty StrokeThicknessProperty = DependencyProperty.Register(
        nameof(StrokeThickness), typeof(double), typeof(GlyphIcon),
        new FrameworkPropertyMetadata(1.25, FrameworkPropertyMetadataOptions.AffectsRender));

    public Geometry? Data
    {
        get => (Geometry?)GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    public double Size
    {
        get => (double)GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    public double StrokeThickness
    {
        get => (double)GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var s = Size > 0 ? Size : 14.0;
        return new Size(s, s);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var data = Data;
        if (data is null || Size <= 0) return;
        var brush = TextElement.GetForeground(this);
        if (brush is null || brush == Brushes.Transparent) return;

        // 24 网格 → Size 像素；先把笔宽换算回网格单位，屏幕上的线宽才是固定的 StrokeThickness。
        var scale = Size / 24.0;
        var pen = new Pen(brush, StrokeThickness / scale)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round,
        };
        dc.PushTransform(new ScaleTransform(scale, scale));
        dc.DrawGeometry(null, pen, data);
        dc.Pop();
    }
}
