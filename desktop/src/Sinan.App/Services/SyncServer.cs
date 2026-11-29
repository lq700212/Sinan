using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Sinan.Core.Models;
using Sinan.Data.Repositories;
using Sinan.Data.Sync;

namespace Sinan.App.Services;

/// <summary>
/// 局域网同步服务（协议唯一真源：shared/api/sync-api.md）。
///
/// 设计取舍：
/// - 用 Kestrel（.NET 共享框架自带，不是第三方包）而不是 HttpListener：
///   HttpListener 走 Windows HTTP.sys，非管理员绑定局域网 IP 需要先写 urlacl，
///   现场装完直接双击运行会起不来；Kestrel 用普通 socket，不需要管理员权限。
/// - 端口固定 5180，监听所有网卡（含回环，便于本机自测）；跨网段/公网访问不属于 MVP，
///   由 Windows 防火墙控制入站范围。
/// - 启动失败不抛到 UI：设置页如实显示"未运行 + 原因"，主程序照常可用。
/// </summary>
public sealed class SyncServer : IDisposable
{
    public const int Port = 5180;
    public const int Protocol = 2;

    /// <summary>头像上限 2 MB（与手机端拍照压缩口径一致）；留 1KB 余量给请求头。</summary>
    public const int MaxAvatarBytes = 2 * 1024 * 1024;

    private readonly SyncRepository _sync;
    private readonly AttachmentRepository _attachments;
    private readonly UserRepository _users;
    private readonly int _port;
    private WebApplication? _app;
    private bool _disposed;

    /// <summary>
    /// <paramref name="port"/> 默认 5180（现场固定端口）；测试可注入空闲端口，
    /// 避免与正在运行的司南实例抢端口。
    /// </summary>
    public SyncServer(SyncRepository sync, AttachmentRepository attachments,
        UserRepository users, int port = Port)
    {
        _sync = sync;
        _attachments = attachments;
        _users = users;
        _port = port;
    }

    public bool IsRunning => _app != null;
    public IReadOnlyList<string> Urls { get; private set; } = Array.Empty<string>();
    public string LastError { get; private set; } = "";

    /// <summary>设置页状态文案：运行中给地址，失败给原因，绝不显示"已连接"糊弄。</summary>
    public string StatusText => IsRunning
        ? "配对服务运行中 · 仅监听局域网"
        : string.IsNullOrWhiteSpace(LastError)
            ? "配对服务未运行"
            : $"配对服务未运行：{LastError}";

    public void Start()
    {
        if (_app != null) return;
        LastError = "";

        try
        {
            var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
            {
                ContentRootPath = AppContext.BaseDirectory
            });
            builder.Logging.ClearProviders();

            builder.WebHost.ConfigureKestrel(options =>
            {
                options.ListenAnyIP(_port);
                // 照片上限 8 MB；留一点余量给 multipart/头部，Kestrel 提前拒绝超大请求。
                options.Limits.MaxRequestBodySize = SyncRepository.MaxAttachmentBytes + 1024 * 1024;
            });

            builder.Services.ConfigureHttpJsonOptions(options =>
            {
                options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
                options.SerializerOptions.PropertyNameCaseInsensitive = true;
            });

            var app = builder.Build();
            MapRoutes(app);
            app.StartAsync().GetAwaiter().GetResult();
            _app = app;

            var ips = LocalIPv4();
            Urls = ips.Select(ip => $"http://{ip}:{_port}").ToList();
            AppLog.Info(Urls.Count > 0
                ? $"同步服务已启动：{string.Join(", ", Urls)}"
                : $"同步服务已启动，但未找到局域网 IPv4（端口 {_port}）");
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            Urls = Array.Empty<string>();
            AppLog.Warn($"同步服务启动失败（端口 {_port}）：{ex.Message}");
        }
    }

    public void Stop()
    {
        var app = _app;
        _app = null;
        if (app == null) return;

        try
        {
            app.StopAsync(TimeSpan.FromSeconds(2)).GetAwaiter().GetResult();
            app.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            AppLog.Warn($"同步服务停止时出错：{ex.Message}");
        }
        Urls = Array.Empty<string>();
    }

    private void MapRoutes(WebApplication app)
    {
        app.MapGet("/api/ping", () => Results.Json(new
        {
            ok = true,
            app = "sinan",
            protocol = Protocol,
            serverName = "司南 · 桌面端",
            desktopVersion = AppInfo.Version,
            time = DateTime.UtcNow.ToString("O")
        }));

        app.MapPost("/api/pair", async (HttpRequest request) =>
        {
            var body = await ReadJsonAsync<PairRequest>(request);
            if (body == null)
                return Error(400, "bad_request", "配对请求格式不正确。");

            var outcome = _sync.Pair(body.Code, body.DeviceName, body.Model,
                body.Platform, body.EmployeeNo);
            if (!outcome.Ok)
            {
                var status = outcome.Error == "device_limit" ? 409 : 400;
                return Error(status, outcome.Error, outcome.Message);
            }

            return Results.Json(new
            {
                ok = true,
                deviceId = outcome.DeviceId,
                token = outcome.Token,
                serverName = "司南 · 桌面端",
                protocol = Protocol,
                pairedAt = outcome.PairedAt
            });
        });

        app.MapPost("/api/auth/register", async (HttpRequest request) =>
        {
            var body = await ReadJsonAsync<RegisterRequest>(request);
            if (body == null)
                return Error(400, "bad_request", "注册请求格式不正确。");

            var result = _users.Register(body.EmployeeNo, body.Name, body.Password);
            if (result.Error != null)
            {
                var status = result.Error is "employee_exists" or "employee_reserved" ? 409 : 400;
                return Error(status, result.Error, AuthErrorMessage(result.Error));
            }

            return Results.Json(new
            {
                ok = true,
                user = new
                {
                    id = result.User!.Id,
                    employeeNo = result.User.EmployeeNo,
                    name = result.User.Name,
                    role = RoleNames.ToDb(result.User.Role),
                    active = 1
                }
            });
        });

        app.MapPost("/api/auth/change-password", async (HttpRequest request) =>
        {
            var device = Authenticate(request);
            if (device == null) return Unauthorized();

            var body = await ReadJsonAsync<ChangePasswordApiRequest>(request);
            if (body == null)
                return Error(400, "bad_request", "请求格式不正确。");

            var user = _users.GetByEmployeeNo(body.EmployeeNo);
            if (user == null)
                return Error(404, "user_not_found", "账号不存在。");

            var error = _users.ChangePassword(user.Id, body.OldPassword, body.NewPassword);
            if (error != null)
            {
                var status = error switch
                {
                    "password_wrong" => 401,
                    "user_not_found" => 404,
                    _ => 400
                };
                return Error(status, error, AuthErrorMessage(error));
            }

            // 返回新哈希：发起设备立即更新本地副本，不必等下一次 pull。
            var updated = _users.GetByEmployeeNo(body.EmployeeNo);
            return Results.Json(new
            {
                ok = true,
                passwordHash = updated != null ? _users.GetPasswordHash(updated.Id) : ""
            });
        });

        app.MapPost("/api/auth/update-name", async (HttpRequest request) =>
        {
            var device = Authenticate(request);
            if (device == null) return Unauthorized();

            var body = await ReadJsonAsync<UpdateNameRequest>(request);
            if (body == null)
                return Error(400, "bad_request", "请求格式不正确。");

            var user = _users.GetByEmployeeNo(body.EmployeeNo);
            if (user == null)
                return Error(404, "user_not_found", "账号不存在。");

            var error = _users.UpdateName(user.Id, body.Name);
            if (error != null)
                return Error(400, error, AuthErrorMessage(error));

            return Results.Json(new { ok = true });
        });

        app.MapPost("/api/avatars/{employeeNo}", async (HttpRequest request, string employeeNo) =>
        {
            var device = Authenticate(request);
            if (device == null) return Unauthorized();

            var user = _users.GetByEmployeeNo(employeeNo);
            if (user == null)
                return Error(404, "user_not_found", "账号不存在。");

            using var buffer = new MemoryStream();
            await request.Body.CopyToAsync(buffer);
            var bytes = buffer.ToArray();
            if (bytes.Length == 0 || bytes.Length > MaxAvatarBytes)
                return Error(413, "avatar_too_large", $"头像不能超过 {MaxAvatarBytes / 1024 / 1024} MB。");

            // 扩展名按 Content-Type 定；只收 PNG/JPEG，防任意文件落盘。
            var contentType = request.ContentType ?? "";
            var ext = contentType.Contains("png", StringComparison.OrdinalIgnoreCase) ? ".png"
                : contentType.Contains("jpeg", StringComparison.OrdinalIgnoreCase) ? ".jpg"
                : contentType.Contains("jpg", StringComparison.OrdinalIgnoreCase) ? ".jpg"
                : null;
            if (ext == null)
                return Error(400, "bad_request", "头像仅支持 PNG / JPEG。");

            var avatar = _users.SaveAvatar(user.Id, bytes, ext);
            return Results.Json(new { ok = true, avatar });
        });

        app.MapGet("/api/avatars/{userId}", (HttpRequest request, string userId) =>
        {
            if (Authenticate(request) == null) return Unauthorized();

            var user = _users.GetById(userId);
            if (user == null)
                return Error(404, "not_found", "账号不存在。");

            var path = _users.GetAvatarAbsolutePath(user.Avatar);
            if (path == null)
                return Error(404, "not_found", "该账号未设置头像。");

            return Results.File(path, user.Avatar.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                ? "image/png"
                : "image/jpeg");
        });

        app.MapPost("/api/sync/push", async (HttpRequest request) =>
        {
            var device = Authenticate(request);
            if (device == null) return Unauthorized();

            var body = await ReadJsonAsync<PushRequest>(request);
            if (body == null)
                return Error(400, "bad_request", "同步请求格式不正确。");

            _sync.TouchDevice(device.Id);
            var results = _sync.ApplyOperations(device, body.Operations);
            return Results.Json(new { ok = true, results });
        });

        app.MapGet("/api/sync/pull", (HttpRequest request) =>
        {
            var device = Authenticate(request);
            if (device == null) return Unauthorized();

            _sync.TouchDevice(device.Id);
            var cursor = ParseLong(request.Query["cursor"], 0);
            var limit = (int)ParseLong(request.Query["limit"], 200);
            var result = _sync.Pull(device.Id, cursor, limit);
            // users 每次全量下发（不参与 cursor 增量）：手机端按 id 幂等 upsert，
            // 用于离线登录校验（契约第 8 节）。账号量级小（几十条），全量代价可忽略。
            return Results.Json(new
            {
                ok = true,
                cursor = result.Cursor,
                hasMore = result.HasMore,
                users = _users.ListAllForSync(),
                changes = result.Changes
            });
        });

        app.MapPost("/api/attachments/{issueId}/{attachmentId}",
            async (HttpRequest request, string issueId, string attachmentId) =>
            {
                var device = Authenticate(request);
                if (device == null) return Unauthorized();

                _sync.TouchDevice(device.Id);
                if (request.ContentLength > SyncRepository.MaxAttachmentBytes + 1024)
                    return Error(413, "attachment_too_large", "单张照片不能超过 8 MB。");

                using var buffer = new MemoryStream();
                await request.Body.CopyToAsync(buffer);
                var result = _sync.SaveAttachment(device, issueId, attachmentId,
                    request.Query["fileName"].ToString(),
                    buffer.ToArray(),
                    request.Query["sha256"].ToString());

                if (!result.Ok)
                {
                    var status = result.Error switch
                    {
                        "attachment_too_large" => 413,
                        "issue_not_found" => 404,
                        _ => 400
                    };
                    return Error(status, result.Error, result.Message);
                }

                return Results.Json(new
                {
                    ok = true,
                    attachmentId = result.AttachmentId,
                    storedPath = result.StoredPath,
                    size = result.Size
                });
            });

        app.MapGet("/api/attachments/{attachmentId}", (HttpRequest request, string attachmentId) =>
        {
            if (Authenticate(request) == null) return Unauthorized();

            var attachment = _attachments.Get(attachmentId);
            if (attachment == null || !_attachments.FileExists(attachment))
                return Error(404, "not_found", "附件不存在。");

            var file = _attachments.AbsolutePath(attachment.StoredPath);
            return Results.File(file, attachment.Mime, attachment.FileName);
        });
    }

    // ---------------------------------------------------------------------
    // HTTP 辅助
    // ---------------------------------------------------------------------

    private DeviceInfo? Authenticate(HttpRequest request)
    {
        var header = request.Headers.Authorization.ToString();
        var token = header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            ? header[7..].Trim()
            : "";
        return token.Length == 0 ? null : _sync.Authenticate(token);
    }

    private static IResult Unauthorized() =>
        Error(401, "unauthorized", "设备未授权，请重新配对。");

    private static IResult Error(int status, string error, string message) =>
        Results.Json(new { ok = false, error, message }, statusCode: status);

    /// <summary>注册/改密错误码 → 中文可读提示（与手机端展示文案对应，契约第 5/6 节）。</summary>
    private static string AuthErrorMessage(string error) => error switch
    {
        "employee_invalid" => "工号需为 3–32 位字母、数字或下划线。",
        "employee_reserved" => "该工号是系统内置账号，不能用于注册。",
        "employee_exists" => "该工号已存在，直接登录即可。",
        "name_invalid" => "请填写姓名。",
        "password_weak" => "密码至少 6 位。",
        "password_wrong" => "旧密码不正确，请重新输入。",
        "user_not_found" => "账号不存在。",
        _ => $"操作失败：{error}"
    };

    private static long ParseLong(string? text, long fallback) =>
        long.TryParse(text, out var value) ? value : fallback;

    private static async Task<T?> ReadJsonAsync<T>(HttpRequest request) where T : class
    {
        // 非 JSON Content-Type 直接按 bad_request 处理：ReadFromJsonAsync 对这类请求
        // 抛 InvalidOperationException，不拦就是 500，现场排障会看到无意义的错误页。
        // 手机端正常请求都带 application/json，这里只是兜底任何第三方探测工具。
        var contentType = request.ContentType ?? "";
        if (!contentType.StartsWith("application/json", StringComparison.OrdinalIgnoreCase))
            return null;

        try
        {
            return await request.ReadFromJsonAsync<T>();
        }
        catch (JsonException)
        {
            return null;
        }
        catch (BadHttpRequestException)
        {
            return null;
        }
    }

    /// <summary>
    /// 本机可被手机访问的 IPv4：跳过回环、隧道、未启用网卡与 169.254 自动地址。
    /// 手机与桌面端必须在同一局域网；跨网段/外网访问不属于 MVP。
    /// </summary>
    public static List<string> LocalIPv4()
    {
        var list = new List<string>();
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up) continue;
                if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback
                    or NetworkInterfaceType.Tunnel) continue;

                foreach (var address in nic.GetIPProperties().UnicastAddresses)
                {
                    if (address.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    var ip = address.Address.ToString();
                    if (ip.StartsWith("169.254.", StringComparison.Ordinal)) continue;
                    if (!list.Contains(ip)) list.Add(ip);
                }
            }
        }
        catch (Exception ex)
        {
            AppLog.Warn($"枚举局域网地址失败：{ex.Message}");
        }
        return list;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
    }
}
