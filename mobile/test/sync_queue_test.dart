import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:sinan_mobile/data/issue_repository.dart';
import 'package:sinan_mobile/data/local_db.dart';
import 'package:sqflite_common_ffi/sqflite_ffi.dart';

/// 同步队列与冲突表的 DB 层回归（纯 Dart + sqflite_common_ffi 真 SQLite）。
///
/// 这些逻辑是"冲突必须人工选择、现场记录绝不静默丢"红线的最后一道闸，
/// 坑都在 SQL 口径上（哪些 op 该结算、哪类冲突行能互相顶替），
/// 不上真库测不出：mock 掉 sqflite 等于没测。
void main() {
  setUpAll(() {
    sqfliteFfiInit();
    databaseFactory = databaseFactoryFfi;
  });

  late Directory tmp;
  late IssueRepository repo;

  setUp(() async {
    tmp = await Directory.systemTemp.createTemp('sinan-queue-test');
    await LocalDb.instance.resetForTest(tmp.path);
    repo = IssueRepository(LocalDb.instance);
  });

  tearDown(() async {
    await LocalDb.instance.resetForTest(tmp.path);
    try {
      await tmp.delete(recursive: true);
    } catch (_) {}
  });

  /// 直接往 outbox 插一条待传操作（create/status/comment/照片按场景拼）。
  Future<void> enqueue({
    required String entity,
    required String entityId,
    required String op,
    Map<String, dynamic> payload = const {},
    int baseVersion = 0,
  }) async {
    final db = await LocalDb.instance.database;
    await db.insert('outbox', {
      'entity': entity,
      'entity_id': entityId,
      'op': op,
      'payload': payload.toString(),
      'base_version': baseVersion,
      'created_at': '2026-11-29T08:00:00.000',
    });
  }

  Future<int> pendingCount() => repo.pendingOutbox();

  test('保留桌面结算阶段与状态_评论照片必须留在队列', () async {
    final db = await LocalDb.instance.database;
    const issueId = 'local-keep-desktop';
    await enqueue(
        entity: 'issue', entityId: issueId, op: 'create', payload: {'title': 'x'});
    await enqueue(
        entity: 'issue_stage',
        entityId: '$issueId:plan',
        op: 'upsert',
        payload: {'owner_text': '张工'},
        baseVersion: 2);
    await enqueue(
        entity: 'issue',
        entityId: issueId,
        op: 'status',
        payload: {'status': '装配中'},
        baseVersion: 3);
    await enqueue(
        entity: 'issue',
        entityId: issueId,
        op: 'comment',
        payload: {'author': '张工', 'body': '现场评论'});
    await enqueue(
        entity: 'attachment',
        entityId: 'att-1',
        op: 'upload',
        payload: {'issue_id': issueId, 'stored_path': 'a.jpg'});

    final settled = await repo.settleOutboxFor(issueId);

    // 结算的是会撞乐观锁的业务修改（create + stage + status）；
    // 评论是追加型、照片是事实记录，保留桌面后照传，静默结算等于丢现场记录。
    expect(settled, 3);
    expect(await pendingCount(), 2);
    final rows =
        await db.query('outbox', where: 'synced_at IS NULL', orderBy: 'id ASC');
    expect(rows[0]['op'], 'comment');
    expect(rows[1]['entity'], 'attachment');
  });

  test('hasPendingFor只认会撞乐观锁的操作_评论照片不触发pull冲突', () async {
    const issueId = 'local-pending-scope';
    await enqueue(
        entity: 'issue', entityId: issueId, op: 'comment', payload: {'body': 'x'});
    await enqueue(
        entity: 'attachment',
        entityId: 'att-2',
        op: 'upload',
        payload: {'issue_id': issueId, 'stored_path': 'a.jpg'});
    // 照片上传失败 / 评论待传时桌面来了新快照：不应误报冲突，
    // 否则现场为一张没传上去的照片被迫处理一个不存在的冲突。
    expect(await repo.hasPendingFor(issueId), false);

    await enqueue(
        entity: 'issue_stage',
        entityId: '$issueId:plan',
        op: 'upsert',
        payload: {},
        baseVersion: 1);
    expect(await repo.hasPendingFor(issueId), true);

    await repo.settleOutboxFor(issueId);
    await enqueue(
        entity: 'issue',
        entityId: issueId,
        op: 'status',
        payload: {'status': '装配中'},
        baseVersion: 1);
    expect(await repo.hasPendingFor(issueId), true);

    await repo.settleOutboxFor(issueId);
    expect(await repo.hasPendingFor(issueId), false);
  });

  test('hasPendingFor按问题隔离_其他问题的待传不影响本问题下行', () async {
    await enqueue(
        entity: 'issue_stage',
        entityId: 'other-issue:plan',
        op: 'upsert',
        payload: {},
        baseVersion: 1);
    expect(await repo.hasPendingFor('local-other-scope'), false);
    expect(await repo.hasPendingFor('other-issue'), true);
  });

  test('pull冲突不顶掉未处理的push冲突行_保留手机的重发载体不能丢', () async {
    // push 型：本机状态修改撞了桌面版本，等人工选择。
    await repo.addConflict(
      entity: 'issue',
      entityId: 'local-c-race',
      op: 'status',
      payload: '{"status":"装配中"}',
      serverVersion: 5,
      serverPayload: '{}',
      message: '桌面端也修改了这条记录',
    );
    // pull 型：同一问题桌面又改了，本机还有待传操作。
    await repo.addConflict(
      entity: 'issue',
      entityId: 'local-c-race',
      op: 'pull',
      payload: '{}',
      serverVersion: 6,
      serverPayload: '{"id":"local-c-race","version":6}',
      message: '桌面端更新了这条问题',
    );

    final conflicts = await repo.listConflicts();
    // 两条都在：pull 行把 push 行顶掉的话，保留手机要重发的 payload 就没了，
    // 那次本机修改再也没有上传机会。
    final ops = conflicts.map((c) => c.op).toSet();
    expect(ops.contains('status'), true);
    expect(ops.contains('pull'), true);

    // 同类型刷新仍生效：pull 冲突第二次插入只留最新快照。
    await repo.addConflict(
      entity: 'issue',
      entityId: 'local-c-race',
      op: 'pull',
      payload: '{}',
      serverVersion: 7,
      serverPayload: '{"id":"local-c-race","version":7}',
      message: '桌面端再次更新',
    );
    final pullRows =
        await repo.listConflicts().then((l) => l.where((c) => c.op == 'pull').toList());
    expect(pullRows.length, 1);
    expect(pullRows.single.serverVersion, 7);
  });

  test('保留手机提升业务操作base_version_评论照片不动', () async {
    final db = await LocalDb.instance.database;
    const issueId = 'local-bump';
    await enqueue(
        entity: 'issue_stage',
        entityId: '$issueId:plan',
        op: 'upsert',
        payload: {},
        baseVersion: 1);
    await enqueue(
        entity: 'issue_stage',
        entityId: '$issueId:design',
        op: 'upsert',
        payload: {},
        baseVersion: 1);
    await enqueue(
        entity: 'issue',
        entityId: issueId,
        op: 'status',
        payload: {'status': '装配中'},
        baseVersion: 2);
    await enqueue(
        entity: 'issue',
        entityId: issueId,
        op: 'comment',
        payload: {'body': 'x'},
        baseVersion: 0);
    await enqueue(
        entity: 'attachment',
        entityId: 'att-3',
        op: 'upload',
        payload: {'issue_id': issueId, 'stored_path': 'a.jpg'},
        baseVersion: 0);

    final bumped = await repo.bumpOutboxBaseVersions(issueId, {
      'version': 6,
      'stages': [
        {'code': 'plan', 'version': 4},
        {'code': 'design', 'version': 1},
      ],
    });

    // plan→4、design→1、status→6；评论与照片不参与乐观锁，base_version 原样。
    expect(bumped, 3);
    final rows =
        await db.query('outbox', where: 'synced_at IS NULL', orderBy: 'id ASC');
    expect(rows[0]['base_version'], 4);
    expect(rows[1]['base_version'], 1);
    expect(rows[2]['base_version'], 6);
    expect(rows[3]['base_version'], 0);
    expect(rows[4]['base_version'], 0);
  });

  test('桌面评论下行落库_本机同一条按指纹去重不显示两遍', () async {
    final db = await LocalDb.instance.database;
    const issueId = 'local-comment-merge';
    await db.insert('issues', {
      'id': issueId,
      'seq_no': 'L001',
      'machine_code': 'P7391101',
      'project_id': LocalDb.demoProjectId,
      'title': '评论合并',
      'status': '装配中',
      'version': 2,
      'updated_at': '2026-11-29T08:00:00.000',
    });
    // 本机现场评论：已推到桌面（桌面沿用现场时间落库）。
    await db.insert('comments', {
      'issue_id': issueId,
      'author': '张工',
      'body': '现场已临时处理',
      'created_at': '2026-11-29T08:30:00.000',
    });

    // 桌面快照回推：本机那条 + 桌面新加的一条（桌面时间）。
    await repo.applyServerIssue({
      'id': issueId,
      'machineCode': 'P7391101',
      'projectCode': 'P7391',
      'projectId': LocalDb.demoProjectId,
      'title': '评论合并',
      'status': '装配中',
      'version': 2,
      'stages': <dynamic>[],
      'comments': [
        {
          'userName': '张工',
          'content': '现场已临时处理',
          'createdAt': '2026-11-29T08:30:00.000',
        },
        {
          'userName': '系统管理员',
          'content': '办公室已安排备料',
          'createdAt': '2026-11-29T09:00:00.000',
        },
      ],
    });

    final comments = await repo.comments(issueId);
    expect(comments.length, 2);
    final authors = comments.map((c) => c.author).toSet();
    expect(authors.contains('张工'), true);
    expect(authors.contains('系统管理员'), true);
  });

  test('桌面快照下行覆盖问题正文_本机未传评论保留不被顶掉', () async {
    final db = await LocalDb.instance.database;
    const issueId = 'local-comment-keep';
    await db.insert('issues', {
      'id': issueId,
      'seq_no': 'L001',
      'machine_code': 'P7391101',
      'project_id': LocalDb.demoProjectId,
      'title': '旧标题',
      'status': '装配中',
      'version': 1,
      'updated_at': '2026-11-29T07:00:00.000',
    });
    // 本机离线写的评论，还没传上去。
    await db.insert('comments', {
      'issue_id': issueId,
      'author': '张工',
      'body': '离线写的评论',
      'created_at': '2026-11-29T07:30:00.000',
    });

    // 桌面改了标题（快照里没有这条离线评论）。
    await repo.applyServerIssue({
      'id': issueId,
      'machineCode': 'P7391101',
      'projectCode': 'P7391',
      'projectId': LocalDb.demoProjectId,
      'title': '桌面新标题',
      'status': '装配中',
      'version': 2,
      'stages': <dynamic>[],
      'comments': <dynamic>[],
    });

    // 标题跟桌面走，评论是追加型事实记录：离线写的绝不能被快照清掉，
    // 下次同步照传（settleOutboxFor / hasPendingFor 的口径已为它让路）。
    final issue = await repo.byId(issueId);
    expect(issue!.title, '桌面新标题');
    final comments = await repo.comments(issueId);
    expect(comments.length, 1);
    expect(comments.single.body, '离线写的评论');
  });
}
