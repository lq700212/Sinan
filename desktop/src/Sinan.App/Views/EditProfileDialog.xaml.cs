using System.Windows;
using Kaleidoscope.UI.Views;
using Sinan.App.Services;
using Sinan.App.ViewModels;

namespace Sinan.App.Views;

/// <summary>编辑资料弹窗（昵称/头像）：code-behind 只把 VM 事件翻成 DialogResult。</summary>
public partial class EditProfileDialog : ChromeDialogWindow
{
    protected override bool UseLayeredWindow => false;

    private EditProfileDialogViewModel? _viewModel;

    public EditProfileDialog()
    {
        InitializeComponent();
    }

    /// <summary>由 DialogService 在 ShowDialog 前调用。</summary>
    public void Load(App app, EditProfileRequest request)
    {
        _viewModel = new EditProfileDialogViewModel(app, request);
        DataContext = _viewModel;

        _viewModel.Saved += (_, _) =>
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
}
