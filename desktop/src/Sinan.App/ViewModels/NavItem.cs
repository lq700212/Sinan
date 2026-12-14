using System.Windows.Media;
using Sinan.App.Mvvm;

namespace Sinan.App.ViewModels;

/// <summary>
/// 侧栏导航项。图标是 24×24 矢量 Geometry（资源键 Ico.*，见 Themes/Sinan.Icons.xaml），
/// 由 Controls/GlyphIcon 按描边渲染（2026-12 主色重设计：替换原 Unicode 字符 ⌂ ◈ ▤ ⇥ ▦ ⚙）。
/// </summary>
public sealed class NavItem : ObservableObject
{
    private bool _isActive;
    private int _badge;

    public NavItem(string key, Geometry icon, string label)
    {
        Key = key;
        Icon = icon;
        Label = label;
    }

    public string Key { get; }
    public Geometry Icon { get; }
    public string Label { get; }

    public bool IsActive
    {
        get => _isActive;
        set => SetProperty(ref _isActive, value);
    }

    /// <summary>右侧计数徽标；0 表示不显示。</summary>
    public int Badge
    {
        get => _badge;
        set
        {
            if (!SetProperty(ref _badge, value)) return;
            // 侧栏绑的是 BadgeText（带 99+ 截断），不是 Badge 本身；
            // 少通知这一个，新建/导入后徽标会停在旧数字。
            OnPropertyChanged(nameof(BadgeText));
            OnPropertyChanged(nameof(HasBadge));
        }
    }

    public bool HasBadge => Badge > 0;
    public string BadgeText => Badge > 99 ? "99+" : Badge.ToString();
}
