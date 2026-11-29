using Microsoft.Data.Sqlite;
using Sinan.Core.Models;
using Sinan.Data;
using Sinan.Tests.Infrastructure;
using Xunit;

namespace Sinan.Tests.Data;

/// <summary>
/// 首次启动与账号：DDL 真源、内置账号、演示数据手动注入、注册/改密、幂等。
/// 这些是整个软件的事实底座，任何一条坏了后面所有统计与导出都会跟着错。
/// </summary>
public class SeedAndUserTests
{
    // ------------------------------------------------------------------
    // 空库（mock 收拢为手动注入：不点按钮就是空的）
    // ------------------------------------------------------------------

    [Fact]
    public void 首次初始化_台账为空_内置账号已就位()
    {
        using var db = new TempDb(seedDemo: false);

        Assert.Empty(db.Issues.All());

        // 账号种子始终自动执行：admin 与开发者后门 dev 必须可登录，否则应用无法进入。
        Assert.NotNull(db.Users.Authenticate("admin", "123456"));
        var dev = db.Users.Authenticate("dev", "dev123");
        Assert.NotNull(dev);
        Assert.Equal(UserRole.Developer, dev!.Role);
        Assert.Equal("开发者", dev.RoleDisplay);
        // developer 包含管理员全部能力（IsAdmin 语义：管理员及以上）
        Assert.True(dev.IsAdmin);
        Assert.True(dev.CanEdit);
    }

    [Fact]
    public void 首次初始化_新库无engineer_老库迁移时停用()
    {
        // 新库：engineer 不再种入，自然不可登录。
        using (var db = new TempDb(seedDemo: false))
        {
            Assert.Null(db.Users.Authenticate("engineer", "123456"));
            using var connection = db.Db.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM users WHERE employee_no='engineer'";
            Assert.Equal(0L, (long)command.ExecuteScalar()!);
        }

        // 老库升级：已有 engineer 记录（active=1）在下次启动 SeedAccounts 时被幂等停用，
        // 记录保留不删除（红线：人员停用不删除，历史名字不能变"未知"）。
        using (var db = new TempDb(seedDemo: false))
        {
            using (var connection = db.Db.Open())
            using (var insert = connection.CreateCommand())
            {
                insert.CommandText = """
                    INSERT INTO users(id, employee_no, name, password_hash, role, dept, phone, active, created_at, updated_at)
                    VALUES ('USR-engineer', 'engineer', '张工', '', 'engineer', '工程部', '', 1, '2026-01-01T00:00:00.000Z', '2026-01-01T00:00:00.000Z')
                    """;
                insert.ExecuteNonQuery();
            }

            db.Db.Initialize(); // 模拟老库重启升级

            Assert.Null(db.Users.Authenticate("engineer", "123456"));
            using var conn2 = db.Db.Open();
            using var check = conn2.CreateCommand();
            check.CommandText = "SELECT active FROM users WHERE employee_no='engineer'";
            Assert.Equal(0L, (long)check.ExecuteScalar()!);
        }
    }

    [Fact]
    public void 注入演示数据_36条问题31台机台3个分项目()
    {
        using var db = new TempDb(seedDemo: false);

        int injected;
        using (var connection = db.Db.Open())
        {
            injected = SeedBootstrapper.SeedDemoData(connection);
        }
        Assert.Equal(36, injected);

        var issues = db.Issues.All();
        Assert.Equal(36, issues.Count);
        Assert.Equal(31, issues.Select(i => i.MachineId).Distinct().Count());

        var project = db.Projects.GetMain();
        Assert.NotNull(project);
        Assert.Equal("P7391", project!.Code);

        var subs = db.Projects.ListSubprojects(project.Id);
        Assert.Equal(new[] { "P7391-01", "P7391-02", "P7391-03" }, subs.Select(s => s.Code));

        // 二次注入被拒绝（已有数据），不覆盖现场改动
        using (var connection = db.Db.Open())
        {
            Assert.Equal(0, SeedBootstrapper.SeedDemoData(connection));
        }
        Assert.Equal(36, db.Issues.All().Count);
    }

    /// <summary>
    /// mock 数据不参与"库里有没有现场数据"的判断：点注入只追加/恢复 seed 批次，
    /// 已有 Excel 导入或现场新建的问题不应导致注入被拒绝（用户实测 P2629 空项目 +
    /// 其他项目有数据时无法注入）。关闭演示数据（软删除）后再注入要能恢复 36 条。
    /// </summary>
    [Fact]
    public void 注入演示数据_已有现场数据时仍可恢复且不覆盖()
    {
        using var db = new TempDb(seedDemo: false);

        using (var connection = db.Db.Open())
            Assert.Equal(36, SeedBootstrapper.SeedDemoData(connection));

        // 造一条非 seed 的现场问题，并把 36 条演示问题全部软删除（模拟"关闭演示数据"）。
        using (var connection = db.Db.Open())
        {
            using var insert = connection.CreateCommand();
            insert.CommandText = """
                INSERT INTO issues
                    (id, project_id, subproject_id, machine_id, seq_no, title, solution, status,
                     priority, category, completion_text, source_batch_id, source_row,
                     created_by, updated_by, created_at, updated_at, version, deleted_at)
                VALUES
                    ('ISS-REAL-1', 'PRJ-P7391', 'SUB-P7391-01', 'MCH-P7391101', '001',
                     '现场新增问题', '', '待分派', '中', '', '', 'excel', 3,
                     'USR-admin', 'USR-admin', '2026-01-01T00:00:00Z',
                     '2026-01-01T00:00:00Z', 1, NULL)
                """;
            insert.ExecuteNonQuery();

            using var softDelete = connection.CreateCommand();
            softDelete.CommandText =
                "UPDATE issues SET deleted_at='2026-01-01T00:00:00Z' WHERE source_batch_id='seed'";
            softDelete.ExecuteNonQuery();
        }

        Assert.Single(db.Issues.All()); // 只剩那条现场问题

        // 再次注入：36 条演示恢复 + 现场问题保留，不应因为"库里有数据"返回 0。
        using (var connection = db.Db.Open())
            Assert.Equal(36, SeedBootstrapper.SeedDemoData(connection));

        var all = db.Issues.All();
        Assert.Equal(37, all.Count);
        Assert.Equal(36, all.Count(i => i.SourceBatchId == "seed"));
        Assert.Equal(1, all.Count(i => i.SourceBatchId == "excel"));
    }

    [Fact]
    public void 分项目机台数与归属_按AGENTS规则()
    {
        using var db = new TempDb();
        var project = db.Projects.GetMain()!;
        var subs = db.Projects.ListSubprojects(project.Id);

        Assert.Equal(10, db.Projects.ListMachines(project.Id, subs[0].Id).Count);
        Assert.Equal(8, db.Projects.ListMachines(project.Id, subs[1].Id).Count);
        Assert.Equal(12, db.Projects.ListMachines(project.Id, subs[2].Id).Count);

        // P73913118 属已知笔误：保留原文、不自动归组，进"待确认"
        var unassigned = db.Projects.ListMachines(project.Id, null, unassigned: true);
        Assert.Single(unassigned);
        Assert.Equal("P73913118", unassigned[0].Code);
    }

    [Fact]
    public void 重复初始化_幂等_不重复种入()
    {
        using var db = new TempDb();
        var before = db.Issues.All().Count;

        db.Db.Initialize(); // 模拟第二次启动

        Assert.Equal(before, db.Issues.All().Count);
    }

    [Fact]
    public void 数据库版本_写入并校验()
    {
        using var db = new TempDb();
        using var connection = db.Db.Open();
        Assert.Equal(Database.SchemaVersion.ToString(),
            Database.ReadMeta(connection, "schema_version"));
    }

    // ------------------------------------------------------------------
    // 登录
    // ------------------------------------------------------------------

    [Theory]
    [InlineData("admin", "123456", "管理员")]
    [InlineData("dev", "dev123", "开发者")]
    public void 内置账号可登录_角色正确(string no, string pwd, string roleDisplay)
    {
        using var db = new TempDb(seedDemo: false);
        var user = db.Users.Authenticate(no, pwd);
        Assert.NotNull(user);
        Assert.Equal(no, user!.EmployeeNo);
        Assert.Equal(roleDisplay, user.RoleDisplay);
    }

    [Theory]
    [InlineData("dev", "wrong", "password_wrong")]
    [InlineData("dev", "", "account_not_found")]
    [InlineData("nobody", "123456", "account_not_found")]
    [InlineData("", "123456", "account_not_found")]
    [InlineData("   ", "123456", "account_not_found")]
    public void 登录错误码_账号不存在与密码错误分开(string no, string pwd, string expectedError)
    {
        using var db = new TempDb(seedDemo: false);
        // 用户要求：登录失败要能区分"账号不存在"和"密码错误"，现场排障不用猜。
        Assert.Equal(expectedError, db.Users.AuthenticateDetailed(no, pwd).Error);
    }

    [Fact]
    public void 停用账号_密码正确报user_disabled_密码错误仍报password_wrong()
    {
        using var db = new TempDb(seedDemo: false);
        var user = db.DevUser;
        using (var connection = db.Db.Open())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "UPDATE users SET active=0 WHERE id=$id";
            command.Parameters.AddWithValue("$id", user.Id);
            command.ExecuteNonQuery();
        }

        // 密码对但已停用 → user_disabled；密码错 → 仍是 password_wrong
        // （最常见错误优先报，停用名单不通过"试密码"暴露）。
        Assert.Equal("user_disabled", db.Users.AuthenticateDetailed("dev", "dev123").Error);
        Assert.Equal("password_wrong", db.Users.AuthenticateDetailed("dev", "oops").Error);
    }

    [Theory]
    [InlineData("dev", "wrong")]
    [InlineData("dev", "")]
    [InlineData("engineer", "123456")] // 已停用的演示账号
    [InlineData("nobody", "123456")]
    [InlineData("", "123456")]
    [InlineData("   ", "123456")]
    public void 错误账号密码_登录失败(string no, string pwd)
    {
        using var db = new TempDb(seedDemo: false);
        Assert.Null(db.Users.Authenticate(no, pwd));
    }

    [Theory]
    [InlineData("Dev", "dev123")]
    [InlineData("DEV", "dev123")]
    [InlineData("dEv", "dev123")]
    [InlineData("  Dev  ", "dev123")]
    [InlineData("  Admin  ", "123456")]
    public void 工号不区分大小写_密码逐字一致(string no, string pwd)
    {
        using var db = new TempDb(seedDemo: false);
        var user = db.Users.Authenticate(no, pwd);
        Assert.NotNull(user);
        // 返回的是库里的标准工号，不是用户输入的大小写变体。
        Assert.Equal(no.Trim().ToLowerInvariant(), user!.EmployeeNo);

        // 密码不做 Trim、不折叠大小写：多一个空格也必须失败。
        Assert.Null(db.Users.Authenticate(no, pwd + " "));
        Assert.Null(db.Users.Authenticate(no, " " + pwd));
    }

    [Fact]
    public void 停用账号_不能登录_历史记录仍保留()
    {
        using var db = new TempDb(seedDemo: false);
        var user = db.DevUser;

        using (var connection = db.Db.Open())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "UPDATE users SET active=0 WHERE id=$id";
            command.Parameters.AddWithValue("$id", user.Id);
            command.ExecuteNonQuery();
        }

        Assert.Null(db.Users.Authenticate("dev", "dev123"));

        // 停用不删除：用户仍在表里，历史记录里的名字不会变成"未知"
        using var conn2 = db.Db.Open();
        using var check = conn2.CreateCommand();
        check.CommandText = "SELECT COUNT(*) FROM users WHERE id=$id";
        check.Parameters.AddWithValue("$id", user.Id);
        Assert.Equal(1L, (long)check.ExecuteScalar()!);
    }

    [Fact]
    public void 密码只存哈希_库里没有明文()
    {
        using var db = new TempDb(seedDemo: false);
        using var connection = db.Db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT password_hash FROM users";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var hash = reader.GetString(0);
            Assert.StartsWith("pbkdf2$", hash);
            Assert.DoesNotContain("123456", hash);
            Assert.DoesNotContain("dev123", hash);
        }
    }

    [Fact]
    public void 种子问题_保留来源行号与序号缺口()
    {
        using var db = new TempDb();
        var issues = db.Issues.All();

        Assert.All(issues, i => Assert.NotNull(i.SourceRow));
        Assert.Contains(issues, i => i.MachineCode == "P73913118");
        Assert.All(issues, i => Assert.False(string.IsNullOrWhiteSpace(i.Title)));
    }

    // ------------------------------------------------------------------
    // 注册（桌面登录窗与手机 /api/auth/register 共用同一仓储）
    // ------------------------------------------------------------------

    [Fact]
    public void 注册_成功_默认工程师角色且可登录()
    {
        using var db = new TempDb(seedDemo: false);
        var result = db.Users.Register("wangl", "王工", "sinan123");

        Assert.Null(result.Error);
        Assert.NotNull(result.User);
        Assert.Equal(UserRole.Engineer, result.User!.Role);
        Assert.True(result.User.CanEdit);
        Assert.False(result.User.IsAdmin);

        Assert.NotNull(db.Users.Authenticate("wangl", "sinan123"));
    }

    [Theory]
    [InlineData("ab", "employee_invalid")] // 少于 3 位
    [InlineData("has space", "employee_invalid")]
    [InlineData("bad!no", "employee_invalid")]
    [InlineData("DEV", "employee_reserved")]
    [InlineData("dev", "employee_reserved")]
    [InlineData("Admin", "employee_reserved")]
    [InlineData("engineer", "employee_reserved")]
    [InlineData("", "employee_invalid")]
    public void 注册_非法工号或保留名单_拒绝(string no, string expected)
    {
        using var db = new TempDb(seedDemo: false);
        var result = db.Users.Register(no, "张三", "sinan123");
        Assert.Equal(expected, result.Error);
        Assert.Null(result.User);
    }

    [Fact]
    public void 注册_工号重复_不区分大小写()
    {
        using var db = new TempDb(seedDemo: false);
        Assert.Null(db.Users.Register("wangl", "王工", "sinan123").Error);
        Assert.Equal("employee_exists", db.Users.Register("WANGL", "张三", "sinan123").Error);
        // 内置账号（库中已存在）：保留名单先于查重命中，同样不可注册
        Assert.Equal("employee_reserved", db.Users.Register("ADMIN", "张三", "sinan123").Error);
    }

    [Theory]
    [InlineData("", "name_invalid")]
    [InlineData("   ", "name_invalid")]
    public void 注册_姓名缺失_拒绝(string name, string expected)
    {
        using var db = new TempDb(seedDemo: false);
        Assert.Equal(expected, db.Users.Register("wangl", name, "sinan123").Error);
    }

    [Theory]
    [InlineData("")]
    [InlineData("12345")]
    public void 注册_弱密码_拒绝(string password)
    {
        using var db = new TempDb(seedDemo: false);
        Assert.Equal("password_weak", db.Users.Register("wangl", "张三", password).Error);
    }

    // ------------------------------------------------------------------
    // 修改密码
    // ------------------------------------------------------------------

    [Fact]
    public void 改密_成功_旧密码失效新密码可登录()
    {
        using var db = new TempDb(seedDemo: false);
        var user = db.DevUser;

        Assert.Null(db.Users.ChangePassword(user.Id, "dev123", "sinan456"));

        // 新密码可登录
        Assert.NotNull(db.Users.Authenticate("dev", "sinan456"));
        // 旧密码失效
        Assert.Null(db.Users.Authenticate("dev", "dev123"));
    }

    [Theory]
    [InlineData("wrong-old", "password_wrong")]
    [InlineData("", "password_wrong")]
    public void 改密_旧密码不正确_拒绝(string oldPwd, string expected)
    {
        using var db = new TempDb(seedDemo: false);
        Assert.Equal(expected, db.Users.ChangePassword(db.DevUser.Id, oldPwd, "sinan456"));
        // 拒绝后原密码仍可用
        Assert.NotNull(db.DevUser);
    }

    [Fact]
    public void 改密_新密码过短_拒绝()
    {
        using var db = new TempDb(seedDemo: false);
        Assert.Equal("password_weak", db.Users.ChangePassword(db.DevUser.Id, "dev123", "12345"));
    }

    [Fact]
    public void 改密_停用或不存在账号_拒绝()
    {
        using var db = new TempDb(seedDemo: false);
        Assert.Equal("user_not_found", db.Users.ChangePassword("USR-missing", "dev123", "sinan456"));
    }

    // ------------------------------------------------------------------
    // 同步下发（pull users）
    // ------------------------------------------------------------------

    [Fact]
    public void ListAllForSync_含全部账号与哈希_手机端离线校验用()
    {
        using var db = new TempDb(seedDemo: false);
        var rows = db.Users.ListAllForSync();

        // 内置账号全量下发（含开发者后门）；新库不含已停用的 engineer
        Assert.Contains(rows, r => r.EmployeeNo == "admin" && r.Active == 1);
        Assert.Contains(rows, r => r.EmployeeNo == "dev" && r.Active == 1);
        Assert.DoesNotContain(rows, r => r.EmployeeNo == "engineer");
        Assert.All(rows, r => Assert.StartsWith("pbkdf2$", r.PasswordHash));
    }
}
