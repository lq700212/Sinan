using System.Windows;
using System.Windows.Controls;
using Kaleidoscope.UI.Views;
using Sinan.App.Services;
using Sinan.App.ViewModels;

namespace Sinan.App.Views;

/// <summary>修改密码弹窗：code-behind 只做 PasswordBox → VM 回传与事件翻 DialogResult。</summary>
public partial class ChangePasswordDialog : ChromeDialogWindow
{
    protected override bool UseLayeredWindow => false;

    private ChangePasswordDialogViewModel? _viewModel;

    public ChangePasswordDialog()
    {
        InitializeComponent();
    }

    /// <summary>由 DialogService 在 ShowDialog 前调用。</summary>
    public void Load(App app, ChangePasswordRequest request)
    {
        _viewModel = new ChangePasswordDialogViewModel(app, request);
        DataContext = _viewModel;

        _viewModel.Changed += (_, _) =>
        {
            DialogResult = true;
            Close();
        };
        _viewModel.Cancelled += (_, _) =>
        {
            DialogResult = false;
            Close();
        };
    }

    private void OnOldPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (sender is PasswordBox box) _viewModel?.SetOldPassword(box.Password);
    }

    private void OnNewPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (sender is PasswordBox box) _viewModel?.SetNewPassword(box.Password);
    }

    private void OnConfirmPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (sender is PasswordBox box) _viewModel?.SetConfirmPassword(box.Password);
    }
}
