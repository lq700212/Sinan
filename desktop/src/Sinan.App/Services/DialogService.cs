using System.Windows;
using Microsoft.Win32;
using Sinan.App.Views;

namespace Sinan.App.Services;

/// <summary>
/// 弹窗服务：ViewModel 不 new Window，也不直接 MessageBox（desktop/AGENTS.md 第 2 节）。
///
/// 约定：业务校验错误必须就地显示在页面上，不走这里；
/// 这里只负责"确认类"与"系统文件选择"两类无法内联的交互。
/// </summary>
public interface IDialogService
{
    bool Confirm(string title, string message, string okText = "确定", string cancelText = "取消");
    void Alert(string title, string message);
    string? PickOpenFile(string filter, string title);
    string? PickSaveFile(string filter, string title, string defaultFileName);

    /// <summary>
    /// 头像裁剪（QQ/微信式，注册卡/编辑资料选图后共用）：圆形拖放裁剪，
    /// 返回 256×256 PNG 字节；取消返回 null。
    /// </summary>
    byte[]? CropAvatar(string imagePath);

    /// <summary>
    /// 更新阶段弹窗（设计稿 dlg-stage）：阶段切换 + 阶段结果 + 实际完成日 + 责任人 +
    /// 调整计划日 + 变更原因 + 倒挂提示。返回 null 表示用户取消。
    /// </summary>
    StageDialogResult? EditStage(StageDialogRequest request);

    /// <summary>
    /// 删除问题二次确认（设计稿 dlg-del）：必须手抄问题号才能确认，
    /// 避免现场误触把整条问题连同照片一起删掉。返回 true 才真正删除。
    /// </summary>
    bool ConfirmDeleteIssue(DeleteIssueRequest request);

    /// <summary>查看现场照片（设计稿 dlg-photo）：大图 + 元数据 + 上一张/下一张。</summary>
    void ViewPhotos(PhotoViewerRequest request);

    /// <summary>
    /// 导入确认（设计稿 dlg-import-conflict）：五格真实计数 + 冲突行逐条选择
    /// "用原表覆盖 / 保留系统值" + 写入范围。返回 null 表示用户返回校验。
    /// </summary>
    ImportConfirmResult? ConfirmImport(ImportConfirmRequest request);

    /// <summary>
    /// 导出确认（设计稿 dlg-export）：文件名、保存目录、工作表清单、"将包含"逐条。
    /// 返回 null 表示取消。
    /// </summary>
    ExportConfirmResult? ConfirmExport(ExportConfirmRequest request);

    /// <summary>
    /// 切换总项目（总览头卡"切换 / 新建项目"）：列出全部项目与实时规模，点行即切换；
    /// 底部可转去"新建总项目"。返回 null 表示取消。
    /// </summary>
    ProjectSwitchResult? PickProject(ProjectSwitchRequest request);

    /// <summary>新建总项目：项目号/名称/客户，校验重复与格式后就地报错。返回 null 表示取消。</summary>
    ProjectCreateResult? CreateProject(ProjectCreateRequest request);

    /// <summary>修改密码（顶栏账号菜单）：旧密码校验 + 新密码重哈希在弹窗内完成，返回 true 表示已改成功。</summary>
    bool ChangePassword(ChangePasswordRequest request);

    /// <summary>编辑资料（昵称/头像，顶栏账号菜单）：落库在弹窗内完成，返回 true 表示已保存。</summary>
    bool EditProfile(EditProfileRequest request);

    /// <summary>
    /// 手机扫码配对二维码（顶栏手机图标直接打开）。二维码由 <see cref="PairingSession"/>
    /// 统一持有，与设置页展示的是同一个未使用码，不各自生成。
    /// </summary>
    void ShowPairQr();
}

public sealed class DialogService : IDialogService
{
    public bool Confirm(string title, string message, string okText = "确定", string cancelText = "取消")
    {
        var owner = Application.Current?.MainWindow;
        var result = owner is { IsVisible: true }
            ? MessageBox.Show(owner, message, title, MessageBoxButton.OKCancel, MessageBoxImage.Question)
            : MessageBox.Show(message, title, MessageBoxButton.OKCancel, MessageBoxImage.Question);
        // WPF MessageBox 不能改按钮文案；标题栏已带操作语义，按钮保持系统默认即可。
        _ = okText;
        _ = cancelText;
        return result == MessageBoxResult.OK;
    }

    public void Alert(string title, string message)
    {
        // 自绘提示窗而不是系统 MessageBox：与应用同一套玻璃态外观，
        // 且作为 WPF 顶层窗口居中于主窗，不会被页面卡片/滚动区域裁切或遮挡。
        var owner = Application.Current?.MainWindow;
        var dialog = new AlertDialog
        {
            Owner = owner is { IsVisible: true } ? owner : null
        };
        dialog.Load(title, message);
        dialog.ShowDialog();
    }

    public string? PickOpenFile(string filter, string title)
    {
        var dialog = new OpenFileDialog
        {
            Title = title,
            Filter = filter,
            CheckFileExists = true,
            Multiselect = false
        };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public string? PickSaveFile(string filter, string title, string defaultFileName)
    {
        var dialog = new SaveFileDialog
        {
            Title = title,
            Filter = filter,
            FileName = defaultFileName,
            OverwritePrompt = true
        };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public byte[]? CropAvatar(string imagePath)
    {
        // Owner 取当前主窗（登录场景=登录窗，编辑资料场景=主窗），保证弹窗居中于宿主。
        var dialog = new CropAvatarDialog { Owner = Application.Current?.MainWindow };
        try
        {
            dialog.Load(imagePath);
        }
        catch (Exception ex)
        {
            Alert("裁剪头像", $"图片无法解码：{ex.Message}");
            return null;
        }
        return dialog.ShowDialog() == true ? dialog.Result : null;
    }

    /// <summary>
    /// 三个业务弹窗都走 ChromeDialogWindow，与新建问题弹窗同一套窗口壳
    /// （标题栏、圆角、投影、主题键都来自 Kaleidoscope.UI，不在页面里重复实现）。
    /// Owner 一律取主窗，保证弹窗居中于主窗而不是屏幕。
    /// </summary>
    public StageDialogResult? EditStage(StageDialogRequest request)
    {
        var dialog = new StageDialog { Owner = Application.Current?.MainWindow };
        dialog.Load(request);
        return dialog.ShowDialog() == true ? dialog.Result : null;
    }

    public bool ConfirmDeleteIssue(DeleteIssueRequest request)
    {
        var dialog = new DeleteIssueDialog { Owner = Application.Current?.MainWindow };
        dialog.Load(request);
        return dialog.ShowDialog() == true;
    }

    public void ViewPhotos(PhotoViewerRequest request)
    {
        var dialog = new PhotoViewerDialog { Owner = Application.Current?.MainWindow };
        dialog.Load(request);
        dialog.ShowDialog();
    }

    public ImportConfirmResult? ConfirmImport(ImportConfirmRequest request)
    {
        var dialog = new ImportConfirmDialog { Owner = Application.Current?.MainWindow };
        dialog.Load(request);
        return dialog.ShowDialog() == true ? dialog.Result : null;
    }

    public ExportConfirmResult? ConfirmExport(ExportConfirmRequest request)
    {
        var dialog = new ExportConfirmDialog { Owner = Application.Current?.MainWindow };
        dialog.Load(request);
        return dialog.ShowDialog() == true ? dialog.Result : null;
    }

    public ProjectSwitchResult? PickProject(ProjectSwitchRequest request)
    {
        var dialog = new ProjectSwitchDialog { Owner = Application.Current?.MainWindow };
        dialog.Load(request);
        return dialog.ShowDialog() == true ? dialog.Result : null;
    }

    public ProjectCreateResult? CreateProject(ProjectCreateRequest request)
    {
        var dialog = new ProjectCreateDialog { Owner = Application.Current?.MainWindow };
        dialog.Load(request);
        return dialog.ShowDialog() == true ? dialog.Result : null;
    }

    public bool ChangePassword(ChangePasswordRequest request)
    {
        if (Application.Current is not App app) return false;
        var dialog = new ChangePasswordDialog { Owner = Application.Current?.MainWindow };
        dialog.Load(app, request);
        return dialog.ShowDialog() == true;
    }

    public bool EditProfile(EditProfileRequest request)
    {
        if (Application.Current is not App app) return false;
        var dialog = new EditProfileDialog { Owner = Application.Current?.MainWindow };
        dialog.Load(app, request);
        return dialog.ShowDialog() == true;
    }

    public void ShowPairQr()
    {
        // 组合根是唯一持有 PairingSession 的地方；弹窗与设置页共用它，避免两处各生成一个码。
        if (Application.Current is not App app) return;
        var dialog = new PairQrDialog { Owner = Application.Current?.MainWindow };
        dialog.Load(app.Pairing);
        dialog.ShowDialog();
    }
}
