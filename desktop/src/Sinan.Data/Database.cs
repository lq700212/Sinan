using Microsoft.Data.Sqlite;

namespace Sinan.Data;

/// <summary>
/// 运行时数据路径。所有可变数据都放 %LOCALAPPDATA%\Sinan，仓库里不落库：
///   data\sinan.db / attachments\ / logs\ / archive\
/// 环境变量 SINAN_DATA_DIR 可整体改根目录（现场把数据放 D 盘或共享盘时用）。
/// </summary>
public sealed class DataPaths
{
    public const string RootEnvVar = "SINAN_DATA_DIR";

    public string Root { get; }
    public string DataDir { get; }
    public string DbPath { get; }
    public string AttachmentsDir { get; }
    /// <summary>账号头像目录：users.avatar 存此目录下的文件名（手机端经 /api/avatars 读写）。</summary>
    public string AvatarsDir { get; }
    public string LogsDir { get; }
    public string ArchiveDir { get; }

    public DataPaths(string root)
    {
        Root = Path.GetFullPath(root);
        DataDir = Path.Combine(Root, "data");
        DbPath = Path.Combine(DataDir, "sinan.db");
        AttachmentsDir = Path.Combine(Root, "attachments");
        AvatarsDir = Path.Combine(Root, "avatars");
        LogsDir = Path.Combine(Root, "logs");
        ArchiveDir = Path.Combine(Root, "archive");
    }

    public static DataPaths CreateDefault()
    {
        var env = Environment.GetEnvironmentVariable(RootEnvVar);
        var root = string.IsNullOrWhiteSpace(env)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Sinan")
            : env.Trim();
        return new DataPaths(root);
    }

    public void EnsureDirectories()
    {
        Directory.CreateDirectory(DataDir);
        Directory.CreateDirectory(AttachmentsDir);
        Directory.CreateDirectory(AvatarsDir);
        Directory.CreateDirectory(LogsDir);
        Directory.CreateDirectory(ArchiveDir);
    }
}

/// <summary>
/// SQLite 主库入口：建目录、执行 shared/db/schema.sql（嵌入资源）、写 schema_version、首启种子。
/// 连接采用短连接 + WAL；业务仓储每次自行 Open，不做跨线程共享连接。
/// </summary>
public sealed class Database
{
    /// <summary>
    /// 2：devices 增加 platform/user_id，新增 sync_receipts（上行幂等回执）。
    /// 3：users 增加 avatar（头像文件名），comments 增加 author_name（作者昵称原文）。
    /// 4：issues 增加 start_at / end_at（问题级实际开始/结束时间，UTC ISO，可空）。
    /// 修改 shared/db/schema.sql 时必须同步升这里并补迁移。
    /// </summary>
    public const int SchemaVersion = 4;

    private readonly string _connectionString;

    public DataPaths Paths { get; }

    public Database(DataPaths? paths = null)
    {
        Paths = paths ?? DataPaths.CreateDefault();
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Paths.DbPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,
            Pooling = true
        }.ToString();
    }

    public SqliteConnection Open()
    {
        Paths.EnsureDirectories();
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var pragma = connection.CreateCommand();
        pragma.CommandText = """
            PRAGMA journal_mode=WAL;
            PRAGMA synchronous=NORMAL;
            PRAGMA busy_timeout=5000;
            """;
        pragma.ExecuteNonQuery();
        return connection;
    }

    /// <summary>
    /// 首次启动：建表 + 写元数据 + 种入账号（admin / 开发者后门 dev）。
    /// 演示业务数据不再随启动种入——新库保持全空，由用户在「系统设置 → 数据与备份」
    /// 手动注入（SeedDemoData）。已初始化则只校验版本。
    /// 版本不匹配时抛异常而不是静默改库，避免现场数据被错误结构破坏。
    /// </summary>
    public void Initialize()
    {
        Paths.EnsureDirectories();
        using var connection = Open();
        ExecuteSchema(connection);

        var version = ReadMeta(connection, "schema_version");
        if (version == null)
        {
            // 全新库：ExecuteSchema 已按最新 DDL 建表，直接写当前版本。
            WriteMeta(connection, "schema_version", SchemaVersion.ToString());
        }
        else if (!int.TryParse(version, out var parsed) || parsed > SchemaVersion)
        {
            throw new InvalidOperationException(
                $"数据库结构版本 {version} 高于当前程序支持的 {SchemaVersion}，请升级司南程序。");
        }
        else if (parsed < SchemaVersion)
        {
            // 旧库补列：CREATE TABLE IF NOT EXISTS 不会给已存在的表加列，必须显式 ALTER。
            Migrate(connection, parsed);
            WriteMeta(connection, "schema_version", SchemaVersion.ToString());
        }

        SeedBootstrapper.SeedAccounts(connection);
    }

    /// <summary>
    /// 结构迁移。每一步都幂等（先查 PRAGMA 再补列），
    /// 现场机器断电后重启可以安全重跑，不会因"列已存在"报错。
    /// </summary>
    private static void Migrate(SqliteConnection connection, int from)
    {
        if (from < 2)
        {
            EnsureColumn(connection, "devices", "platform", "TEXT NOT NULL DEFAULT 'android'");
            EnsureColumn(connection, "devices", "user_id", "TEXT NOT NULL DEFAULT ''");
        }
        if (from < 3)
        {
            // 昵称/头像（users.avatar）与评论作者原文（comments.author_name）。
            // 均带默认值：老库整列补齐，不影响已有行。
            EnsureColumn(connection, "users", "avatar", "TEXT NOT NULL DEFAULT ''");
            EnsureColumn(connection, "comments", "author_name", "TEXT NOT NULL DEFAULT ''");
        }
        if (from < 4)
        {
            // 问题级实际开始/结束时间（客户 2026-11-29 提的时间管理需求）。
            // 可空：历史 Excel 导入的问题没有这两个值，不伪造；老库整列补 NULL。
            EnsureColumn(connection, "issues", "start_at", "TEXT");
            EnsureColumn(connection, "issues", "end_at", "TEXT");
        }
    }

    private static void EnsureColumn(SqliteConnection connection, string table,
        string column, string definition)
    {
        using var check = connection.CreateCommand();
        check.CommandText = $"PRAGMA table_info({table})";
        using (var reader = check.ExecuteReader())
        {
            while (reader.Read())
            {
                if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase))
                    return;
            }
        }

        using var alter = connection.CreateCommand();
        alter.CommandText = $"ALTER TABLE {table} ADD COLUMN {column} {definition}";
        alter.ExecuteNonQuery();
    }

    private static void ExecuteSchema(SqliteConnection connection)
    {
        var assembly = typeof(Database).Assembly;
        using var stream = assembly.GetManifestResourceStream("Sinan.Data.Schema.sql")
            ?? throw new InvalidOperationException("缺少嵌入资源 Sinan.Data.Schema.sql");
        using var reader = new StreamReader(stream);
        var sql = reader.ReadToEnd();

        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    public static string? ReadMeta(SqliteConnection connection, string key)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT value FROM app_meta WHERE key=$k";
        command.Parameters.AddWithValue("$k", key);
        return command.ExecuteScalar() as string;
    }

    public static void WriteMeta(SqliteConnection connection, string key, string value)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO app_meta(key, value) VALUES($k, $v)
            ON CONFLICT(key) DO UPDATE SET value=excluded.value
            """;
        command.Parameters.AddWithValue("$k", key);
        command.Parameters.AddWithValue("$v", value);
        command.ExecuteNonQuery();
    }
}
