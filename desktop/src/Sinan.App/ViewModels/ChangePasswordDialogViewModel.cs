using System;
using Sinan.App.Mvvm;
using Sinan.App.Services;

namespace Sinan.App.ViewModels;

/// <summary>
/// 修改密码：旧密码 + 新密码 + 确认密码，就地报错不关弹窗。
/// 落库直接走 UserRepository.ChangePassword（PBKDF2 校验旧密码后重哈希），
/// 与手机端 /api/auth/change-password 是同一仓储、同一套错误码。
/// </summary>
public sealed class ChangePasswordDialogViewModel : ObservableObject
{
    private readonly App _app;
    private readonly ChangePasswordRequest _request;
    private string _oldPassword = "";
    private string _newPassword = "";
    private string _confirmPassword = "";
    private string _errorMessage = "";
    private bool _isBusy;

    public ChangePasswordDialogViewModel(App app, ChangePasswordRequest request)
    {
        _app = app;
        _request = request;

        SubmitCommand = new RelayCommand(() => _ = SubmitAsync(), CanSubmit);
        CancelCommand = new RelayCommand(() => Cancelled?.Invoke(this, EventArgs.Empty));
    }

    public event EventHandler? Changed;
    public event EventHandler? Cancelled;

    public string AccountDisplay => $"{_request.DisplayName}（{_request.EmployeeNo}）";

    public string OldPassword
    {
        get => _oldPassword;
        set
        {
            _oldPassword = value;
            ClearError();
            SubmitCommand.RaiseCanExecuteChanged();
        }
    }

    public string NewPassword
    {
        get => _newPassword;
        set
        {
            _newPassword = value;
            ClearError();
            SubmitCommand.RaiseCanExecuteChanged();
        }
    }

    public string ConfirmPassword
    {
        get => _confirmPassword;
        set
        {
            _confirmPassword = value;
            ClearError();
            SubmitCommand.RaiseCanExecuteChanged();
        }
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (!SetProperty(ref _errorMessage, value)) return;
            OnPropertyChanged(nameof(HasError));
        }
    }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public RelayCommand SubmitCommand { get; }
    public RelayCommand CancelCommand { get; }

    /// <summary>PasswordBox 不支持绑定，由 code-behind 回传（View 只留 glue）。</summary>
    public void SetOldPassword(string value) => OldPassword = value;
    public void SetNewPassword(string value) => NewPassword = value;
    public void SetConfirmPassword(string value) => ConfirmPassword = value;

    private bool CanSubmit() =>
        !_isBusy && _oldPassword.Length > 0 && _newPassword.Length > 0 && _confirmPassword.Length > 0;

    private async System.Threading.Tasks.Task SubmitAsync()
    {
        if (!CanSubmit()) return;

        if (!string.Equals(_newPassword, _confirmPassword, StringComparison.Ordinal))
        {
            ErrorMessage = "两次输入的新密码不一致。";
            return;
        }

        _isBusy = true;
        SubmitCommand.RaiseCanExecuteChanged();
        try
        {
            var userId = _app.Session.User?.Id ?? "";
            // PBKDF2 校验+重哈希在后台线程跑，避免弹窗掉帧。
            var error = await System.Threading.Tasks.Task.Run(
                () => _app.Users.ChangePassword(userId, _oldPassword, _newPassword));
            if (error != null)
            {
                ErrorMessage = error switch
                {
                    "password_wrong" => "旧密码不正确，请重新输入。",
                    "password_weak" => "新密码至少 6 位。",
                    "user_not_found" => "当前账号已失效，请重新登录。",
                    _ => $"修改失败：{error}"
                };
                return;
            }

            AppLog.Info($"修改密码成功：{_request.EmployeeNo}");

            // 旧密码已失效：清掉登录页「记住密码」保存的密文，避免下次自动填充旧密码。
            var prefs = UiPrefsStore.Current;
            if (prefs.RememberPassword || !string.IsNullOrEmpty(prefs.ProtectedPassword))
            {
                prefs.RememberPassword = false;
                prefs.ProtectedPassword = "";
                UiPrefsStore.Save();
            }

            Changed?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            AppLog.Error("修改密码失败", ex);
            ErrorMessage = $"修改失败：{ex.Message}";
        }
        finally
        {
            _isBusy = false;
            SubmitCommand.RaiseCanExecuteChanged();
        }
    }

    private void ClearError()
    {
        if (HasError) ErrorMessage = "";
    }
}
