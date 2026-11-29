using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Sinan.App.Controls;

/// <summary>
/// 日期时间输入框：收起态是一枚胶囊输入框，点击弹出"日历 + 时钟"面板。
///
/// 【为什么重做】客户 2026-11-30 反馈上一版"DatePicker + 时/分数字框"太碎；
/// 期望点一下输入框就能看到日期和时钟：日历上点日期、表盘上拨时间。
/// 本控件把三件套收成一处，并保证输入框外观与 `Input.Text` 完全一致。
///
/// 【值语义】<see cref="SelectedValue"/> 是**本地时间**（DateTimeKind 不敏感），
/// 为 null 表示未填（显示 <see cref="Placeholder"/>）。落库前的 UTC 归一化
/// 由 ViewModel 调 <c>AppTime.ComposeUtc</c> 完成，控件不碰时区。
///
/// 【草稿语义】打开面板时拷贝当前值为草稿，日历/表盘只改草稿；
/// 点「确定」才写回 SelectedValue，点「取消」或面板外任意处丢弃——
/// 现场误点不会悄悄改掉已填的时间。
/// </summary>
public partial class DateTimeField : UserControl
{
    /// <summary>草稿值：面板打开期间编辑的对象。</summary>
    private DateTime _draft;

    /// <summary>防止"代码回填日历"触发 SelectedDatesChanged 把草稿又改回去。</summary>
    private bool _syncingCalendar;

    public DateTimeField()
    {
        InitializeComponent();
        Loaded += (_, _) => UpdateDisplay();
        Unloaded += (_, _) => Pop.IsOpen = false;

        // 输入框本体：鼠标点哪都打开；键盘聚焦后 Enter/空格同样打开。
        Shell.MouseLeftButtonUp += (_, e) =>
        {
            Focus();
            Open();
            e.Handled = true;
        };
    }

    // ---------------------------------------------------------------
    // 对外属性
    // ---------------------------------------------------------------

    public static readonly DependencyProperty SelectedValueProperty =
        DependencyProperty.Register(nameof(SelectedValue), typeof(DateTime?), typeof(DateTimeField),
            new FrameworkPropertyMetadata(null,
                FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                (d, _) => ((DateTimeField)d).UpdateDisplay()));

    /// <summary>选中的本地时间；null = 未填。</summary>
    public DateTime? SelectedValue
    {
        get => (DateTime?)GetValue(SelectedValueProperty);
        set => SetValue(SelectedValueProperty, value);
    }

    public static readonly DependencyProperty PlaceholderProperty =
        DependencyProperty.Register(nameof(Placeholder), typeof(string), typeof(DateTimeField),
            new FrameworkPropertyMetadata("选择日期与时间",
                (d, _) => ((DateTimeField)d).UpdateDisplay()));

    /// <summary>未填时的占位文案（结束时间可用"未结束"）。</summary>
    public string Placeholder
    {
        get => (string)GetValue(PlaceholderProperty);
        set => SetValue(PlaceholderProperty, value);
    }

    // ---------------------------------------------------------------
    // 收起态显示
    // ---------------------------------------------------------------

    private void UpdateDisplay()
    {
        var value = SelectedValue;
        if (value.HasValue)
        {
            ValueText.Text = value.Value.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            ValueText.Tag = null;
        }
        else
        {
            ValueText.Text = string.IsNullOrWhiteSpace(Placeholder) ? "选择日期与时间" : Placeholder;
            ValueText.Tag = "Empty";
        }
    }

    // ---------------------------------------------------------------
    // 打开 / 确认 / 取消
    // ---------------------------------------------------------------

    private void Open()
    {
        if (!IsEnabled || Pop.IsOpen) return;

        var now = DateTime.Now;
        var seed = SelectedValue ?? now;
        _draft = new DateTime(seed.Year, seed.Month, seed.Day,
            seed.Hour, seed.Minute, 0);

        _syncingCalendar = true;
        Cal.DisplayDate = _draft.Date;
        Cal.SelectedDate = _draft.Date;
        _syncingCalendar = false;

        Clock.Hour = _draft.Hour;
        Clock.Minute = _draft.Minute;
        Clock.Mode = ClockFace.ClockMode.Hour;
        UpdateHeader();

        Pop.IsOpen = true;
    }

    /// <summary>打开后把面板水平居中在输入框下方；靠近屏幕边缘时由系统自行收拢。</summary>
    private void OnPopOpened(object? sender, EventArgs e)
    {
        if (Pop.Child is not FrameworkElement child) return;
        child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var width = child.DesiredSize.Width;
        Pop.HorizontalOffset = Math.Min(0, (ActualWidth - width) / 2);
    }

    private void OnPopClosed(object? sender, EventArgs e) => _syncingCalendar = false;

    private void OnConfirmClick(object sender, RoutedEventArgs e)
    {
        SelectedValue = _draft;
        Pop.IsOpen = false;
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        Pop.IsOpen = false;
    }

    // ---------------------------------------------------------------
    // 日历 / 时钟
    // ---------------------------------------------------------------

    private void OnCalendarSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (_syncingCalendar) return;
        var date = Cal.SelectedDate ?? DateTime.Today;
        _draft = new DateTime(date.Year, date.Month, date.Day,
            _draft.Hour, _draft.Minute, 0);
    }

    /// <summary>
    /// 表盘选值：选完小时自动切到分钟（与手机系统时间选择器一致）；
    /// 选分钟只更新草稿，等用户点「确定」。顶部"时/分"也可手动切回。
    /// </summary>
    private void OnClockValuePicked(object? sender, int value)
    {
        if (Clock.Mode == ClockFace.ClockMode.Hour)
        {
            _draft = new DateTime(_draft.Year, _draft.Month, _draft.Day,
                Math.Clamp(value, 0, 23), _draft.Minute, 0);
            Clock.Hour = _draft.Hour;
            Clock.Mode = ClockFace.ClockMode.Minute;
        }
        else
        {
            _draft = new DateTime(_draft.Year, _draft.Month, _draft.Day,
                _draft.Hour, Math.Clamp(value, 0, 59), 0);
            Clock.Minute = _draft.Minute;
        }
        UpdateHeader();
    }

    private void OnHourHeaderClick(object sender, MouseButtonEventArgs e)
    {
        Clock.Mode = ClockFace.ClockMode.Hour;
        UpdateHeader();
        e.Handled = true;
    }

    private void OnMinuteHeaderClick(object sender, MouseButtonEventArgs e)
    {
        Clock.Mode = ClockFace.ClockMode.Minute;
        UpdateHeader();
        e.Handled = true;
    }

    /// <summary>顶部大号时分文本 + "当前正在拨哪一位"的强调态。</summary>
    private void UpdateHeader()
    {
        HourText.Text = _draft.Hour.ToString("00", CultureInfo.InvariantCulture);
        MinuteText.Text = _draft.Minute.ToString("00", CultureInfo.InvariantCulture);
        HourText.Tag = Clock.Mode == ClockFace.ClockMode.Hour ? "Active" : null;
        MinuteText.Tag = Clock.Mode == ClockFace.ClockMode.Minute ? "Active" : null;
    }

    // ---------------------------------------------------------------
    // 键盘
    // ---------------------------------------------------------------

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Space)
        {
            Open();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && Pop.IsOpen)
        {
            Pop.IsOpen = false;
            e.Handled = true;
        }
        base.OnPreviewKeyDown(e);
    }
}
