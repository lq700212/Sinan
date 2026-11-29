using System.Text.Json;
using System.Text.Json.Serialization;
using Sinan.Core.Models;
using Sinan.Core.Utils;
using Microsoft.Data.Sqlite;

namespace Sinan.Data;

/// <summary>
/// 种子写入。数据来自客户原表解析产物 shared/db/seed/issues.seed.json（57 条），
/// 机台按真实编号规则归入 P7391-01/02/03；P73913118 保持"待确认"（subproject_id=NULL）。
///
/// 拆成两层（mock 数据收拢为手动操作）：
/// - <see cref="SeedAccounts"/>：账号种子，每次启动幂等执行——新库/重置库必须保证
///   admin 与开发者后门 dev 可登录，否则应用无法进入；
/// - <see cref="SeedDemoData"/>：演示业务数据（项目/机台/问题/阶段），只在 issues 为空时
///   由用户在「系统设置 → 数据与备份」手动注入，不点按钮就是干净的空库。
///
/// 幂等规则：账号 INSERT OR IGNORE 补齐；演示数据不覆盖现场后来改动。
/// seed 标记写 app_meta，便于以后做"恢复样例库"。
/// </summary>
public static class SeedBootstrapper
{
    private const string SeedResource = "Sinan.Data.Seed.issues.seed.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// 注册时禁止占用的工号（含大小写变体）：dev（开发者后门）、developer（角色名，防混淆）、
    /// admin（内置管理员）、engineer（已停用的历史演示账号，注册也不允许占用）。
    /// </summary>
    public static readonly string[] ReservedEmployeeNos =
        { "dev", RoleNames.Developer, RoleNames.Admin, RoleNames.Engineer };

    /// <summary>
    /// 账号种子：每次启动幂等执行。
    /// admin 为内置管理员（初始密码 123456）；dev 为开发者后门（dev123，最高权限 developer 角色），
    /// 不在人员列表展示、不允许注册占用。老库里的 engineer 演示账号已由 dev 替代，此处幂等停用
    /// （保留记录不删除：历史问题/评论里引用的名字不能变成"未知"，见数据模型红线）。
    /// </summary>
    public static void SeedAccounts(SqliteConnection connection)
    {
        var now = AppTime.UtcNowIso();
        // 昵称（users.name）可随时在"编辑资料"里改：内置账号未改昵称时，默认分别是
        // "管理员"（admin）与"开发者"（dev），头像为空（显示首字占位圆）。
        InsertUser(connection, "USR-admin", RoleNames.Admin, "管理员", RoleNames.Admin, "信息部", "123456", now);
        // dev 后门账号：工号固定 "dev"（不是角色字符串 developer），初始密码 dev123。
        InsertUser(connection, "USR-dev", "dev", "开发者", RoleNames.Developer, "", "dev123", now);

        using var deactivate = connection.CreateCommand();
        deactivate.CommandText = """
            UPDATE users SET active=0, updated_at=$now
            WHERE employee_no=$no COLLATE NOCASE AND active=1
            """;
        deactivate.Parameters.AddWithValue("$now", now);
        deactivate.Parameters.AddWithValue("$no", RoleNames.Engineer);
        deactivate.ExecuteNonQuery();
    }

    /// <summary>
    /// 注入演示业务数据（项目/分项目/机台/种子问题/阶段）。
    /// 不检查库里有没有其他数据：mock 数据与现场台账互不影响，点注入就应该能看到演示数据
    /// （旧实现"全库有任何问题就拒绝"会让空项目 + 已有其他项目数据的库永远注入不了）。
    /// 幂等：已存在且未删除的种子问题原样保留（不覆盖现场改动）；只补缺失的、
    /// 以及被「关闭演示数据」软删除的。返回本次新注入/恢复的条数，0 = 演示数据已完整存在。
    /// </summary>
    public static int SeedDemoData(SqliteConnection connection)
    {
        var rows = LoadSeedRows();
        if (rows.Count == 0) return 0;

        // 只要"未删除的 seed 问题"这一口径：现场导入/新建的真实问题不参与判断。
        int CountLiveSeed()
        {
            using var countCommand = connection.CreateCommand();
            countCommand.CommandText =
                "SELECT COUNT(*) FROM issues WHERE source_batch_id = 'seed' AND deleted_at IS NULL";
            return Convert.ToInt32(countCommand.ExecuteScalar());
        }

        var before = CountLiveSeed();

        using var transaction = connection.BeginTransaction();
        var now = AppTime.UtcNowIso();
        var adminId = FindUserId(connection, transaction, "admin") ?? "admin";

        var projectId = "PRJ-P7391";
        InsertProject(connection, transaction, projectId, now);

        var subprojectIds = new Dictionary<string, string>
        {
            [SubprojectRules.P01] = "SUB-P7391-01",
            [SubprojectRules.P02] = "SUB-P7391-02",
            [SubprojectRules.P03] = "SUB-P7391-03"
        };
        foreach (var (code, id) in subprojectIds)
        {
            var sort = code switch
            {
                SubprojectRules.P01 => 1,
                SubprojectRules.P02 => 2,
                _ => 3
            };
            var range = code switch
            {
                SubprojectRules.P01 => "P7391101 – P7391110",
                SubprojectRules.P02 => "P7391201 – P7391208",
                _ => "P7391301 – P7391312"
            };
            InsertSubproject(connection, transaction, id, projectId, code,
                SubprojectRules.DisplayName(code), range, sort, now);
        }

        var machines = rows
            .Select(r => TextUtil.Normalize(r.Machine))
            .Where(code => code.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(code => TextUtil.MachineSeq(code) ?? int.MaxValue)
            .ThenBy(code => code, StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var machineCode in machines)
        {
            var subprojectCode = SubprojectRules.Resolve(machineCode);
            var subprojectId = subprojectCode != null && subprojectIds.TryGetValue(subprojectCode, out var sid)
                ? sid
                : null;
            InsertMachine(connection, transaction, machineCode, projectId, subprojectId,
                TextUtil.MachineSeq(machineCode), now);
        }

        foreach (var row in rows)
        {
            InsertIssue(connection, transaction, row, projectId, adminId, now);
        }

        Database.WriteMeta(connection, "seed_version", "1");
        Database.WriteMeta(connection, "seeded_at", now);
        transaction.Commit();
        return Math.Max(0, CountLiveSeed() - before);
    }

    private static List<SeedIssue> LoadSeedRows()
    {
        var assembly = typeof(SeedBootstrapper).Assembly;
        using var stream = assembly.GetManifestResourceStream(SeedResource)
            ?? throw new InvalidOperationException($"缺少嵌入资源 {SeedResource}");
        using var reader = new StreamReader(stream);
        var json = reader.ReadToEnd();
        return JsonSerializer.Deserialize<List<SeedIssue>>(json, JsonOptions) ?? new List<SeedIssue>();
    }

    private static void InsertUser(SqliteConnection connection, string id, string employeeNo,
        string name, string role, string dept, string password, string now)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT OR IGNORE INTO users
                (id, employee_no, name, password_hash, role, dept, phone, active, created_at, updated_at)
            VALUES ($id, $no, $name, $hash, $role, $dept, '', 1, $now, $now)
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$no", employeeNo);
        command.Parameters.AddWithValue("$name", name);
        command.Parameters.AddWithValue("$hash", PasswordHasher.Hash(password));
        command.Parameters.AddWithValue("$role", role);
        command.Parameters.AddWithValue("$dept", dept);
        command.Parameters.AddWithValue("$now", now);
        command.ExecuteNonQuery();
    }

    private static string? FindUserId(SqliteConnection connection, SqliteTransaction transaction, string employeeNo)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT id FROM users WHERE employee_no=$no";
        command.Parameters.AddWithValue("$no", employeeNo);
        return command.ExecuteScalar() as string;
    }

    private static void InsertProject(SqliteConnection connection, SqliteTransaction transaction,
        string id, string now)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT OR IGNORE INTO projects(id, code, name, customer, status, created_at, updated_at, version)
            VALUES ($id, 'P7391', 'P7391 安装调试问题闭环', '', 'active', $now, $now, 1)
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$now", now);
        command.ExecuteNonQuery();
    }

    private static void InsertSubproject(SqliteConnection connection, SqliteTransaction transaction,
        string id, string projectId, string code, string name, string range, int sort, string now)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT OR IGNORE INTO subprojects(id, project_id, code, name, machine_range, status, sort_no, created_at, updated_at, version)
            VALUES ($id, $project, $code, $name, $range, 'active', $sort, $now, $now, 1)
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$code", code);
        command.Parameters.AddWithValue("$name", name);
        command.Parameters.AddWithValue("$range", range);
        command.Parameters.AddWithValue("$sort", sort);
        command.Parameters.AddWithValue("$now", now);
        command.ExecuteNonQuery();
    }

    private static void InsertMachine(SqliteConnection connection, SqliteTransaction transaction,
        string code, string projectId, string? subprojectId, int? seq, string now)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT OR IGNORE INTO machines(id, project_id, subproject_id, code, name, seq_no, status, created_at, updated_at, version)
            VALUES ($id, $project, $sub, $code, $code, $seq, 'active', $now, $now, 1)
            """;
        command.Parameters.AddWithValue("$id", "MCH-" + code);
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$sub", (object?)subprojectId ?? DBNull.Value);
        command.Parameters.AddWithValue("$code", code);
        command.Parameters.AddWithValue("$seq", (object?)seq ?? DBNull.Value);
        command.Parameters.AddWithValue("$now", now);
        command.ExecuteNonQuery();
    }

    private static void InsertIssue(SqliteConnection connection, SqliteTransaction transaction,
        SeedIssue row, string projectId, string adminId, string now)
    {
        var machineCode = TextUtil.Normalize(row.Machine);
        var machineId = "MCH-" + machineCode;
        var subprojectCode = SubprojectRules.Resolve(machineCode);
        var subprojectId = subprojectCode switch
        {
            SubprojectRules.P01 => "SUB-P7391-01",
            SubprojectRules.P02 => "SUB-P7391-02",
            SubprojectRules.P03 => "SUB-P7391-03",
            _ => null
        };

        var status = IssueStatuses.Normalize(row.Status);

        using var issueCommand = connection.CreateCommand();
        issueCommand.Transaction = transaction;
        issueCommand.CommandText = """
            INSERT INTO issues
                (id, project_id, subproject_id, machine_id, seq_no, title, solution, status, priority,
                 category, completion_text, closed_at, source_batch_id, source_row, created_by, updated_by,
                 created_at, updated_at, version, deleted_at)
            VALUES
                ($id, $project, $sub, $machine, $seq, $title, $solution, $status, '中',
                 '', $completion, NULL, 'seed', $row, $admin, $admin, $now, $now, 1, NULL)
            ON CONFLICT(id) DO UPDATE SET
                deleted_at = NULL,
                updated_at = excluded.updated_at,
                version = issues.version + 1
            WHERE issues.deleted_at IS NOT NULL
            """;
        issueCommand.Parameters.AddWithValue("$id", row.Id);
        issueCommand.Parameters.AddWithValue("$project", projectId);
        issueCommand.Parameters.AddWithValue("$sub", (object?)subprojectId ?? DBNull.Value);
        issueCommand.Parameters.AddWithValue("$machine", machineId);
        issueCommand.Parameters.AddWithValue("$seq", TextUtil.Normalize(row.Seq));
        issueCommand.Parameters.AddWithValue("$title", row.Title ?? "");
        issueCommand.Parameters.AddWithValue("$solution", row.Solution ?? "");
        issueCommand.Parameters.AddWithValue("$status", status);
        issueCommand.Parameters.AddWithValue("$completion", row.Completion ?? "");
        issueCommand.Parameters.AddWithValue("$row", (object?)row.SourceRow ?? DBNull.Value);
        issueCommand.Parameters.AddWithValue("$admin", adminId);
        issueCommand.Parameters.AddWithValue("$now", now);
        issueCommand.ExecuteNonQuery();

        foreach (var code in StageCodes.All)
        {
            row.Stages.TryGetValue(code, out var stage);
            var owner = stage?.Owner?.Trim() ?? "";
            var dueRaw = stage?.RawDue?.Trim() ?? "";
            var dueDate = stage?.Due;
            var state = string.IsNullOrWhiteSpace(stage?.State)
                ? StageRules.InferState(owner, dueRaw)
                : StageStates.Parse(stage.State);
            var note = stage?.Note ?? "";

            using var stageCommand = connection.CreateCommand();
            stageCommand.Transaction = transaction;
            stageCommand.CommandText = """
                INSERT OR IGNORE INTO issue_stages
                    (id, issue_id, stage_code, owner_text, owner_ids, due_date, due_raw, state, actual_date, remark, updated_at, version)
                VALUES ($id, $issue, $code, $owner, '', $due, $raw, $state, NULL, $note, $now, 1)
                """;
            stageCommand.Parameters.AddWithValue("$id", $"{row.Id}-{code}");
            stageCommand.Parameters.AddWithValue("$issue", row.Id);
            stageCommand.Parameters.AddWithValue("$code", code);
            stageCommand.Parameters.AddWithValue("$owner", owner);
            stageCommand.Parameters.AddWithValue("$due", (object?)AppTime.ToDb(dueDate) ?? DBNull.Value);
            stageCommand.Parameters.AddWithValue("$raw", dueRaw);
            stageCommand.Parameters.AddWithValue("$state", StageStates.ToDb(state));
            stageCommand.Parameters.AddWithValue("$note", note);
            stageCommand.Parameters.AddWithValue("$now", now);
            stageCommand.ExecuteNonQuery();
        }
    }

    private sealed class SeedIssue
    {
        [JsonPropertyName("id")] public string Id { get; set; } = "";
        [JsonPropertyName("seq")] public string Seq { get; set; } = "";
        [JsonPropertyName("machine")] public string Machine { get; set; } = "";
        [JsonPropertyName("title")] public string Title { get; set; } = "";
        [JsonPropertyName("solution")] public string Solution { get; set; } = "";
        [JsonPropertyName("status")] public string Status { get; set; } = "";
        [JsonPropertyName("completion")] public string Completion { get; set; } = "";
        [JsonPropertyName("source_row")] public int? SourceRow { get; set; }

        [JsonPropertyName("stages")]
        public Dictionary<string, SeedStage> Stages { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private sealed class SeedStage
    {
        [JsonPropertyName("label")] public string Label { get; set; } = "";
        [JsonPropertyName("owner")] public string Owner { get; set; } = "";
        [JsonPropertyName("due")] public DateOnly? Due { get; set; }
        [JsonPropertyName("raw_due")] public string RawDue { get; set; } = "";
        [JsonPropertyName("note")] public string Note { get; set; } = "";
        [JsonPropertyName("state")] public string State { get; set; } = "";
    }
}
