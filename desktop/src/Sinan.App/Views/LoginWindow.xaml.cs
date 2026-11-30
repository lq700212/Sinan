using System.Windows;
using System.Windows.Controls;
using Sinan.App.ViewModels;
using Sinan.Core.Models;

namespace Sinan.App.Views;

/// <summary>
/// 登录窗。code-behind 只做三件 glue：
/// ① PasswordBox → ViewModel（WPF 安全设计不支持绑定密码）；
/// ② 登录成功后开主窗并关闭自己；
/// ③ 关闭按钮。
/// 所有业务判断（校验、记住工号、失败文案）都在 <see cref="LoginViewModel"/>。
/// </summary>
public partial class LoginWindow : Kaleidoscope.UI.Views.ChromeBorderlessWindow
{
    private readonly LoginViewModel _viewModel;

    /// <summary>
    /// 关掉分层窗口：WPF 分层窗（AllowsTransparency=True）会全局禁用 ClearType，
    /// 登录页大量 9.5~11px 中文会糊成灰度块。改走非分层 + SetWindowRgn 物理圆角，
    /// 文字恢复 ClearType（圆角边缘为 1bit 硬裁剪，18px 下观感可接受）。
    /// </summary>
    protected override bool UseLayeredWindow => false;

    public LoginWindow()
    {
        InitializeComponent();
        _viewModel = new LoginViewModel(App.Instance);
        DataContext = _viewModel;
        _viewModel.LoginSucceeded += OnLoginSucceeded;
        Loaded += (_, _) =>
        {
            // 记住的密码要在 PasswordBox 上显式回填（WPF 出于安全不支持绑定 Password）。
            // 已经具备一键进入条件时把焦点放到「进入」按钮，按回车即可。
            if (_viewModel.HasRememberedPassword)
            {
                PasswordInput.Password = _viewModel.Password;
                SubmitButton.Focus();
            }
            else if (!string.IsNullOrWhiteSpace(_viewModel.EmployeeNo))
            {
                PasswordInput.Focus();
            }
            else
            {
                EmployeeNoBox.Focus();
            }
        };
        Closed += OnClosed;
    }

    /// <summary>
    /// 品牌区任意位置点击 → 在水波层激起浪花。
    /// 水波层自身 IsHitTestVisible=false，点击由这个有背景的 Border 接住；
    /// 输入框/按钮会自己处理事件，不会冒泡到这里，所以不会"点哪都出浪"。
    /// </summary>
    private void OnBrandAreaMouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        => BrandRipples.Splash(e.GetPosition(BrandRipples));

    private void OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (sender is PasswordBox box) _viewModel.SetPassword(box.Password);
    }

    private void OnConfirmPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (sender is PasswordBox box) _viewModel.SetConfirmPassword(box.Password);
    }

    /// <summary>注册模式头像圈：选图 → 裁剪弹窗（QQ/微信式圆形裁剪）→ VM 暂存 PNG，注册成功后落 avatars/。</summary>
    private void OnRegisterAvatarClick(object sender, RoutedEventArgs e)
    {
        var path = App.Instance.Dialogs.PickOpenFile(
            "图片文件 (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg", "选择头像图片");
        if (path == null) return;

        var png = App.Instance.Dialogs.CropAvatar(path);
        if (png != null) _viewModel.SetAvatar(png);
    }

    private void OnLoginSucceeded(object? sender, User user)
    {
        AppLog.Info($"打开主窗口：{user.Name}");
        var main = new MainWindow();
        Application.Current.MainWindow = main;
        main.Show();
        Close();
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnClosed(object? sender, System.EventArgs e)
    {
        // 用户直接关窗（未登录）→ 整个应用退出；登录成功时主窗已经接管。
        if (!App.Instance.Session.IsAuthenticated)
        {
            Application.Current.Shutdown();
        }
    }
}
