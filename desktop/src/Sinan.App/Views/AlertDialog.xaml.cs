using System.Windows;
using Kaleidoscope.UI.Views;

namespace Sinan.App.Views;

/// <summary>
/// 通用提示弹窗（设计稿的玻璃态提示卡）：替代系统 MessageBox，
/// 与应用同一套圆角/字体/主题 Token；SizeToContent=Height 自适应长文案。
/// </summary>
public partial class AlertDialog : ChromeDialogWindow
{
    public AlertDialog()
    {
        InitializeComponent();
    }

    /// <summary>装载标题与正文；正文里的 \n 由 TextBlock 直接换行。</summary>
    public void Load(string title, string message)
    {
        Title = string.IsNullOrWhiteSpace(title) ? "提示" : title;
        MessageText.Text = message ?? "";
    }

    private void OnOk(object sender, RoutedEventArgs e) => Close();
}
