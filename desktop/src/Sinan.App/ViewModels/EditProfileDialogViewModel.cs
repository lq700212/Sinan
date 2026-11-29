using System;
using System.IO;
using System.Windows.Media;
using Sinan.App.Mvvm;
using Sinan.App.Services;

namespace Sinan.App.ViewModels;

/// <summary>
/// 编辑资料：昵称 + 头像，可随时修改（账号菜单 → 编辑资料）。
/// - 昵称直接 UPDATE users.name（手机端随 pull users 拿到新昵称）；
/// - 头像选图后进裁剪弹窗（QQ/微信式圆形裁剪），输出 256×256 PNG 落 avatars/{userId}.png，
///   更新 users.avatar；未换新图时保持现有头像不动，不提供"清除头像"（换个图即可）。
/// 校验就地报错不关弹窗；成功后由 code-behind 翻 DialogResult。
/// </summary>
public sealed class EditProfileDialogViewModel : ObservableObject
{
    private readonly App _app;
    private readonly EditProfileRequest _request;
    private string _nickName;
    private byte[]? _pickedPng;
    private string _errorMessage = "";
    private bool _isBusy;

    public EditProfileDialogViewModel(App app, EditProfileRequest request)
    {
        _app = app;
        _request = request;
        _nickName = request.DisplayName;

        PickAvatarCommand = new RelayCommand(PickAvatar);
        SubmitCommand = new RelayCommand(() => _ = SubmitAsync(), CanSubmit);
        CancelCommand = new RelayCommand(() => Cancelled?.Invoke(this, EventArgs.Empty));
    }

    public event EventHandler? Saved;
    public event EventHandler? Cancelled;

    /// <summary>当前头像（打开弹窗时预览）；裁剪了新图立即换成新图预览。</summary>
    public ImageSource? PreviewImage
    {
        get
        {
            if (_pickedPng != null) return LoadPreview(_pickedPng);
            return UserAvatar.Load(_request.Avatar, _app.Database.Paths.AvatarsDir, displaySize: 40);
        }
    }

    /// <summary>头像圈右下角"选图"角标始终可见，暗示可点击更换。</summary>
    public string PickHint => _pickedPng != null || !string.IsNullOrEmpty(_request.Avatar)
        ? "更换头像"
        : "设置头像";

    public string NickName
    {
        get => _nickName;
        set
        {
            if (SetProperty(ref _nickName, value)) ClearError();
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

    public RelayCommand PickAvatarCommand { get; }
    public RelayCommand SubmitCommand { get; }
    public RelayCommand CancelCommand { get; }

    private bool CanSubmit() => !_isBusy;

    private void PickAvatar()
    {
        var path = _app.Dialogs.PickOpenFile(
            "图片文件 (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg", "选择头像图片");
        if (path == null) return;

        // 选图后立即进入裁剪（QQ/微信式）：取消裁剪视为放弃本次更换，不暂存半成品。
        var png = _app.Dialogs.CropAvatar(path);
        if (png == null) return;

        _pickedPng = png;
        OnPropertyChanged(nameof(PreviewImage));
        OnPropertyChanged(nameof(PickHint));
        ClearError();
    }

    private async System.Threading.Tasks.Task SubmitAsync()
    {
        if (!CanSubmit()) return;

        var nickName = NickName.Trim();
        if (nickName.Length == 0)
        {
            ErrorMessage = "昵称不能为空。";
            return;
        }

        _isBusy = true;
        SubmitCommand.RaiseCanExecuteChanged();
        try
        {
            var userId = _app.Session.User?.Id ?? "";
            var error = await System.Threading.Tasks.Task.Run(() => _app.Users.UpdateName(userId, nickName));
            if (error != null)
            {
                ErrorMessage = error switch
                {
                    "name_invalid" => "昵称需为 1–32 个字符。",
                    _ => $"保存失败：{error}"
                };
                return;
            }

            if (_pickedPng != null)
            {
                // 裁剪弹窗已输出 256×256 PNG，直接落盘（后台线程写文件）。
                await System.Threading.Tasks.Task.Run(() => _app.Users.SaveAvatar(userId, _pickedPng, ".png"));
            }

            AppLog.Info($"编辑资料成功：{_request.EmployeeNo} → 昵称「{nickName}」" +
                        (_pickedPng != null ? " + 新头像" : ""));
            Saved?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            AppLog.Error("编辑资料失败", ex);
            ErrorMessage = $"保存失败：{ex.Message}";
        }
        finally
        {
            _isBusy = false;
            SubmitCommand.RaiseCanExecuteChanged();
        }
    }

    private static ImageSource? LoadPreview(byte[] bytes)
    {
        try
        {
            var image = new System.Windows.Media.Imaging.BitmapImage();
            image.BeginInit();
            image.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            // 编辑资料头像圈显示 84px，2x 解码防模糊；裁剪输出已是 256 方形 PNG
            image.DecodePixelWidth = 168;
            image.StreamSource = new MemoryStream(bytes);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch
        {
            return null;
        }
    }

    private void ClearError()
    {
        if (HasError) ErrorMessage = "";
    }
}
