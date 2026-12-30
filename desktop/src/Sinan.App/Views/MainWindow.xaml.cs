using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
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

        // 主题揭示过渡可能还在播（覆盖层/光晕/按钮投影层挂在 ShellRoot 上）：
        // 关窗/登出前先按库纪律打断并清掉覆盖层，避免残留元素或动画回调挂在已关闭窗口上。
        KxThemeRevealTransition.CancelCurrent();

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
