using System;
using System.Windows;
using System.Windows.Media;
using Kaleidoscope.UI.Views;

namespace Sinan.App.Services;

public enum ThemeKind
{
    Light,
    Dark
}

/// <summary>
/// 明/暗主题切换（唯一换肤入口：顶栏按钮、设置页按钮、启动初始化都走这里）。
///
/// 机制：App.xaml 的 MergedDictionaries 固定为 [0]=主题键板、[1]=控件样式。
/// 切主题只整体替换索引 0 的字典，控件样式里的 DynamicResource 自动跟随，
/// 页面代码不出现任何色值（desktop/AGENTS.md 第 4 节：只允许引用主题键）。
///
/// 切换动效（Kaleidoscope.UI V2.11.14 起；V2.11.18 / V2.11.19 最新实现）：
///   主窗可见时交给库内 <see cref="KxThemeRevealTransition.TryPlayForApplication"/> 播
///   "围绕顶栏主题按钮的圆形揭示"——先给旧界面拍一张快照（V2.11.19 起旧图优先
///   PrintWindow 直抓窗口表面 + 按内容根圆角重建四角 alpha，失败自动回退 RTB），
///   再在回调里换字典、同步 UpdateLayout 刷新新主题后拍新图，然后按方向揭开新主题
///   （整窗 560ms，边界是一圈主色柔光带，柔边渐变不画硬圆线）：
///     · 切浅色（顶栏太阳 → 月亮）：透明孔从按钮轮廓向外扩散，把旧图推开（converge: false）；
///     · 切深色（月亮 → 太阳）：旧图完整盖住整窗、从四周向按钮圆心收缩（converge: true），
///       旧图上方叠按钮镜像 stage——V2.11.18 起新旧两套 stage（旧/新快照底色 + 旧/新前景色）
///       按揭示遮罩权重逐像素混合，收进按钮区后自然切到新按钮，收尾驻留只用新 stage
///       （不再残留旧浅色圆盘）。
///   揭示 560ms 只负责整窗换色；按钮自身的连续形变（SunMoonGlyph，0.64s）在点击瞬间就开始，
///   揭示结束后继续把余下的光芒 / 月相做完。
///   宿主结构前提（V2.11.19）：Window.Content 是带底色的根 Border（圆角可取自 Clip 或
///   Border.CornerRadius）、内部有 Panel 作覆盖层宿主；司南 MainWindow 即此结构。
///   启动阶段窗口未显示、最小化、找不到按钮/宿主或离屏测试时库返回 false（不调用回调），
///   这里直接落 <see cref="ApplyCore"/> 同步换字典，不播动画。
///
/// 持久化走 <see cref="UiPrefsStore"/>（与数据库同根 ui.json）；读取失败一律回落浅色。
/// 顶栏按钮（TwoWay 绑定写回 IsDarkTheme）、设置页按钮、启动初始化最终都落到这里，
/// 所以"写回偏好"收在 <see cref="ApplyCore"/> 一处，避免某条入口切了主题却没记住。
/// </summary>
public static class ThemeManager
{
    private const int ThemeDictionaryIndex = 0;

    /// <summary>是否已经完成启动初始化（Initialize 之后。启动阶段不播揭示过渡）。</summary>
    private static bool _initialized;

    public static ThemeKind Current { get; private set; } = ThemeKind.Light;

    public static event EventHandler? Changed;

    /// <summary>组合根在创建主窗之前调用：初始化偏好、读上次选择、应用键板（不播过渡）。</summary>
    public static void Initialize(string dataRoot)
    {
        UiPrefsStore.Initialize(dataRoot);
        Current = UiPrefsStore.Current.Theme == "dark" ? ThemeKind.Dark : ThemeKind.Light;
        // 启动时窗口还没显示，直接换字典即可；不要走 Apply（那里会尝试找可见窗口播揭示）。
        ApplyCore(Current);
        _initialized = true;
    }

    /// <summary>明↔暗翻转（设置页按钮等不关心目标方向的入口用）。</summary>
    public static void Toggle()
    {
        Apply(Current == ThemeKind.Light ? ThemeKind.Dark : ThemeKind.Light);
    }

    /// <summary>
    /// 切到指定主题。主窗可见时走库内圆形揭示过渡，否则直接换字典。
    /// <para>
    /// 注意：<see cref="KxThemeRevealTransition.TryPlayForApplication"/> 返回 true 表示
    /// 回调 <see cref="ApplyCore"/> 已经同步执行过（字典与 Current 均已换好），只是外层
    /// 覆盖层还在播揭示动画；返回 false 表示库没接手（启动/最小化/离屏），需要我们立即换肤。
    /// </para>
    /// </summary>
    public static void Apply(ThemeKind kind)
    {
        // 已经是目标主题就什么都不做：避免同一主题被重复设值时误播一次"原地揭示"
        // （此时按钮不换姿态、揭示方向也失去意义）。启动初始化不走这里，不受影响。
        if (_initialized && kind == Current) return;

        bool dark = kind == ThemeKind.Dark;

        // 揭示方向跟实际切换方向一致：切深色（月亮→太阳）= 四周向按钮圆心收缩；
        // 切浅色（太阳→月亮）= 从按钮轮廓向外扩散。库自动找可见主窗与顶栏 KxThemeSwitchButton 做圆心。
        if (KxThemeRevealTransition.TryPlayForApplication(
                () => ApplyCore(kind),
                ResolveRevealAccent,
                converge: dark))
        {
            return;
        }

        ApplyCore(kind);
    }

    /// <summary>
    /// 真正替换主题字典并广播 <see cref="Changed"/>（必须在 UI 线程同步调用）。
    /// <para>
    /// 揭示过渡期间它作为 applyTheme 回调在"旧图已盖好、动画未开始"的那一刻执行，
    /// 这样屏幕不会先闪一帧新主题；直接调用时就是普通的同步换肤。
    /// </para>
    /// </summary>
    private static void ApplyCore(ThemeKind kind)
    {
        var app = Application.Current;
        if (app != null)
        {
            var dictionaries = app.Resources.MergedDictionaries;
            // 必须用"程序集限定"的绝对 pack URI：相对 URI 的解析基准是入口程序集，
            // 产品进程里恰好是 Sinan，但被测试宿主/其它壳加载时会去错误的程序集找资源
            // （实测单元测试里直接报"找不到资源 themes/sinan.light.xaml"）。
            var assemblyName = typeof(ThemeManager).Assembly.GetName().Name;
            var source = new Uri(
                $"pack://application:,,,/{assemblyName};component/Themes/Sinan.{kind}.xaml",
                UriKind.Absolute);
            var dictionary = new ResourceDictionary { Source = source };

            // 先构造新字典再整体替换：直接改 Source 会让控件短暂取不到键，出现白底闪烁。
            if (dictionaries.Count > ThemeDictionaryIndex)
                dictionaries[ThemeDictionaryIndex] = dictionary;
            else
                dictionaries.Insert(0, dictionary);
        }

        Current = kind;

        // 持久化偏好（与上面换字典同一条同步链）：顶栏按钮 TwoWay 写回走 Apply、
        // 设置页走 Toggle、启动走 Initialize，三条入口在这里统一落盘；值没变不重复写。
        string theme = kind == ThemeKind.Dark ? "dark" : "light";
        if (!string.Equals(UiPrefsStore.Current.Theme, theme, StringComparison.Ordinal))
        {
            UiPrefsStore.Current.Theme = theme;
            UiPrefsStore.Save();
        }

        Changed?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>
    /// 揭示边界柔光带的主色（换肤之后调用，拿到的是新主题的键板）。
    /// 读不到时返回透明色（A=0），库会按顶栏按钮配色自动回落（RippleBrush → GlowBrush → HoverForeground）。
    /// </summary>
    private static Color ResolveRevealAccent()
    {
        return Application.Current?.TryFindResource("Brush.Primary") is SolidColorBrush brush
            ? brush.Color
            : Colors.Transparent;
    }
}
