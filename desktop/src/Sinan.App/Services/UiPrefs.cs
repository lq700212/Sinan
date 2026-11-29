using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Sinan.App.Services;

/// <summary>
/// 本机界面偏好（主题、记住的工号等）。与数据库同根：%LOCALAPPDATA%\Sinan\ui.json。
///
/// 为什么不用 Properties.Settings：那套机制把配置写进用户隔离的 AppData 深处，
/// 现场排障时找不到文件；这里就是一个可读的 JSON，出问题删掉即回默认值。
/// </summary>
public sealed class UiPrefs
{
    [JsonPropertyName("theme")]
    public string Theme { get; set; } = "light";

    /// <summary>
    /// 上一次登录成功的工号，登录页默认回填（不再提供"记住工号"开关：
    /// 现场机器就那几个人轮流用，账号回显是默认体验，不需要用户勾）。
    /// </summary>
    [JsonPropertyName("lastEmployeeNo")]
    public string LastEmployeeNo { get; set; } = "";

    /// <summary>
    /// 记住密码开关。只影响登录页是否自动填充；密码本身不落明文，
    /// 见 <see cref="ProtectedPassword"/> 与 <see cref="PasswordVault"/>。
    /// </summary>
    [JsonPropertyName("rememberPassword")]
    public bool RememberPassword { get; set; }

    /// <summary>
    /// DPAPI 加密后的登录密码（`dpapi1:base64`），只用当前 Windows 用户可解。
    /// 这里永远是密文；解密失败就当作没记住。
    /// </summary>
    [JsonPropertyName("protectedPassword")]
    public string ProtectedPassword { get; set; } = "";

    [JsonPropertyName("lastSyncPort")]
    public int LastSyncPort { get; set; } = 5180;

    /// <summary>
    /// 上次弹出"手机联机"提醒气泡的日期（yyyy-MM-dd，本机时区）。
    /// 每天首次打开主界面才弹一次：点了气泡里的"扫码联机"、点顶栏手机图标或关掉气泡，
    /// 都记为当天已提醒，同一工作日内不再打扰（联机不是每日必做，提醒要克制）。
    /// </summary>
    [JsonPropertyName("pairReminderDate")]
    public string PairReminderDate { get; set; } = "";
}

public static class UiPrefsStore
{
    private static readonly object Gate = new();
    private static string _path = "";
    private static UiPrefs _current = new();

    public static UiPrefs Current => _current;

    public static void Initialize(string dataRoot)
    {
        _path = Path.Combine(dataRoot, "ui.json");
        _current = Load();
    }

    public static void Save()
    {
        if (string.IsNullOrWhiteSpace(_path)) return;
        try
        {
            lock (Gate)
            {
                var directory = Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                File.WriteAllText(_path, JsonSerializer.Serialize(_current,
                    new JsonSerializerOptions { WriteIndented = true }));
            }
        }
        catch (Exception ex)
        {
            AppLog.Warn($"保存界面偏好失败：{ex.Message}");
        }
    }

    private static UiPrefs Load()
    {
        try
        {
            if (!File.Exists(_path)) return new UiPrefs();
            using var stream = File.OpenRead(_path);
            return JsonSerializer.Deserialize<UiPrefs>(stream) ?? new UiPrefs();
        }
        catch (Exception ex)
        {
            AppLog.Warn($"读取界面偏好失败，使用默认值：{ex.Message}");
            return new UiPrefs();
        }
    }
}
