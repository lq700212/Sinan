using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace Sinan.App.Services;

/// <summary>
/// 「记住密码」的本地凭据保护（Windows DPAPI，CurrentUser 范围）。
///
/// 为什么用 DPAPI 而不是自己 AES：
/// - DPAPI 的密钥由 Windows 按当前登录用户派生，密码密文只能在同一台机器、
///   同一个 Windows 账户下解开；把 ui.json 拷到别的电脑/账户上等于一堆乱码。
/// - 不需要在程序里保管主密钥（自写 AES 必然要把密钥放在某处，等于没加密）。
/// - 这是 Chrome / Edge / 微信桌面版同级别的本机凭据保护模型：能防"文件被顺手拷走"，
///   防不了"同一 Windows 账户下的恶意程序"，这与"记住密码"本身的取舍一致。
///
/// 存进 ui.json 的格式是 `dpapi1:<base64>`，带版本前缀，方便以后换算法时识别旧值。
/// 解密失败（换机器、换 Windows 账户、DPAPI 数据损坏）一律返回 null，
/// 登录页安静地回到手动输入，不弹错、不阻断登录。
/// </summary>
public static class PasswordVault
{
    /// <summary>密文版本前缀。以后若换加密方案，靠它区分新旧格式。</summary>
    private const string Prefix = "dpapi1:";

    /// <summary>
    /// 附加熵（固定盐）：让这份密文不能被其它程序直接拿 CryptUnprotectData 解开，
    /// 必须知道程序里这段固定字节。它不承担保密职责，真正的密钥仍由 DPAPI 管理。
    /// </summary>
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Sinan.Login.Password.v1");

    // CRYPTPROTECT_UI_FORBIDDEN：禁止 DPAPI 弹任何 UI，失败直接返回错误码。
    private const int CryptProtectUiForbidden = 0x1;

    /// <summary>加密明文密码；失败返回 null（调用方按"没记住"处理）。</summary>
    public static string? Protect(string plainText)
    {
        if (string.IsNullOrEmpty(plainText)) return null;
        try
        {
            var protectedBytes = Transform(Encoding.UTF8.GetBytes(plainText), encrypt: true);
            return protectedBytes == null ? null : Prefix + Convert.ToBase64String(protectedBytes);
        }
        catch (Exception ex)
        {
            AppLog.Warn($"记住密码：加密失败，本次不保存密码（{ex.Message}）");
            return null;
        }
    }

    /// <summary>解密已保存的密码；任何异常/格式不符都返回 null，调用方回落到手动输入。</summary>
    public static string? Unprotect(string? protectedText)
    {
        if (string.IsNullOrWhiteSpace(protectedText)) return null;
        try
        {
            var payload = protectedText.StartsWith(Prefix, StringComparison.Ordinal)
                ? protectedText[Prefix.Length..]
                : protectedText; // 兼容早期无前缀的密文
            var plainBytes = Transform(Convert.FromBase64String(payload), encrypt: false);
            return plainBytes == null ? null : Encoding.UTF8.GetString(plainBytes);
        }
        catch (Exception ex)
        {
            AppLog.Warn($"记住密码：已保存的密码无法解密（换机器/换 Windows 账户？），回落手动输入（{ex.Message}）");
            return null;
        }
    }

    private static byte[]? Transform(byte[] input, bool encrypt)
    {
        var inputBlob = ToBlob(input);
        var entropyBlob = ToBlob(Entropy);
        try
        {
            DataBlob outputBlob;
            var ok = encrypt
                ? CryptProtectData(ref inputBlob, "Sinan login", ref entropyBlob,
                    IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out outputBlob)
                : CryptUnprotectData(ref inputBlob, IntPtr.Zero, ref entropyBlob,
                    IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out outputBlob);
            if (!ok) throw new Win32Exception(Marshal.GetLastWin32Error());

            try
            {
                var result = new byte[outputBlob.cbData];
                Marshal.Copy(outputBlob.pbData, result, 0, outputBlob.cbData);
                return result;
            }
            finally
            {
                // DPAPI 输出的内存由调用方用 LocalFree 释放。
                LocalFree(outputBlob.pbData);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(inputBlob.pbData);
            Marshal.FreeHGlobal(entropyBlob.pbData);
        }
    }

    private static DataBlob ToBlob(byte[] bytes)
    {
        var blob = new DataBlob { cbData = bytes.Length, pbData = Marshal.AllocHGlobal(bytes.Length) };
        Marshal.Copy(bytes, 0, blob.pbData, bytes.Length);
        return blob;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        public int cbData;
        public IntPtr pbData;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptProtectData(
        ref DataBlob pDataIn, string? szDataDescr, ref DataBlob pOptionalEntropy,
        IntPtr pvReserved, IntPtr pPromptStruct, int dwFlags, out DataBlob pDataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptUnprotectData(
        ref DataBlob pDataIn, IntPtr ppszDataDescr, ref DataBlob pOptionalEntropy,
        IntPtr pvReserved, IntPtr pPromptStruct, int dwFlags, out DataBlob pDataOut);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr hMem);
}
