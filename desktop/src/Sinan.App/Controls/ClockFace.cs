using System;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Sinan.App.Controls;

/// <summary>
/// 时钟表盘（时间选择器的一半，另一半是日历）。
///
/// 为什么自绘：WPF 没有"时间时钟"控件，Material 风格的日期时间选择器需要
/// 一块可点选的表盘；第三方库也没有现成物。这里只画司南时间字段需要的两种模式：
/// - <see cref="ClockMode.Hour"/>：0–23 整圈 24 个刻度（24 小时制，不引入 AM/PM）；
/// - <see cref="ClockMode.Minute"/>：00/05/…/55 整圈 12 个刻度（5 分钟步进）。
///
/// 交互：点击表盘上任意位置，按"离哪个刻度最近"换算成值并抛 <see cref="ValuePicked"/>；
/// 调用方（DateTimeField）负责把"选完小时自动切到分钟"的流程串起来。
///
/// 颜色不在控件里写死：PanelBorderAccent 等全部是可绑定的依赖属性，
/// XAML 里用 DynamicResource 引主题键，明暗切换时自动重绘（AffectsRender）。
/// </summary>
public sealed class ClockFace : FrameworkElement
{
    /// <summary>当前表盘模式：选小时还是选分钟。</summary>
    public enum ClockMode
    {
        Hour,
        Minute
    }

    /// <summary>点击表盘后回传的数值：小时模式 0–23，分钟模式 0/5/…/55。</summary>
    public event EventHandler<int>? ValuePicked;

    private int _hoverIndex = -1;

    public ClockFace()
    {
        Cursor = Cursors.Hand;
        SnapsToDevicePixels = true;
    }

    // ---------------------------------------------------------------
    // 依赖属性
    // ---------------------------------------------------------------

    public static readonly DependencyProperty HourProperty = DependencyProperty.Register(
        nameof(Hour), typeof(int), typeof(ClockFace),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>当前小时（0–23）：决定指针与高亮刻度。</summary>
    public int Hour
    {
        get => (int)GetValue(HourProperty);
        set => SetValue(HourProperty, value);
    }

    public static readonly DependencyProperty MinuteProperty = DependencyProperty.Register(
        nameof(Minute), typeof(int), typeof(ClockFace),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>当前分钟（0–59）：分钟模式按 5 分钟取整高亮。</summary>
    public int Minute
    {
        get => (int)GetValue(MinuteProperty);
        set => SetValue(MinuteProperty, value);
    }

    public static readonly DependencyProperty ModeProperty = DependencyProperty.Register(
        nameof(Mode), typeof(ClockMode), typeof(ClockFace),
        new FrameworkPropertyMetadata(ClockMode.Hour, FrameworkPropertyMetadataOptions.AffectsRender));

    public ClockMode Mode
    {
        get => (ClockMode)GetValue(ModeProperty);
        set => SetValue(ModeProperty, value);
    }

    public static readonly DependencyProperty PanelBrushProperty = DependencyProperty.Register(
        nameof(PanelBrush), typeof(Brush), typeof(ClockFace),
        new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>表盘底色（卡内凹槽 Brush.CardWell）。</summary>
    public Brush PanelBrush
    {
        get => (Brush)GetValue(PanelBrushProperty);
        set => SetValue(PanelBrushProperty, value);
    }

    public static readonly DependencyProperty BorderBrushProperty = DependencyProperty.Register(
        nameof(BorderBrush), typeof(Brush), typeof(ClockFace),
        new FrameworkPropertyMetadata(Brushes.LightGray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>表盘描边（Brush.Border）。</summary>
    public Brush BorderBrush
    {
        get => (Brush)GetValue(BorderBrushProperty);
        set => SetValue(BorderBrushProperty, value);
    }

    public static readonly DependencyProperty AccentBrushProperty = DependencyProperty.Register(
        nameof(AccentBrush), typeof(Brush), typeof(ClockFace),
        new FrameworkPropertyMetadata(Brushes.DarkOrange, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>选中项与指针颜色（Brush.Primary）。</summary>
    public Brush AccentBrush
    {
        get => (Brush)GetValue(AccentBrushProperty);
        set => SetValue(AccentBrushProperty, value);
    }

    public static readonly DependencyProperty OnAccentBrushProperty = DependencyProperty.Register(
        nameof(OnAccentBrush), typeof(Brush), typeof(ClockFace),
        new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>选中刻度上的文字颜色（Brush.OnPrimary）。</summary>
    public Brush OnAccentBrush
    {
        get => (Brush)GetValue(OnAccentBrushProperty);
        set => SetValue(OnAccentBrushProperty, value);
    }

    public static readonly DependencyProperty TextBrushProperty = DependencyProperty.Register(
        nameof(TextBrush), typeof(Brush), typeof(ClockFace),
        new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>未选中刻度的文字颜色（Brush.Muted）。</summary>
    public Brush TextBrush
    {
        get => (Brush)GetValue(TextBrushProperty);
        set => SetValue(TextBrushProperty, value);
    }

    // ---------------------------------------------------------------
    // 绘制
    // ---------------------------------------------------------------

    protected override void OnRender(DrawingContext dc)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        if (width <= 0 || height <= 0) return;

        // 透明整块打底：保证四角也能命中鼠标（默认只命中已绘制内容）。
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, width, height));

        var size = Math.Min(width, height);
        var radius = size / 2 - 6;
        var center = new Point(width / 2, height / 2);
        dc.DrawEllipse(PanelBrush, new Pen(BorderBrush, 1), center, radius, radius);

        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        if (Mode == ClockMode.Hour) DrawHourDial(dc, center, radius, dpi);
        else DrawMinuteDial(dc, center, radius, dpi);

        if (_hoverIndex >= 0) DrawHover(dc, center, radius);
        DrawHand(dc, center, radius);
    }

    private void DrawHourDial(DrawingContext dc, Point center, double radius, double dpi)
    {
        var typeface = new Typeface(new FontFamily("Microsoft YaHei UI"),
            FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        for (var hour = 0; hour < 24; hour++)
        {
            var pos = PointOnCircle(center, radius * 0.82, hour, 24);
            DrawTick(dc, pos, hour.ToString("00"), hour == Hour, typeface, dpi);
        }
    }

    private void DrawMinuteDial(DrawingContext dc, Point center, double radius, double dpi)
    {
        var typeface = new Typeface(new FontFamily("Microsoft YaHei UI"),
            FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        // 只有整 5 分钟才圈选中项：初始值可能带 1–4 分钟零头（如 00:27），
        // 此时让指针按真实角度停住，不把 25 圈出来却显示 27。
        var current = Minute % 5 == 0 ? Minute : -1;
        for (var step = 0; step < 12; step++)
        {
            var minute = step * 5;
            var pos = PointOnCircle(center, radius * 0.82, step, 12);
            DrawTick(dc, pos, minute.ToString("00"), minute == current, typeface, dpi);
        }
    }

    /// <summary>画一个刻度：选中时是主色圆底 + 反色文字，未选中只画文字。</summary>
    private void DrawTick(DrawingContext dc, Point pos, string text, bool selected,
        Typeface typeface, double dpi)
    {
        if (selected)
        {
            dc.DrawEllipse(AccentBrush, null, pos, 13, 13);
        }

        var formatted = new FormattedText(text, CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight, typeface, 11.5,
            selected ? OnAccentBrush : TextBrush, dpi);
        dc.DrawText(formatted, new Point(pos.X - formatted.Width / 2,
            pos.Y - formatted.Height / 2));
    }

    /// <summary>悬停刻度：半透明主色圈，只做位置提示，不改变值。</summary>
    private void DrawHover(DrawingContext dc, Point center, double radius)
    {
        var count = Mode == ClockMode.Hour ? 24 : 12;
        var pos = PointOnCircle(center, radius * 0.82, _hoverIndex, count);
        // 从主题主色派生半透明悬停色，不在控件里写死色值。
        if (AccentBrush is not SolidColorBrush solid) return;
        var hover = solid.Clone();
        hover.Opacity = 0.18;
        dc.DrawEllipse(hover, null, pos, 13, 13);
    }

    /// <summary>指针：从圆心指向当前值所在刻度；小时模式短、分钟模式长。</summary>
    private void DrawHand(DrawingContext dc, Point center, double radius)
    {
        Point tip;
        if (Mode == ClockMode.Hour)
        {
            tip = PointOnCircle(center, radius * 0.56, Math.Clamp(Hour, 0, 23), 24);
        }
        else
        {
            // 分钟按真实角度（每分钟 6°），初始 27 分时指针就停在 27 分，
            // 不会因为表盘只标 5 分钟刻度而骗人。
            var angle = Math.Clamp(Minute, 0, 59) / 60.0 * Math.PI * 2;
            tip = new Point(center.X + Math.Sin(angle) * radius * 0.72,
                center.Y - Math.Cos(angle) * radius * 0.72);
        }
        var pen = new Pen(AccentBrush, 1.6);
        dc.DrawLine(pen, center, tip);
        dc.DrawEllipse(AccentBrush, null, center, 3.5, 3.5);
    }

    private static Point PointOnCircle(Point center, double radius, int index, int count)
    {
        var angle = index * (360.0 / count) * Math.PI / 180.0;
        return new Point(center.X + Math.Sin(angle) * radius,
            center.Y - Math.Cos(angle) * radius);
    }

    // ---------------------------------------------------------------
    // 交互
    // ---------------------------------------------------------------

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var index = HitIndex(e.GetPosition(this));
        if (index == _hoverIndex) return;
        _hoverIndex = index;
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverIndex < 0) return;
        _hoverIndex = -1;
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        var index = HitIndex(e.GetPosition(this));
        if (index < 0) return;
        var value = Mode == ClockMode.Hour ? index : index * 5;
        ValuePicked?.Invoke(this, value);
        e.Handled = true;
    }

    /// <summary>
    /// 把点击位置换算成刻度下标：按"从 12 点顺时针的角度"取最近的刻度，
    /// 不要求精确点中数字；点圆心附近忽略（避免误触）。
    /// </summary>
    private int HitIndex(Point point)
    {
        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        var dx = point.X - center.X;
        var dy = point.Y - center.Y;
        if (Math.Sqrt(dx * dx + dy * dy) < 14) return -1;

        var degrees = Math.Atan2(dx, -dy) * 180.0 / Math.PI;
        if (degrees < 0) degrees += 360;
        var count = Mode == ClockMode.Hour ? 24 : 12;
        var step = 360.0 / count;
        return (int)Math.Round(degrees / step) % count;
    }
}
