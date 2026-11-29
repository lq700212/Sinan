using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Sinan.App.Services;

/// <summary>
/// 账号头像加载：users.avatar 是 avatars/ 目录下的文件名，这里解码成 ImageSource。
/// DecodePixelWidth 压到显示尺寸的 2 倍（22px 顶栏 → 44），大头像文件也不占内存。
/// 文件缺失/损坏一律返回 null，调用方回退首字占位圆（内置账号默认无头像）。
/// </summary>
public static class UserAvatar
{
    public static ImageSource? Load(string? avatarFileName, string avatarsDir, int displaySize = 22)
    {
        if (string.IsNullOrWhiteSpace(avatarFileName)) return null;
        var path = Path.Combine(avatarsDir, avatarFileName);
        if (!File.Exists(path)) return null;

        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = displaySize * 2;
            image.UriSource = new Uri(path);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch
        {
            return null;
        }
    }
}
