using Microsoft.Data.Sqlite;
using Sinan.Core.Models;
using Sinan.Core.Utils;

namespace Sinan.Data.Repositories;

/// <summary>
/// 账号仓储：登录验证、注册、改密与用户列表。密码只以 PBKDF2 哈希存取。
/// MVP 只做页面门禁：开发者（后门）/ 管理员 / 工程师 / 只读。
/// </summary>
public sealed class UserRepository
{
    private readonly Database _database;

    public UserRepository(Database database) => _database = database;

    /// <summary>
    /// 登录结果：User 非 null 即成功；Error 为错误码（account_not_found / password_wrong /
    /// user_disabled），由登录窗就地翻译。内部工作台按用户要求把"账号不存在"与"密码错误"
    /// 分开提示（现场排障更快，防枚举口径不适用于封闭调试组）。
    /// </summary>
    public sealed record UserLoginResult(User? User, string? Error);

    /// <summary>
    /// 登录（带错误区分）：工号不区分大小写（现场常输 Engineer / ENGINEER），密码必须
    /// 逐字一致。判定顺序：查无工号 → account_not_found；密码错 → password_wrong
    /// （最常见错误优先报）；密码对但已停用 → user_disabled（停用账号的存在性只在
    /// 密码正确时暴露，避免扫工号探测停用名单）。
    /// </summary>
    public UserLoginResult AuthenticateDetailed(string employeeNo, string password)
    {
        // 空输入按查无此账号处理（表单已先行校验非空，这里只是兜底归类）。
        if (string.IsNullOrWhiteSpace(employeeNo) || string.IsNullOrEmpty(password))
            return new UserLoginResult(null, "account_not_found");

        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        // 故意不带 active=1：停用账号也要先比对密码，才能把"密码错"与"已停用"分开。
        command.CommandText = """
            SELECT * FROM users
            WHERE employee_no=$no COLLATE NOCASE
            """;
        command.Parameters.AddWithValue("$no", employeeNo.Trim());
        using var reader = command.ExecuteReader();
        if (!reader.Read()) return new UserLoginResult(null, "account_not_found");

        var hash = reader.Str("password_hash");
        if (!PasswordHasher.Verify(password, hash)) return new UserLoginResult(null, "password_wrong");

        var user = Map(reader);
        if (!user.Active) return new UserLoginResult(null, "user_disabled");

        reader.Close();
        UpdateLastLogin(connection, user.Id);
        return new UserLoginResult(user, null);
    }

    /// <summary>
    /// 工号不区分大小写（现场常输 Engineer / ENGINEER），密码必须逐字一致。
    /// SQLite 的 COLLATE NOCASE 只折叠 ASCII 大小写，工号是 ASCII，足够。
    /// 语义保持"失败统一返回 null"——配对/设备鉴权等只需要布尔结果的调用方用这个；
    /// 登录窗要区分错误码，走 <see cref="AuthenticateDetailed"/>。
    /// </summary>
    public User? Authenticate(string employeeNo, string password)
        => AuthenticateDetailed(employeeNo, password).User;

    /// <summary>
    /// 注册新账号（桌面登录窗直写本地主库；手机端走 /api/auth/register 到同一仓储）。
    /// 返回的 Error 与 shared/api/sync-api.md 第 5 节错误码一一对应。
    /// 成功账号 role 固定 engineer、active=1。
    /// </summary>
    public RegisterResult Register(string employeeNo, string name, string password)
    {
        var no = (employeeNo ?? "").Trim();
        if (no.Length is < 3 or > 32 || !no.All(c => char.IsAsciiLetterOrDigit(c) || c == '_'))
            return new RegisterResult(null, "employee_invalid");
        if (SeedBootstrapper.ReservedEmployeeNos.Any(r =>
                string.Equals(r, no, StringComparison.OrdinalIgnoreCase)))
            return new RegisterResult(null, "employee_reserved");

        var display = (name ?? "").Trim();
        if (display.Length == 0)
            return new RegisterResult(null, "name_invalid");
        if (string.IsNullOrEmpty(password) || password.Length < 6)
            return new RegisterResult(null, "password_weak");

        using (var connection = _database.Open())
        {
            using var exists = connection.CreateCommand();
            exists.CommandText = "SELECT COUNT(*) FROM users WHERE employee_no=$no COLLATE NOCASE";
            exists.Parameters.AddWithValue("$no", no);
            if (Convert.ToInt32(exists.ExecuteScalar()) > 0)
                return new RegisterResult(null, "employee_exists");

            var now = AppTime.UtcNowIso();
            var user = new User
            {
                Id = "USR-" + Guid.NewGuid().ToString("N")[..12],
                EmployeeNo = no,
                Name = display,
                Role = UserRole.Engineer
            };
            using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO users
                    (id, employee_no, name, password_hash, role, dept, phone, active, created_at, updated_at)
                VALUES ($id, $no, $name, $hash, 'engineer', '', '', 1, $now, $now)
                """;
            command.Parameters.AddWithValue("$id", user.Id);
            command.Parameters.AddWithValue("$no", no);
            command.Parameters.AddWithValue("$name", display);
            command.Parameters.AddWithValue("$hash", PasswordHasher.Hash(password));
            command.Parameters.AddWithValue("$now", now);
            command.ExecuteNonQuery();
            return new RegisterResult(user, null);
        }
    }

    /// <summary>
    /// 修改密码：校验旧密码 → 新密码 PBKDF2 重哈希落库。
    /// 返回的 Error 与契约第 6 节一致；成功返回 null。
    /// </summary>
    public string? ChangePassword(string userId, string oldPassword, string newPassword)
    {
        if (string.IsNullOrEmpty(newPassword) || newPassword.Length < 6)
            return "password_weak";

        using var connection = _database.Open();
        string currentHash;
        using (var query = connection.CreateCommand())
        {
            query.CommandText = "SELECT password_hash FROM users WHERE id=$id AND active=1";
            query.Parameters.AddWithValue("$id", userId);
            var found = query.ExecuteScalar() as string;
            if (found == null) return "user_not_found";
            currentHash = found;
        }

        if (!PasswordHasher.Verify(oldPassword ?? "", currentHash))
            return "password_wrong";

        using var update = connection.CreateCommand();
        update.CommandText = "UPDATE users SET password_hash=$hash, updated_at=$now WHERE id=$id";
        update.Parameters.AddWithValue("$hash", PasswordHasher.Hash(newPassword));
        update.Parameters.AddWithValue("$now", AppTime.UtcNowIso());
        update.Parameters.AddWithValue("$id", userId);
        update.ExecuteNonQuery();
        return null;
    }

    public User? GetById(string id)
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT * FROM users WHERE id=$id";
        command.Parameters.AddWithValue("$id", id);
        using var reader = command.ExecuteReader();
        return reader.Read() ? Map(reader) : null;
    }

    /// <summary>按工号查用户（不区分大小写，含停用账号）；手机端改密按工号定位。</summary>
    public User? GetByEmployeeNo(string employeeNo)
    {
        if (string.IsNullOrWhiteSpace(employeeNo)) return null;
        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT * FROM users WHERE employee_no=$no COLLATE NOCASE";
        command.Parameters.AddWithValue("$no", employeeNo.Trim());
        using var reader = command.ExecuteReader();
        return reader.Read() ? Map(reader) : null;
    }

    /// <summary>
    /// 读当前密码哈希（/api/auth/change-password 响应回传给发起设备，
    /// 让它立即更新本地副本，不必等下一次 pull）。仅同步链路使用，不进 UI。
    /// </summary>
    public string? GetPasswordHash(string userId)
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT password_hash FROM users WHERE id=$id";
        command.Parameters.AddWithValue("$id", userId);
        return command.ExecuteScalar() as string;
    }

    public List<User> ListActive()
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT * FROM users WHERE active=1 ORDER BY role, name";
        using var reader = command.ExecuteReader();
        var list = new List<User>();
        while (reader.Read()) list.Add(Map(reader));
        return list;
    }

    /// <summary>
    /// 同步下发用：全量账号（含停用与 password_hash）。只在 SyncServer 的 pull 里使用，
    /// 手机端拿哈希做离线登录校验（契约第 8 节），不进入任何 UI。
    /// </summary>
    public List<UserSyncRow> ListAllForSync()
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT * FROM users ORDER BY employee_no";
        using var reader = command.ExecuteReader();
        var list = new List<UserSyncRow>();
        while (reader.Read())
        {
            list.Add(new UserSyncRow(
                reader.Str("id"),
                reader.Str("employee_no"),
                reader.Str("name"),
                reader.Str("password_hash"),
                reader.Str("role"),
                reader.Str("avatar"),
                reader.Str("dept"),
                reader.Str("phone"),
                reader.Bool("active") ? 1 : 0,
                reader.Str("updated_at")));
        }
        return list;
    }

    /// <summary>
    /// 修改昵称（users.name）：契约 6.1 的落库。昵称即界面显示名，空/超长拒绝。
    /// 返回的 Error 为 null 表示成功。
    /// </summary>
    public string? UpdateName(string userId, string name)
    {
        var display = (name ?? "").Trim();
        if (display.Length == 0 || display.Length > 32) return "name_invalid";

        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE users SET name=$name, updated_at=$now WHERE id=$id";
        command.Parameters.AddWithValue("$name", display);
        command.Parameters.AddWithValue("$now", AppTime.UtcNowIso());
        command.Parameters.AddWithValue("$id", userId);
        command.ExecuteNonQuery();
        return null;
    }

    /// <summary>
    /// 保存头像：字节直接落盘 avatars/{userId}{ext} 并更新 users.avatar。
    /// 压缩（长边 256px）在 App 层完成，Data 层只管文件与列。ext 含点（.png/.jpg）。
    /// 换头像时旧的先删，避免旧扩展名文件残留。
    /// </summary>
    public string SaveAvatar(string userId, byte[] bytes, string ext)
    {
        var fileName = $"{userId}{ext}";
        Directory.CreateDirectory(_database.Paths.AvatarsDir);
        foreach (var old in Directory.GetFiles(_database.Paths.AvatarsDir, $"{userId}.*"))
            File.Delete(old);

        File.WriteAllBytes(Path.Combine(_database.Paths.AvatarsDir, fileName), bytes);

        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE users SET avatar=$avatar, updated_at=$now WHERE id=$id";
        command.Parameters.AddWithValue("$avatar", fileName);
        command.Parameters.AddWithValue("$now", AppTime.UtcNowIso());
        command.Parameters.AddWithValue("$id", userId);
        command.ExecuteNonQuery();
        return fileName;
    }

    /// <summary>头像文件绝对路径；avatar 为空或文件不存在时返回 null。</summary>
    public string? GetAvatarAbsolutePath(string avatar)
    {
        if (string.IsNullOrWhiteSpace(avatar)) return null;
        var path = Path.Combine(_database.Paths.AvatarsDir, avatar);
        return File.Exists(path) ? path : null;
    }

    private static void UpdateLastLogin(SqliteConnection connection, string userId)
    {
        // users 表没有 last_login 字段；登录成功只更新 updated_at 会污染业务语义，
        // 这里暂不落库。将来如需登录审计，写入 activity_log 的 entity='auth' 即可。
        _ = connection;
        _ = userId;
    }

    private static User Map(SqliteDataReader reader) => new()
    {
        Id = reader.Str("id"),
        EmployeeNo = reader.Str("employee_no"),
        Name = reader.Str("name"),
        Role = RoleNames.Parse(reader.Str("role")),
        Avatar = reader.Str("avatar"),
        Dept = reader.Str("dept"),
        Phone = reader.Str("phone"),
        Active = reader.Bool("active"),
        CreatedAt = reader.Str("created_at"),
        UpdatedAt = reader.Str("updated_at")
    };
}

/// <summary>注册结果：User 为 null 时 Error 说明原因（契约第 5 节错误码）。</summary>
public sealed record RegisterResult(User? User, string? Error);

/// <summary>pull 下发的账号行。比 User 多 password_hash——契约第 8 节允许明文局域网内下发哈希供离线校验。</summary>
public sealed record UserSyncRow(
    string Id,
    string EmployeeNo,
    string Name,
    string PasswordHash,
    string Role,
    string Avatar,
    string Dept,
    string Phone,
    int Active,
    string UpdatedAt);
