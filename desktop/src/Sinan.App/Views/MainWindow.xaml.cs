using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Kaleidoscope.UI.Views;
using Sinan.App.Mvvm;
using Sinan.App.Services;
using Sinan.App.ViewModels;

namespace Sinan.App.Views;

/// <summary>
/// 主壳窗口。code-behind 只保留窗口级 glue：
/// 最小化/最大化/关闭、登出换窗、新建问题弹窗、异步命令异常兜底。
/// 导航与页面生命周期全部在 <see cref="ShellViewModel"/>。
/// </summary>
public partial class MainWindow : ChromeBorderlessWindow
{
    private readonly ShellViewModel _shell;
    private bool _switchingWindow;
    /// <summary>主题图标过渡进行中：快速连点只认第一下，避免动画互相覆盖。</summary>
    private bool _themeSwitching;

    /// <summary>
    /// 关掉分层窗口：WPF 分层窗（AllowsTransparency=True）会全局禁用 ClearType，
    /// 主界面大量 9.5~11.5px 中文会糊成灰度块。改走非分层 + SetWindowRgn 物理圆角，
    /// 文字恢复 ClearType（圆角边缘为 1bit 硬裁剪，18px 下观感可接受）。
    /// </summary>
    protected override bool UseLayeredWindow => false;

    public MainWindow()
    {
        InitializeComponent();

        _shell = new ShellViewModel(App.Instance);
        DataContext = _shell;

        _shell.SignOutRequested += OnSignOutRequested;
        _shell.ChangePasswordRequested += OnChangePasswordRequested;
        _shell.EditProfileRequested += OnEditProfileRequested;
        _shell.NewIssueRequested += OnNewIssueRequested;
        AsyncRelayCommand.UnhandledError += OnAsyncCommandError;
        Closed += OnClosed;
        Loaded += OnLoadedForPairReminder;

#if DEBUG
        // 圆角自检（库 Kaleidoscope.UI.Views.KxRadiusAudit，V2.3.8 起）：
        // 自动扫可视树里"CornerRadius 超过短边一半"的 Border——WPF 会把横/纵半径分别钳制，
        // 端头画成椭圆，就是用户说的"圆角太尖"。命中只写日志，不弹窗、不打断流程。
        // 首屏在 ContentRendered 后扫；页面切换等布局完成（ContextIdle）再扫，避免 ActualWidth=0 漏检。
        ContentRendered += (_, _) => AuditRoundedCorners("首屏渲染");
        _shell.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(ShellViewModel.CurrentPage)) return;
            Dispatcher.BeginInvoke(new Action(() => AuditRoundedCorners("页面切换")),
                DispatcherPriority.ContextIdle);
        };
#endif
    }

    private void OnMinimizeClick(object sender, RoutedEventArgs e) =>
        WindowState = WindowState.Minimized;

    // ------------------------------------------------------------------
    // 每日首启 · 手机联机提醒
    // ------------------------------------------------------------------

    /// <summary>
    /// 主窗加载后延迟弹一次"手机联机"提醒气泡（挂在顶栏手机图标下方）：
    /// 每天只弹一次（UiPrefs.PairReminderDate 记录当天日期）；点气泡里的"扫码联机"、
    /// 主动点手机图标、或点关闭，都算当天已提醒，同一工作日内不再打扰。
    /// 延迟 2.5s：等用户进入主界面安顿下来再提醒，避免首帧弹窗抢视线。
    /// 冒烟/演示模式（--seed-demo）不弹——ui_smoke 截图与现场演示都不需要它。
    /// </summary>
    private void OnLoadedForPairReminder(object sender, RoutedEventArgs e)
    {
        if (App.Instance.Args.Contains("--seed-demo")) return;

        var timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(2.5)
        };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            ShowPairReminderBubbleOnce();
        };
        timer.Start();
    }

    /// <summary>按"当天未提醒过"弹气泡；记录日期后才弹，保证任何退出路径下当天不会重复弹。</summary>
    private void ShowPairReminderBubbleOnce()
    {
        if (PairPhoneButton is not { IsLoaded: true }) return;

        var today = DateTime.Today.ToString("yyyy-MM-dd");
        var prefs = UiPrefsStore.Current;
        if (prefs.PairReminderDate == today) return;
        prefs.PairReminderDate = today;
        UiPrefsStore.Save();

        var server = App.Instance.SyncServer;
        var running = server is { IsRunning: true };
        var message = running
            ? "同步服务已就绪：手机端「同步」页扫码即可配对，现场问题与照片实时回传。"
            : $"同步服务未运行（{server?.LastError ?? "端口被占用或未装配"}），扫码前请先排查。";
        var bubble = Controls.HintBubble.Show(PairPhoneButton, "手机联机", message,
            "扫码联机", () => _shell.ShowPairQrCommand.Execute(null), running);

        // 气泡出现期间让手机按钮按节奏轻晃（KxIconButton.IsNudging）：
        // 用户往往只看到气泡、不知道它挂在哪个按钮上；晃动把视线直接带过去。
        // 气泡关闭（点扫码联机 / 点 × / 点外部 / 窗口关闭）即停，不长期打扰。
        PairPhoneButton.IsNudging = true;
        bubble.Closed += (_, _) => PairPhoneButton.IsNudging = false;
    }

    private void OnMaximizeClick(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnNewIssueRequested(object? sender, EventArgs e)
    {
        var dialog = new NewIssueDialog { Owner = this };
        if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.CreatedIssueId))
        {
            // 新建后壳层计数/台账徽标必须跟着变，否则仍显示旧条数（36 条）。
            _shell.NotifyDataChanged();
            _shell.NavigateToIssue(dialog.CreatedIssueId);
        }
    }

    /// <summary>
    /// 账号胶囊左键弹出账号菜单（修改密码 / 退出登录）。
    /// ContextMenu 默认只有右键才弹，这里手动 Placement 到胶囊下方。
    /// </summary>
    private void OnAccountClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.ContextMenu == null) return;
        button.ContextMenu.PlacementTarget = button;
        button.ContextMenu.Placement = PlacementMode.Bottom;
        button.ContextMenu.PlacementRectangle = new Rect(0, button.ActualHeight, 0, 0);
        button.ContextMenu.IsOpen = true;
    }

    /// <summary>
    /// 顶栏主题按钮：先播图标过渡，再切主题。
    /// 不能直接把 Command 绑到按钮上——Command 会在点击瞬间换掉整窗资源字典，
    /// 图标来不及过渡，看起来就是"月亮突然变太阳"。
    /// </summary>
    private void OnThemeToggleClick(object sender, RoutedEventArgs e) =>
        _ = PlayThemeSwitchAsync();

    /// <summary>
    /// 深浅主题的图标过渡。两个方向都只走一条**单向链**，每一段的起点形状都等于上一段终点：
    /// · 浅 → 深：线描月牙 →(注墨) 实心月牙 →(变圆) 满月 →(绽放) 太阳；
    /// · 深 → 浅：太阳 →(收光) 满月 →(变缺) 实心月牙 →(抽墨) 线描月牙。
    ///
    /// 【关键：实心 ↔ 空心必须同源变形】月牙的线描态与实心态由同一个 MoonPhaseGlyph 绘制，
    /// 两态之间只动画 FillOpacity / StrokeOpacity（互补），几何不动——轮廓永远重合。
    /// 早期版本用"实心图形淡出 + 线描图形淡入"两套图形交叉，填充与描边的视觉重量差一个
    /// 数量级，看起来就是"实心突然消失"（2026-11-30 用户两次反馈）。
    /// </summary>
    private async Task PlayThemeSwitchAsync()
    {
        if (_themeSwitching) return;
        _themeSwitching = true;

        try
        {
            if (!_shell.IsDarkTheme)
                await PlayMoonToSunAsync();
            else
                await PlaySunToMoonAsync();
        }
        catch (Exception ex)
        {
            // 动效是锦上添花，绝不能因为它把主题切换卡死；记录后由 finally 收尾。
            AppLog.Warn($"主题切换动效异常：{ex.Message}");
        }
        finally
        {
            ClearThemeGlyphAnimations();
            _themeSwitching = false;
        }
    }

    /// <summary>
    /// 浅 → 深：月亮"注墨 → 变圆"，最后绽成太阳。三段共 0.44s。
    /// </summary>
    private async Task PlayMoonToSunAsync()
    {
        // ① 注墨（0.12s）：同一月牙轮廓，描边淡出、填充淡入。
        //    形状全程不动，视觉上是"墨水把线描月牙填满"，不会出现两套月牙交叉。
        await ThemeMoonPhase.PlayInkAsync(0.12, 0, 1);

        // ② 月牙 → 满月（0.16s）：Phase 1→0，月亮慢慢变圆满，没有倒退。
        await ThemeMoonPhase.PlayPhaseAsync(0.16, 1, 0);

        // ③ 满月 → 太阳（0.16s）：满月缩小淡出，太阳从同样小的尺寸放大淡入。
        //    两者同中心、同为"圆形主体"，交叉时读作"实心圆碎成光芒"，而不是换了图标。
        //    主题在这一拍切换：背景变暗与太阳亮起同步。
        _shell.ToggleThemeCommand.Execute(null);
        FadeTo(ThemeMoonPhase, 0, 0.16);
        ScaleTo(ThemeMoonPhaseScale, 0.72, 0.16);
        FadeTo(ThemeSunGlyph, 1, 0.16);
        ScaleTo(ThemeSunScale, 0.72, 1, 0.16);
        await Task.Delay(160);
    }

    /// <summary>
    /// 深 → 浅：太阳"收光"成满月，再一路变缺、抽墨成线描月牙。三段共 0.44s，与反方向对称。
    /// </summary>
    private async Task PlaySunToMoonAsync()
    {
        // ① 太阳 → 满月（0.16s）：太阳缩小淡出，满月从同样小的尺寸放大淡入。
        //    月相先摆成"实心满月"再淡入，避免先冒出一圈空心线再被填充的闪变。
        ThemeMoonPhase.Phase = 0;
        ThemeMoonPhase.FillOpacity = 1;
        ThemeMoonPhase.StrokeOpacity = 0;
        _shell.ToggleThemeCommand.Execute(null);
        FadeTo(ThemeSunGlyph, 0, 0.16);
        ScaleTo(ThemeSunScale, 0.72, 0.16);
        FadeTo(ThemeMoonPhase, 1, 0.16);
        ScaleTo(ThemeMoonPhaseScale, 0.72, 1, 0.16);
        await Task.Delay(160);

        // ② 满月 → 月牙（0.16s）：Phase 0→1。
        await ThemeMoonPhase.PlayPhaseAsync(0.16, 0, 1);

        // ③ 抽墨（0.12s）：同一月牙轮廓，填充淡出、描边淡入 → 与静态线描图标严格重合。
        await ThemeMoonPhase.PlayInkAsync(0.12, 1, 0);
    }

    /// <summary>
    /// 透明度缓动过渡（从元素当前 Opacity 到 <paramref name="to"/>）。
    /// 用 <see cref="FillBehavior.HoldEnd"/> 保持终态，最后由
    /// <see cref="ClearThemeGlyphAnimations"/> 统一清掉、交还给 XAML 触发器。
    /// </summary>
    private static void FadeTo(UIElement target, double to, double seconds)
    {
        target.BeginAnimation(OpacityProperty,
            new DoubleAnimation(target.Opacity, to, TimeSpan.FromSeconds(seconds))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut },
                FillBehavior = FillBehavior.HoldEnd
            });
    }

    /// <summary>缩放过渡（X/Y 同值）：从 <paramref name="from"/> 到 <paramref name="to"/>。</summary>
    private static void ScaleTo(ScaleTransform scale, double from, double to, double seconds)
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseInOut };
        var duration = TimeSpan.FromSeconds(seconds);
        scale.BeginAnimation(ScaleTransform.ScaleXProperty,
            new DoubleAnimation(from, to, duration) { EasingFunction = ease, FillBehavior = FillBehavior.HoldEnd });
        scale.BeginAnimation(ScaleTransform.ScaleYProperty,
            new DoubleAnimation(from, to, duration) { EasingFunction = ease, FillBehavior = FillBehavior.HoldEnd });
    }

    /// <summary>缩放过渡（X/Y 同值）：从当前 ScaleX 到 <paramref name="to"/>。</summary>
    private static void ScaleTo(ScaleTransform scale, double to, double seconds) =>
        ScaleTo(scale, scale.ScaleX, to, seconds);

    /// <summary>
    /// 清掉主题图标上的临时动画，把控制权交还给 XAML 里的 <c>IsDarkTheme</c> 触发器。
    /// 月相层同时复位成"线描月牙 + 由触发器决定显隐"（正常路径已走到终态；
    /// 这里兜底异常/快速连点留下的中间态）。
    /// </summary>
    private void ClearThemeGlyphAnimations()
    {
        ThemeSunGlyph.BeginAnimation(OpacityProperty, null);
        ThemeSunScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        ThemeSunScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        ThemeMoonPhaseScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        ThemeMoonPhaseScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        ThemeMoonPhase.Reset();
    }

    private void OnSignOutRequested(object? sender, EventArgs e)
    {
        // 不再做二次确认：账号菜单里的"退出登录"本身就是明确操作，且退出无破坏性
        //（数据只落本机库，重新登录即恢复）——退出后登录窗可换任意工号，即切换账号。
        AppLog.Info($"退出登录：{App.Instance.Session.DisplayName}");
        _switchingWindow = true;
        App.Instance.Session.SignOut();

        var login = new LoginWindow();
        Application.Current.MainWindow = login;
        login.Show();
        Close();
    }

    private void OnChangePasswordRequested(object? sender, EventArgs e)
    {
        var user = App.Instance.Session.User;
        if (user == null) return;
        App.Instance.Dialogs.ChangePassword(new ChangePasswordRequest
        {
            EmployeeNo = user.EmployeeNo,
            DisplayName = user.Name
        });
    }

    private void OnEditProfileRequested(object? sender, EventArgs e)
    {
        var user = App.Instance.Session.User;
        if (user == null) return;
        var saved = App.Instance.Dialogs.EditProfile(new EditProfileRequest
        {
            EmployeeNo = user.EmployeeNo,
            DisplayName = user.Name,
            Avatar = user.Avatar
        });
        // 顶栏昵称/头像随保存立即刷新；Session.User 是快照，重读库再回填。
        if (saved && App.Instance.Session.User != null)
        {
            var refreshed = App.Instance.Users.GetById(App.Instance.Session.User.Id);
            if (refreshed != null) App.Instance.Session.SignIn(refreshed);
            _shell.RefreshUser();
        }
    }

    private void OnAsyncCommandError(object? sender, Exception ex)
    {
        // 命令内已记录日志；这里只补一个可读提示，绝不让进程退出。
        Dispatcher.Invoke(() =>
            App.Instance.Dialogs.Alert("操作未完成", ex.Message));
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        AsyncRelayCommand.UnhandledError -= OnAsyncCommandError;

        // 登出时新登录窗已经接管；用户直接关主窗则整个应用退出。
        if (!_switchingWindow) Application.Current.Shutdown();
    }

#if DEBUG
    /// <summary>
    /// 开发期圆角自检：扫描当前可视树（含 ControlTemplate 展开的元素），
    /// 把"半径超过短边一半、会被 WPF 画成椭圆"的 Border 写进日志。
    /// 只在 Debug 构建编译；发布版零开销。判据与修复方式见库内 KxRadiusAudit 类注释。
    /// </summary>
    private void AuditRoundedCorners(string stage)
    {
        int hits = KxRadiusAudit.Scan(this, msg => AppLog.Warn($"[圆角自检·{stage}] {msg}"));
        if (hits > 0)
            AppLog.Warn($"[圆角自检·{stage}] 共 {hits} 处会被画成椭圆，改用 KxCapsuleBorder / CapsuleRadiusConverter。");
        else
            AppLog.Info($"[圆角自检·{stage}] 通过：未发现会被画成椭圆的圆角。");
    }
#endif
}
