using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace Sinan.App.Controls;

/// <summary>
/// 指向性提醒气泡：顶栏按钮下方的轻提醒（如"每日首启 · 手机联机"）。
///
/// 为什么 Adorner 而不是 Popup：Popup 是独立 HWND，宿主窗口移动 / DPI 变化的间隙
/// 重定位失败会把相对偏移当屏幕绝对坐标用，气泡随机飞到屏幕左上角（KxDonutChart
/// 气泡已踩过此坑）。Adorner 与宿主同窗口同坐标系，只改一次 Arrange，无此问题。
///
/// 交互约定：
/// - 气泡弹在 anchor 下方，箭头指向 anchor 水平中心；超窗时水平/垂直钳制，不出窗口；
/// - 点"行动按钮"或"×"关闭并回调；点气泡外部也关闭（窗口级 PreviewMouseDown）；
/// - 同一 anchor 同时最多一个气泡（ConditionalWeakTable 随 anchor 释放，不泄漏）。
/// </summary>
public sealed class HintBubble
{
    private static readonly ConditionalWeakTable<FrameworkElement, BubbleAdorner> Live = new();

    private readonly BubbleAdorner _adorner;

    private HintBubble(BubbleAdorner adorner)
    {
        _adorner = adorner;
        adorner.Closed += (_, e) => Closed?.Invoke(this, e);
    }

    /// <summary>
    /// 气泡已关闭（点行动按钮 / 点 × / 点外部 / 锚点卸载）。
    /// 宿主可借此收掉"引导用户看向本按钮"的动效（如 KxIconButton.IsNudging）。
    /// 每个气泡只触发一次。
    /// </summary>
    public event EventHandler? Closed;

    /// <summary>弹出气泡；同 anchor 已有气泡时先移除旧的，不叠加。</summary>
    public static HintBubble Show(FrameworkElement anchor, string title, string message,
        string actionText, Action onAction, bool actionEnabled = true)
    {
        Close(anchor);
        var adorner = new BubbleAdorner(anchor, title, message, actionText, onAction, actionEnabled);
        AdornerLayer.GetAdornerLayer(anchor)?.Add(adorner);
        Live.AddOrUpdate(anchor, adorner);
        return new HintBubble(adorner);
    }

    /// <summary>按 anchor 关闭已弹的气泡（无则忽略），并通知宿主收掉关联动效。</summary>
    public static void Close(FrameworkElement anchor)
    {
        if (!Live.TryGetValue(anchor, out var adorner)) return;
        AdornerLayer.GetAdornerLayer(anchor)?.Remove(adorner);
        Live.Remove(anchor);
        adorner.NotifyClosed();
    }

    public void Close() => Close((FrameworkElement)_adorner.AdornedElement);

    /// <summary>
    /// 气泡装饰器：玻璃卡 + 上指箭头，定位在 anchor 下方并钳制在窗口内。
    /// </summary>
    private sealed class BubbleAdorner : Adorner
    {
        private const double BubbleWidth = 258;
        private const double MarginFromWindow = 10;

        private readonly FrameworkElement _anchor;
        private readonly Grid _root;
        private readonly Path _arrow;
        private readonly Border _shell;
        private Point _position;
        private bool _measured;

        /// <summary>关闭通知是否已发过（多条关闭路径都汇到 static Close，这里做幂等兜底）。</summary>
        private bool _closedNotified;

        /// <summary>气泡关闭时触发一次，供宿主播放入场引导动效的回收。</summary>
        public event EventHandler? Closed;

        /// <summary>通知一次关闭（无订阅者时也安全）。</summary>
        internal void NotifyClosed()
        {
            if (_closedNotified) return;
            _closedNotified = true;
            Closed?.Invoke(this, EventArgs.Empty);
        }

        public BubbleAdorner(FrameworkElement anchor, string title, string message,
            string actionText, Action onAction, bool actionEnabled) : base(anchor)
        {
            _anchor = anchor;

            // 内容：标题 + 关闭× / 说明 / 行动按钮。颜色逐个 FindResource 解析——
            // 与 KxDonutChart 气泡同理，Adorner 在独立视觉树分支，DynamicResource 不沿到页面资源。
            var titleText = new TextBlock
            {
                Text = title,
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            titleText.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Fg");

            var closeButton = new Button
            {
                Content = "✕",
                Width = 22,
                Height = 22,
                FontSize = 10,
                Padding = new Thickness(0),
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand
            };
            closeButton.SetResourceReference(TextElement.ForegroundProperty, "Brush.Muted");

            var messageText = new TextBlock
            {
                Text = message,
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 7, 0, 0),
                LineHeight = 18
            };
            messageText.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Muted");

            var head = new Grid();
            head.Children.Add(titleText);
            head.Children.Add(closeButton);

            var stack = new StackPanel();
            stack.Children.Add(head);
            stack.Children.Add(messageText);

            Button? actionButton = null;
            if (!string.IsNullOrWhiteSpace(actionText))
            {
                actionButton = new Button
                {
                    Content = actionText,
                    Style = (Style)anchor.FindResource("Btn.Primary"),
                    Height = 30,
                    FontSize = 12,
                    Margin = new Thickness(0, 10, 0, 0),
                    IsEnabled = actionEnabled,
                    HorizontalAlignment = HorizontalAlignment.Stretch
                };
                actionButton.Click += (_, _) =>
                {
                    Close(anchor);
                    onAction();
                };
                stack.Children.Add(actionButton);
            }

            closeButton.Click += (_, _) => Close(anchor);

            _shell = new Border
            {
                Width = BubbleWidth,
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(14, 12, 14, 12),
                Child = stack
            };
            _shell.SetResourceReference(Border.BackgroundProperty, "Brush.Panel");
            _shell.SetResourceReference(Border.BorderBrushProperty, "Brush.Border");
            _shell.BorderThickness = new Thickness(1);
            _shell.Effect = new DropShadowEffect { BlurRadius = 14, ShadowDepth = 3, Opacity = 0.26 };

            // 上指箭头：与气泡同底色的小三角，视觉上"指向" anchor。
            _arrow = new Path
            {
                Data = Geometry.Parse("M 0,7 L 12,7 L 6,0 Z"),
                Width = 12,
                Height = 7,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            _arrow.SetResourceReference(Shape.FillProperty, "Brush.Panel");

            _root = new Grid();
            _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(_arrow, 0);
            Grid.SetRow(_shell, 1);
            _root.Children.Add(_arrow);
            _root.Children.Add(_shell);
            _root.Margin = new Thickness(0, 2, 0, 0); // 箭头与按钮之间留 2px 间隙

            AddVisualChild(_root);

            // anchor 布局变化（窗口缩放、顶栏重排）时重定位；首帧 Measure 完成后算一次。
            anchor.LayoutUpdated += (_, _) => Relayout();
            anchor.Unloaded += (_, _) => Close(anchor);

            // 点气泡外部关闭：窗口级预览按下，事件源不在气泡树内即关闭。
            var win = Window.GetWindow(anchor);
            if (win != null)
            {
                MouseButtonEventHandler handler = null!;
                handler = (s, e) =>
                {
                    if (!_root.IsAncestorOf(e.OriginalSource as DependencyObject ?? _root))
                    {
                        win.PreviewMouseDown -= handler;
                        Close(anchor);
                    }
                };
                win.PreviewMouseDown += handler;
            }
        }

        /// <summary>气泡横居中于 anchor、弹在其下方；越窗时钳到窗口内（不出屏）。</summary>
        private void Relayout()
        {
            _shell.Measure(new Size(BubbleWidth, double.PositiveInfinity));
            double w = BubbleWidth;
            double h = _shell.DesiredSize.Height + _arrow.Height + 2;
            double centerX = _anchor.ActualWidth / 2;

            double x = centerX - w / 2;
            double y = _anchor.ActualHeight + 2;

            if (Window.GetWindow(_anchor) is Window win)
            {
                var origin = _anchor.TransformToVisual(win).Transform(new Point(0, 0));
                if (origin.X + x < MarginFromWindow)
                    x = MarginFromWindow - origin.X;
                if (origin.X + x + w > win.ActualWidth - MarginFromWindow)
                    x = win.ActualWidth - MarginFromWindow - w - origin.X;
                if (origin.Y + y + h > win.ActualHeight - MarginFromWindow)
                    y = win.ActualHeight - MarginFromWindow - h - origin.Y;
                // 箭头跟随锚点：钳制后重新对齐（箭头相对气泡的横向偏移）。
                double arrowLeft = Math.Clamp(centerX - x, 12, w - 24);
                _arrow.Margin = new Thickness(arrowLeft, 0, 0, 0);
            }

            _position = new Point(x, y);
            _measured = true;
            InvalidateArrange();
        }

        protected override int VisualChildrenCount => 1;

        protected override Visual GetVisualChild(int index) => _root;

        protected override Size MeasureOverride(Size constraint)
        {
            _root.Measure(new Size(BubbleWidth, double.PositiveInfinity));
            return AdornedElement is FrameworkElement fe
                ? new Size(fe.ActualWidth, fe.ActualHeight)
                : constraint;
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            if (!_measured) Relayout();
            _root.Arrange(new Rect(_position, _root.DesiredSize));
            return finalSize;
        }
    }
}
