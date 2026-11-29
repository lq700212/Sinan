using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using Sinan.Core.Models;
using Sinan.Data.Sync;
using Sinan.Tests.Infrastructure;
using Xunit;

namespace Sinan.Tests.Sync;

/// <summary>
/// 局域网同步数据层：配对、上行、冲突、幂等、增量、附件。
/// 协议口径见 shared/api/sync-api.md；这些用例是"手机推得上来、桌面改得回去"的底线。
/// </summary>
public class SyncRepositoryTests
{
    private static DeviceInfo PairDevice(TempDb db, string name = "测试手机")
    {
        var code = db.Sync.CreatePairCode();
        var outcome = db.Sync.Pair(code.Code, name, "Pixel 7", "android", "engineer");
        Assert.True(outcome.Ok, outcome.Message);

        var device = db.Sync.Authenticate(outcome.Token);
        Assert.NotNull(device);
        return device!;
    }

    private static SyncOperation CreateOp(long clientOpId = 1, string entityId = "local-1") => new()
    {
        ClientOpId = clientOpId,
        Entity = "issue",
        EntityId = entityId,
        Op = "create",
        BaseVersion = 0,
        Payload = JsonSerializer.SerializeToElement(new
        {
            seq_no = "L001",
            machine_code = "P7391101",
            title = "手机新建：夹爪等待超时",
            solution = "调整气缸节流阀",
            status = "装配中",
            stage_code = "assembly",
            owner_text = "张工",
            due_raw = "11.28",
            state = "in_progress"
        })
    };

    [Fact]
    public void 配对码_生成后可换设备令牌_同码只能用一次()
    {
        using var db = new TempDb();
        var code = db.Sync.CreatePairCode();

        Assert.Equal(6, code.Code.Length);
        Assert.All(code.Code, c => Assert.InRange(c, '0', '9'));

        var first = db.Sync.Pair(code.Code, "现场手机", "Pixel 7", "android", "engineer");
        Assert.True(first.Ok, first.Message);
        Assert.False(string.IsNullOrWhiteSpace(first.Token));
        Assert.NotNull(db.Sync.Authenticate(first.Token));

        var again = db.Sync.Pair(code.Code, "第二台", "Mi 14", "android", "engineer");
        Assert.False(again.Ok);
        Assert.Equal("pair_code_invalid", again.Error);

        var wrong = db.Sync.Pair("000000", "第三台", "", "android", "");
        Assert.False(wrong.Ok);
    }

    [Fact]
    public void 手机新建问题_落主库并重编序号()
    {
        using var db = new TempDb();
        var device = PairDevice(db);

        var results = db.Sync.ApplyOperations(device, new[] { CreateOp() });

        Assert.Single(results);
        Assert.Equal("applied", results[0].Status);
        Assert.Equal("local-1", results[0].ServerId);

        var issue = db.Issues.Get("local-1");
        Assert.NotNull(issue);
        Assert.Equal("手机新建：夹爪等待超时", issue!.Title);
        Assert.Equal("P7391101", issue.MachineCode);
        Assert.Equal("张工", issue.AssemblyStage!.OwnerText);
        Assert.Equal("11.28", issue.AssemblyStage.DueRaw);
        Assert.Equal(3, issue.SeqNo.Length);
        Assert.NotEqual("L001", issue.SeqNo);
    }

    [Fact]
    public void 同一clientOpId重发_返回duplicate且不重复写()
    {
        using var db = new TempDb();
        var device = PairDevice(db);
        var op = CreateOp();

        var first = db.Sync.ApplyOperations(device, new[] { op });
        var second = db.Sync.ApplyOperations(device, new[] { op });

        Assert.Equal("applied", first[0].Status);
        Assert.Equal("duplicate", second[0].Status);
        Assert.Equal(37, db.Issues.All().Count);
    }

    [Fact]
    public void 阶段推进_版本一致写入_版本落后返回冲突()
    {
        using var db = new TempDb();
        var device = PairDevice(db);
        db.Sync.ApplyOperations(device, new[] { CreateOp() });

        var stageOp = new SyncOperation
        {
            ClientOpId = 2,
            Entity = "issue_stage",
            EntityId = "local-1:assembly",
            Op = "upsert",
            BaseVersion = 1,
            Payload = JsonSerializer.SerializeToElement(new
            {
                owner_text = "李工",
                due_raw = "11.30",
                state = "done",
                actual_date = "11-26",
                remark = "现场已复测"
            })
        };

        var applied = db.Sync.ApplyOperations(device, new[] { stageOp });
        Assert.Equal("applied", applied[0].Status);

        var issue = db.Issues.Get("local-1")!;
        Assert.Equal("李工", issue.AssemblyStage!.OwnerText);
        Assert.Equal(StageState.Done, issue.AssemblyStage.State);

        // 手机没拉到最新版本，仍用 baseVersion=1 重发 → 必须冲突并带回桌面当前值。
        var stale = stageOp with { ClientOpId = 3, BaseVersion = 1 };
        var conflict = db.Sync.ApplyOperations(device, new[] { stale });

        Assert.Equal("conflict", conflict[0].Status);
        Assert.NotNull(conflict[0].ServerPayload);
        Assert.Equal("李工", conflict[0].ServerPayload!.Value
            .GetProperty("ownerText").GetString());
    }

    [Fact]
    public void 状态操作_与桌面推导一致时视为已应用_落后版本才冲突()
    {
        using var db = new TempDb();
        var device = PairDevice(db);
        db.Sync.ApplyOperations(device, new[] { CreateOp() });

        // 手机 saveStage 会顺带入队状态；桌面 SaveStage 已推导出同一状态，不能判冲突。
        var same = new SyncOperation
        {
            ClientOpId = 2,
            Entity = "issue",
            EntityId = "local-1",
            Op = "status",
            BaseVersion = 1,
            Payload = JsonSerializer.SerializeToElement(new { status = "装配中" })
        };
        Assert.Equal("applied", db.Sync.ApplyOperations(device, new[] { same })[0].Status);

        var change = same with
        {
            ClientOpId = 3,
            Payload = JsonSerializer.SerializeToElement(new { status = "设计中" })
        };
        Assert.Equal("applied", db.Sync.ApplyOperations(device, new[] { change })[0].Status);

        // 换一个与当前不同的状态、但 baseVersion 已落后 → 必须冲突并带回桌面当前值。
        var stale = change with
        {
            ClientOpId = 4,
            BaseVersion = 1,
            Payload = JsonSerializer.SerializeToElement(new { status = "备料中" })
        };
        var result = db.Sync.ApplyOperations(device, new[] { stale })[0];
        Assert.Equal("conflict", result.Status);
        Assert.Equal("设计中", result.ServerPayload!.Value.GetProperty("status").GetString());
    }

    [Fact]
    public void 增量拉取_按游标返回_再拉为空()
    {
        using var db = new TempDb();
        var device = PairDevice(db);
        db.Sync.ApplyOperations(device, new[] { CreateOp() });

        var first = db.Sync.Pull(device.Id, 0, 200);
        Assert.True(first.Changes.Count >= 1);
        Assert.True(first.Cursor > 0);

        var change = first.Changes.First(c => c.EntityId == "local-1");
        Assert.Equal("issue", change.Entity);
        Assert.Equal("手机新建：夹爪等待超时",
            change.Payload.GetProperty("title").GetString());

        var second = db.Sync.Pull(device.Id, first.Cursor, 200);
        Assert.Empty(second.Changes);
        Assert.Equal(first.Cursor, second.Cursor);
    }

    [Fact]
    public void 附件上传_落盘幂等_校验sha()
    {
        using var db = new TempDb();
        var device = PairDevice(db);
        db.Sync.ApplyOperations(device, new[] { CreateOp() });

        var bytes = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4 };
        var sha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

        var first = db.Sync.SaveAttachment(device, "local-1", "att-1", "IMG_0001.jpg", bytes, sha);
        Assert.True(first.Ok, first.Message);
        Assert.True(File.Exists(db.Attachments.AbsolutePath(first.StoredPath)));

        var again = db.Sync.SaveAttachment(device, "local-1", "att-1", "IMG_0001.jpg", bytes, sha);
        Assert.True(again.Ok);
        Assert.Equal(first.StoredPath, again.StoredPath);

        var bad = db.Sync.SaveAttachment(device, "local-1", "att-2", "IMG_0002.jpg", bytes,
            "deadbeef");
        Assert.False(bad.Ok);
        Assert.Equal("sha256_mismatch", bad.Error);
    }

    [Fact]
    public void 移除设备后_旧令牌立即失效()
    {
        using var db = new TempDb();
        var code = db.Sync.CreatePairCode();
        var outcome = db.Sync.Pair(code.Code, "现场手机", "Pixel 7", "android", "engineer");
        var device = db.Sync.Authenticate(outcome.Token)!;

        Assert.True(db.Sync.RemoveDevice(device.Id));
        Assert.Null(db.Sync.Authenticate(outcome.Token));
    }

    [Fact]
    public void 多项目下_手机新建问题按项目独立编号()
    {
        using var db = new TempDb();
        var device = PairDevice(db);
        var project = db.Projects.CreateProject(
            "P7392", "P7392 安装调试问题闭环", "", db.Engineer);

        static SyncOperation Op(long clientOpId, string entityId, string projectId,
            string machineCode) => new()
        {
            ClientOpId = clientOpId,
            Entity = "issue",
            EntityId = entityId,
            Op = "create",
            BaseVersion = 0,
            Payload = JsonSerializer.SerializeToElement(new
            {
                project_id = projectId,
                seq_no = "L001",
                machine_code = machineCode,
                title = "手机新建：多项目编号",
                solution = "",
                status = "装配中",
                stage_code = "assembly",
                owner_text = "张工",
                due_raw = "11.28",
                state = "in_progress"
            })
        };

        // P7392 是空项目：手机在它下面新建的第一条必须从 001 开始，
        // 不能继承 P7391 种子已经用到的 040。
        var first = db.Sync.ApplyOperations(device, new[]
        {
            Op(1, "local-p7392-1", project.Id, "P7392101")
        });
        Assert.Equal("applied", first[0].Status);

        var issue = db.Issues.Get("local-p7392-1")!;
        Assert.Equal(project.Id, issue.ProjectId);
        Assert.Equal("P7392-01", issue.SubprojectCode);
        Assert.Equal("001", issue.SeqNo);

        var second = db.Sync.ApplyOperations(device, new[]
        {
            Op(2, "local-p7392-2", project.Id, "P7392201")
        });
        Assert.Equal("applied", second[0].Status);
        Assert.Equal("002", db.Issues.Get("local-p7392-2")!.SeqNo);

        // P7391 的编号不受 P7392 影响：仍按 P7391 自己的最大序号递增。
        var p7391Max = db.Issues.All()
            .Where(i => i.ProjectId == "PRJ-P7391")
            .Select(i => int.TryParse(i.SeqNo, out var n) ? n : 0)
            .DefaultIfEmpty(0).Max();
        var p7391 = db.Sync.ApplyOperations(device, new[]
        {
            Op(3, "local-p7391-1", "PRJ-P7391", "P7391101")
        });
        Assert.Equal("applied", p7391[0].Status);
        Assert.Equal((p7391Max + 1).ToString("D3"),
            db.Issues.Get("local-p7391-1")!.SeqNo);
    }

    [Fact]
    public void 配对码_生成新码作废全部旧码_绕过UI也只留一个可用码()
    {
        using var db = new TempDb();
        var first = db.Sync.CreatePairCode();

        // 生成第二个码后，第一个码必须立刻失效——CreatePairCode 的注释与
        // PairingSession 都依赖这个语义（"同一时刻只有一个可用码"），
        // 否则泄露出去的旧码在 10 分钟内仍是可配对入口。
        var second = db.Sync.CreatePairCode();

        var reuse = db.Sync.Pair(first.Code, "旧码手机", "", "android", "engineer");
        Assert.False(reuse.Ok);
        Assert.Equal("pair_code_invalid", reuse.Error);

        var fresh = db.Sync.Pair(second.Code, "新码手机", "", "android", "engineer");
        Assert.True(fresh.Ok, fresh.Message);
    }

    [Fact]
    public void 桌面添加评论_写change_log并递增版本_手机端后续修改不再误报冲突()
    {
        using var db = new TempDb();
        var device = PairDevice(db);
        var issue = db.Issues.All().First(i => i.Status != "已关闭");
        var before = db.Issues.Get(issue.Id)!.Version;

        // 桌面详情页添加评论：TouchIssue 会递增 version，必须同步写 change_log——
        // 否则手机端拉不到这次变更，版本号永远落后一条，
        // 之后它对这个问题的每次修改都带着旧 baseVersion 上行，全部误报冲突。
        db.Issues.AddComment(issue.Id, "办公室补充：优先排备料", db.Engineer);

        var after = db.Issues.Get(issue.Id)!;
        Assert.Equal(before + 1, after.Version);
        Assert.Single(after.Comments);

        var pull = db.Sync.Pull(device.Id, 0, 500);
        Assert.Contains(pull.Changes,
            c => c.Entity == "issue" && c.EntityId == issue.Id);
    }

    [Fact]
    public void 手机评论_带baseVersion落后也照常落库_现场时间透传到主库()
    {
        using var db = new TempDb();
        var device = PairDevice(db);
        var issue = db.Issues.All().First(i => i.Status != "已关闭");

        // 桌面先改一次（version 递增），制造"手机评论携带旧 baseVersion"的场景：
        // 评论是追加型操作，ApplyComment 不判乐观锁，桌面怎么改都不该拦评论。
        var stage = db.Issues.Get(issue.Id)!.AssemblyStage!;
        db.Issues.SaveStage(issue.Id, new StageDraft
        {
            Code = stage.Code,
            OwnerText = "李工",
            DueRaw = stage.DueRaw,
            State = stage.State,
            Version = stage.Version
        }, db.Engineer);

        var commentOp = new SyncOperation
        {
            ClientOpId = 9,
            Entity = "issue",
            EntityId = issue.Id,
            Op = "comment",
            BaseVersion = 1, // 故意落后
            Payload = JsonSerializer.SerializeToElement(new
            {
                author = "张工",
                body = "现场已临时处理，备件明天到",
                created_at = "2026-11-29T08:30:00.000"
            })
        };
        var results = db.Sync.ApplyOperations(device, new[] { commentOp });
        Assert.Equal("applied", results[0].Status);

        var stored = db.Issues.Get(issue.Id)!.Comments.Single();
        Assert.Equal("张工", stored.UserName);
        Assert.Equal("现场已临时处理，备件明天到", stored.Content);
        // created_at 透传：桌面沿用现场时间落库，手机端下行评论才能按指纹对上，
        // 不会因为服务器补了 UTC 时间把同一条评论显示成两条。
        Assert.Equal("2026-11-29T08:30:00.000", stored.CreatedAt);
    }

    [Fact]
    public void 附件_同ID换问题上传_按归属不一致拒绝()
    {
        using var db = new TempDb();
        var device = PairDevice(db);
        var issueA = db.Issues.All().First(i => i.Status != "已关闭").Id;
        var issueB = db.Issues.All().First(i => i.Id != issueA).Id;
        var bytes = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x01, 0x02 };

        var first = db.Sync.SaveAttachment(device, issueA, "att-same-1",
            "photo.jpg", bytes, null);
        Assert.True(first.Ok, first.Message);

        // 同一 attachmentId 换一个 issueId 重传：正常重试是与同一 issue 幂等，
        // 换了归属说明 ID 被误用，必须拒绝而不是把 A 的照片算到 B 头上。
        var second = db.Sync.SaveAttachment(device, issueB, "att-same-1",
            "photo.jpg", bytes, null);
        Assert.False(second.Ok);
        Assert.Equal("bad_request", second.Error);

        // 同一归属的重传仍幂等返回第一次结果。
        var retry = db.Sync.SaveAttachment(device, issueA, "att-same-1",
            "photo.jpg", bytes, null);
        Assert.True(retry.Ok);
    }
}
