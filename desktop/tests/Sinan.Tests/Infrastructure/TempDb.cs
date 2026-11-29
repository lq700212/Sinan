using System.IO;
using Microsoft.Data.Sqlite;
using Sinan.App.Services;
using Sinan.Core.Models;
using Sinan.Data;
using Sinan.Data.Excel;
using Sinan.Data.Repositories;
using Sinan.Data.Sync;

namespace Sinan.Tests.Infrastructure;

/// <summary>
/// 每个测试一个独立临时库：真实执行 shared/db/schema.sql + 内置账号 + 演示数据，
/// 不用内存 SQLite（SharedCache 与 WAL 行为不同，容易测出假绿）。
/// 测完删目录；SQLite 连接池必须先清，否则 Windows 上文件被占用删不掉。
/// </summary>
public sealed class TempDb : IDisposable
{
    public DataPaths Paths { get; }
    public Database Db { get; }
    public UserRepository Users { get; }
    public IssueRepository Issues { get; }
    public ProjectRepository Projects { get; }
    /// <summary>当前项目上下文：界面层与同步都从这里取 ProjectId（测试与真实启动同源）。</summary>
    public ProjectContext Context { get; }
    public AttachmentRepository Attachments { get; }
    public ExcelImportService Import { get; }
    public ExcelExportService Export { get; }
    public SyncRepository Sync { get; }

    /// <summary>
    /// 默认种入演示业务数据（与真实 App 的手动注入同一条链路），绝大多数统计/导出/同步
    /// 测试都依赖 36 条种子；账号体系与空库行为用 <paramref name="seedDemo"/>=false 单测。
    /// </summary>
    public TempDb(bool seedDemo = true)
    {
        Paths = new DataPaths(Path.Combine(
            Path.GetTempPath(), "sinan-tests", Guid.NewGuid().ToString("N")));
        Db = new Database(Paths);
        Db.Initialize();

        Users = new UserRepository(Db);
        Issues = new IssueRepository(Db);
        Projects = new ProjectRepository(Db, Issues);
        Context = new ProjectContext(Db, Projects);
        Context.Load();
        Attachments = new AttachmentRepository(Db);
        Import = new ExcelImportService(Db, Issues, Projects);
        Export = new ExcelExportService(Db, Issues, Projects, Attachments);
        Sync = new SyncRepository(Db, Issues, Projects, Users);

        if (seedDemo)
        {
            using var connection = Db.Open();
            SeedBootstrapper.SeedDemoData(connection);
            // 演示附件不默认种：带附件的 Excel 导出会打包成 zip（ExcelExportService 按附件计数分流），
            // 需要"12 张 / 6 条"照片口径的测试各自显式调 Attachments.EnsureDemoAttachments()。
        }
    }

    /// <summary>种子管理员（admin / 123456）；每次取新实例，避免测试共享可变对象。</summary>
    public User Admin => Users.Authenticate("admin", "123456")
        ?? throw new InvalidOperationException("种子管理员登录失败");

    /// <summary>
    /// 开发者后门账号（dev / dev123，最高权限）。engineer 演示账号已由 dev 替代并停用，
    /// 此前各测试用它做操作人，统一换成 dev。
    /// </summary>
    public User DevUser => Users.Authenticate("dev", "dev123")
        ?? throw new InvalidOperationException("开发者账号登录失败");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            if (Directory.Exists(Paths.Root)) Directory.Delete(Paths.Root, recursive: true);
        }
        catch
        {
            // 临时目录清理失败不影响测试结论；系统临时目录会被回收。
        }
    }
}
