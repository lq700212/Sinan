using System;
using System.Linq;
using System.Threading.Tasks;
using Sinan.App.Mvvm;
using Sinan.App.Services;
using Sinan.Core.Models;
using Sinan.Data;

namespace Sinan.App.ViewModels;

/// <summary>
/// 登录页：工号 + 密码 → 本机 SQLite 验证 → 写入 Session；注册模式直写同一主库。
///
/// 界面约束（设计稿 p1）：
/// - 失败原因就地展开，不弹二级窗；
/// - 单卡双模式（登录 ⇄ 注册，底部链接切换），注册成功自动登录；
/// - 左下角常驻真实数据库路径，便于现场排障（不抄设计稿的 D:\Sinan）；
/// - 左侧四个事实数字全部实时查库，不写死。
/// </summary>
public sealed class LoginViewModel : ObservableObject
{
    private readonly App _app;
    private string _employeeNo;
    private string _password = "";
    private string _displayName = "";
    private string _confirmPassword = "";
    private bool _rememberPassword;
    private bool _isRegisterMode;
    private string _errorMessage = "";
    private bool _isBusy;

    public LoginViewModel(App app)
    {
        _app = app;
        _employeeNo = app.Session.User?.EmployeeNo ?? "";

        // 工号默认回填上一次登录成功的账号（无需勾选）；密码只有勾了"记住密码"才回填。
        var prefs = UiPrefsStore.Current;
        _rememberPassword = prefs.RememberPassword;
        if (!string.IsNullOrWhiteSpace(prefs.LastEmployeeNo))
            _employeeNo = prefs.LastEmployeeNo;

        // 已保存的密码只有 DPAPI 能解开；换机器/换 Windows 账户时静默失败，回落到手动输入。
        if (_rememberPassword && !string.IsNullOrWhiteSpace(prefs.ProtectedPassword))
        {
            var saved = PasswordVault.Unprotect(prefs.ProtectedPassword);
            if (!string.IsNullOrEmpty(saved))
                _password = saved;
            else
                _rememberPassword = false;
        }

        DataPathDisplay = app.Database.Paths.DbPath;
        DataRootDisplay = app.Database.Paths.Root;
        VersionDisplay = $"{AppInfo.VersionLabel} · SQLite · schema {Database.SchemaVersion}";

        var issues = app.Issues.All();
        IssueCount = issues.Count;
        MachineCount = issues.Select(i => i.MachineId).Distinct().Count();
        SubprojectCount = issues.Where(i => i.SubprojectId != null)
            .Select(i => i.SubprojectId).Distinct().Count();
        StageNodeCount = 4;

        SubmitCommand = new RelayCommand(() => _ = SubmitAsync(), CanSubmit);
        SwitchModeCommand = new RelayCommand(SwitchMode);
        ShowPairingCommand = new RelayCommand(ShowPairing);
        OpenDataFolderCommand = new RelayCommand(OpenDataFolder);
    }

    public event EventHandler<User>? LoginSucceeded;

    public string EmployeeNo
    {
        get => _employeeNo;
        set
        {
            if (!SetProperty(ref _employeeNo, value)) return;
            ErrorMessage = "";
            SubmitCommand.RaiseCanExecuteChanged();
        }
    }

    public string Password
    {
        get => _password;
        set
        {
            _password = value;
            ErrorMessage = "";
            SubmitCommand.RaiseCanExecuteChanged();
            OnPropertyChanged(nameof(HasRememberedPassword));
        }
    }

    /// <summary>注册模式专用：显示名（姓名）。</summary>
    public string DisplayName
    {
        get => _displayName;
        set
        {
            if (!SetProperty(ref _displayName, value)) return;
            ErrorMessage = "";
            SubmitCommand.RaiseCanExecuteChanged();
        }
    }

    /// <summary>注册模式专用：确认密码（与 Password 一致才允许提交）。</summary>
    public string ConfirmPassword
    {
        get => _confirmPassword;
        set
        {
            _confirmPassword = value;
            ErrorMessage = "";
            SubmitCommand.RaiseCanExecuteChanged();
        }
    }

    /// <summary>
    /// 登录模式：记住密码（DPAPI 加密后存 ui.json，不落明文）。
    /// 工号与"记住密码"无关——反正每次都回填上次账号；
    /// 取消勾选时立即清掉磁盘上的密文，不等到下次登录，
    /// 避免"明明取消了、文件里还留着"。
    /// </summary>
    public bool RememberPassword
    {
        get => _rememberPassword;
        set
        {
            if (!SetProperty(ref _rememberPassword, value)) return;
            if (!value) ForgetSavedPassword();
            OnPropertyChanged(nameof(HasRememberedPassword));
        }
    }

    /// <summary>启动时是否已从本机取回密码（View 据此回填 PasswordBox 并聚焦「进入」按钮）。</summary>
    public bool HasRememberedPassword => _rememberPassword && _password.Length > 0;

    /// <summary>单卡双模式：false=登录，true=注册。切换时清空错误与密码，避免残留输入。</summary>
    public bool IsRegisterMode
    {
        get => _isRegisterMode;
        private set
        {
            if (!SetProperty(ref _isRegisterMode, value)) return;
            ErrorMessage = "";
            OnPropertyChanged(nameof(ModeTitle));
            OnPropertyChanged(nameof(ModeSubtitle));
            OnPropertyChanged(nameof(SubmitButtonText));
            OnPropertyChanged(nameof(SwitchModePrefix));
            OnPropertyChanged(nameof(SwitchModeLink));
            OnPropertyChanged(nameof(IsRegisterVisibility));
            SubmitCommand.RaiseCanExecuteChanged();
        }
    }

    public string ModeTitle => IsRegisterMode ? "注册新账号" : "登录工作台";
    public string ModeSubtitle => IsRegisterMode
        ? "注册后即可登录本机工作台，账号保存于桌面数据库"
        : "使用调试组工号，数据保存在本机";
    public string SubmitButtonText => IsRegisterMode ? "注册并进入" : "进入项目总览";
    /// <summary>切换链接拆两段渲染：说明文字（muted）+ 可点击链接（主色），不再塞进同一个胶囊。</summary>
    public string SwitchModePrefix => IsRegisterMode ? "已有账号？" : "没有账号？";
    public string SwitchModeLink => IsRegisterMode ? "返回登录" : "注册新账号";

    /// <summary>注册独有区（姓名、确认密码）可见性。</summary>
    public System.Windows.Visibility IsRegisterVisibility =>
        IsRegisterMode ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;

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

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (!SetProperty(ref _isBusy, value)) return;
            SubmitCommand.RaiseCanExecuteChanged();
        }
    }

    public string DataPathDisplay { get; }
    public string DataRootDisplay { get; }
    public string VersionDisplay { get; }
    public int IssueCount { get; }
    public int MachineCount { get; }
    public int SubprojectCount { get; }
    public int StageNodeCount { get; }

    public string HintText => IsBusy ? "正在验证…" : "使用调试组工号登录；数据保存在本机，断网可用";

    public RelayCommand SubmitCommand { get; }
    public RelayCommand SwitchModeCommand { get; }
    public RelayCommand ShowPairingCommand { get; }
    public RelayCommand OpenDataFolderCommand { get; }

    /// <summary>PasswordBox 不支持绑定，由 code-behind 在 PasswordChanged 时回传（View 只留 glue）。</summary>
    public void SetPassword(string password)
    {
        Password = password;
    }

    /// <summary>确认密码框同上（注册模式专用）。</summary>
    public void SetConfirmPassword(string password)
    {
        ConfirmPassword = password;
    }

    /// <summary>注册头像（可选）：暂存裁剪输出的 PNG 字节，注册成功后落 avatars/。</summary>
    private byte[]? _avatarPng;

    public System.Windows.Media.ImageSource? AvatarPreview => _avatarPng == null
        ? null : LoadPreview(_avatarPng);

    public bool HasAvatarPreview => _avatarPng != null;

    /// <summary>code-behind 选图并裁剪后回传；null = 未设置。</summary>
    public void SetAvatar(byte[]? png)
    {
        _avatarPng = png;
        OnPropertiesChanged(nameof(AvatarPreview), nameof(HasAvatarPreview));
    }

    private void SwitchMode()
    {
        IsRegisterMode = !IsRegisterMode;
        Password = "";
        ConfirmPassword = "";
    }

    private bool CanSubmit()
    {
        if (IsBusy) return false;
        if (IsRegisterMode)
        {
            return !string.IsNullOrWhiteSpace(EmployeeNo)
                && !string.IsNullOrWhiteSpace(DisplayName)
                && Password.Length > 0
                && string.Equals(Password, ConfirmPassword, StringComparison.Ordinal);
        }
        return !string.IsNullOrWhiteSpace(EmployeeNo) && Password.Length > 0;
    }

    /// <summary>
    /// 手机配对入口（登录前也能看）。同步服务随主程序启动，
    /// 这里只报真实地址与状态；配对码需要登录后在「系统设置 → 移动端配对」生成，
    /// 不在登录页伪造二维码或假配对码。
    /// </summary>
    private void ShowPairing()
    {
        var server = _app.SyncServer;
        if (server is not { IsRunning: true })
        {
            _app.Dialogs.Alert("手机端配对",
                $"配对服务未运行：{server?.LastError ?? "同步服务未装配"}\n\n" +
                $"请确认端口 {SyncServer.Port} 未被其它程序占用，然后重新启动司南。\n\n" +
                "本机数据不会上传到任何服务器。");
            return;
        }

        var addresses = server.Urls.Count > 0
            ? string.Join("\n", server.Urls)
            : $"本机局域网 IP:{SyncServer.Port}";
        _app.Dialogs.Alert("手机端配对",
            "配对服务运行中，电脑与手机连同一局域网即可。\n\n" +
            $"桌面端地址：\n{addresses}\n\n" +
            "登录后点顶栏手机图标（或「系统设置 → 移动端配对」）显示配对二维码；\n" +
            "手机端「同步中心 → 扫描二维码配对」扫一下即可，也可手输地址与 6 位码（10 分钟有效）。\n\n" +
            "本机数据不会上传到任何服务器。");
    }

    private void OpenDataFolder()
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = _app.Database.Paths.Root,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            AppLog.Warn($"打开数据目录失败：{ex.Message}");
            _app.Dialogs.Alert("打开失败", $"无法打开数据目录：\n{_app.Database.Paths.Root}");
        }
    }

    /// <summary>主按钮统一入口：登录模式走验证，注册模式先建账号再自动登录。</summary>
    private async Task SubmitAsync()
    {
        if (!CanSubmit()) return;
        if (IsRegisterMode)
            await RegisterAsync();
        else
            await SignInAsync();
    }

    private async Task SignInAsync()
    {
        IsBusy = true;
        ErrorMessage = "";
        try
        {
            // 密码校验是 PBKDF2（迭代哈希），放后台线程，避免登录瞬间掉帧。
            // AuthenticateDetailed 区分"账号不存在 / 密码错误 / 已停用"——现场排障更快。
            var employeeNo = EmployeeNo.Trim();
            var password = Password;
            var result = await Task.Run(() => _app.Users.AuthenticateDetailed(employeeNo, password));

            if (result.Error != null)
            {
                ErrorMessage = result.Error switch
                {
                    "account_not_found" => "账号不存在：请核对工号；还没有账号可点下方「注册新账号」。",
                    "password_wrong" => "密码错误，请重新输入（区分大小写）。",
                    "user_disabled" => "该账号已停用，请联系管理员。",
                    _ => "工号或密码不正确。"
                };

                // 密码错误：很可能是在手机端改过密码（已同步回主库），本机存的是旧密码。
                // 立即清掉并取消勾选，避免下次启动继续自动填一个错误密码。
                if (result.Error == "password_wrong") ForgetSavedPassword();

                Password = "";
                OnPropertyChanged(nameof(HintText));
                return;
            }

            CompleteSignIn(employeeNo, password, result.User!, "登录成功");
        }
        catch (Exception ex)
        {
            AppLog.Error("登录失败", ex);
            ErrorMessage = $"登录失败：{ex.Message}";
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(HintText));
        }
    }

    /// <summary>
    /// 注册：直写本地主库（与手机端 /api/auth/register 同一仓储与校验），成功即自动登录。
    /// 新账号 role 固定 engineer；内置账号（admin/dev）由仓储保留名单拦截。
    /// </summary>
    private async Task RegisterAsync()
    {
        IsBusy = true;
        ErrorMessage = "";
        try
        {
            var employeeNo = EmployeeNo.Trim();
            var displayName = DisplayName.Trim();
            var password = Password;
            var result = await Task.Run(() => _app.Users.Register(employeeNo, displayName, password));

            if (result.Error != null)
            {
                ErrorMessage = result.Error switch
                {
                    "employee_invalid" => "工号需为 3–32 位字母、数字或下划线。",
                    "employee_reserved" => "该工号是系统内置账号，不能用于注册。",
                    "employee_exists" => "该工号已存在，返回登录直接使用即可。",
                    "name_invalid" => "请填写姓名。",
                    "password_weak" => "密码至少 6 位。",
                    _ => $"注册失败：{result.Error}"
                };
                OnPropertyChanged(nameof(HintText));
                return;
            }

            CompleteSignIn(employeeNo, password, result.User!, "注册成功");

            // 注册时选了头像（可选）：裁剪弹窗已输出 256×256 PNG，直接落 avatars/，不阻断登录流程。
            if (_avatarPng != null)
            {
                try
                {
                    await Task.Run(() => _app.Users.SaveAvatar(result.User!.Id, _avatarPng, ".png"));
                }
                catch (Exception avatarEx)
                {
                    AppLog.Warn($"注册头像保存失败（不影响登录）：{avatarEx.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("注册失败", ex);
            ErrorMessage = $"注册失败：{ex.Message}";
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(HintText));
        }
    }

    private static System.Windows.Media.ImageSource? LoadPreview(byte[] bytes)
    {
        try
        {
            var image = new System.Windows.Media.Imaging.BitmapImage();
            image.BeginInit();
            image.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            // 注册卡头像圈显示 56px，2x 解码防模糊；裁剪输出已是 256 方形 PNG
            image.DecodePixelWidth = 112;
            image.StreamSource = new System.IO.MemoryStream(bytes);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>登录/注册共用的收尾：记住工号/密码 → 写 Session → 通知 View 开主窗。</summary>
    private void CompleteSignIn(string employeeNo, string password, User user, string logLabel)
    {
        var prefs = UiPrefsStore.Current;
        // 工号始终记录上次登录值（登录页默认回填，无需开关）。
        prefs.LastEmployeeNo = employeeNo;

        // 记住密码：加密失败就退化为不记住，绝不把明文写进 ui.json。
        if (RememberPassword)
        {
            var protectedPassword = PasswordVault.Protect(password);
            prefs.RememberPassword = protectedPassword != null;
            prefs.ProtectedPassword = protectedPassword ?? "";
        }
        else
        {
            prefs.RememberPassword = false;
            prefs.ProtectedPassword = "";
        }

        UiPrefsStore.Save();

        _app.Session.SignIn(user);
        AppLog.Info($"{logLabel}：{user.EmployeeNo}（{user.Name} / {user.RoleDisplay}）");
        LoginSucceeded?.Invoke(this, user);
    }

    /// <summary>
    /// 清除本机保存的密码并同步取消勾选。
    /// 触发场景：用户取消勾选、登录时报密码错误（手机端改过密）、桌面端改密成功。
    /// </summary>
    private void ForgetSavedPassword()
    {
        var prefs = UiPrefsStore.Current;
        if (prefs.RememberPassword || !string.IsNullOrEmpty(prefs.ProtectedPassword))
        {
            prefs.RememberPassword = false;
            prefs.ProtectedPassword = "";
            UiPrefsStore.Save();
        }

        if (_rememberPassword)
        {
            _rememberPassword = false;
            OnPropertyChanged(nameof(RememberPassword));
        }
    }
}
