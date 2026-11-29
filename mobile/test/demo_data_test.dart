import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'package:sinan_mobile/data/issue_repository.dart';
import 'package:sinan_mobile/data/local_db.dart';
import 'package:sinan_mobile/data/user_repository.dart';
import 'package:sinan_mobile/state/app_state.dart';
import 'package:sqflite_common_ffi/sqflite_ffi.dart';

/// 演示数据热更回归：注入 → 关闭 → 再注入，全程不重启、不改库结构。
/// 用真库（sqflite_common_ffi）+ 真 seed 资源，覆盖设置页按钮背后的完整链路。
void main() {
  setUpAll(() {
    TestWidgetsFlutterBinding.ensureInitialized();
    sqfliteFfiInit();
    databaseFactory = databaseFactoryFfi;
  });

  group('演示数据热更（注入 → 关闭 → 再注入）', () {
    late Directory tempDir;
    late LocalDb db;

    setUp(() async {
      tempDir = await Directory.systemTemp.createTemp('sinan-demo-test');
      db = LocalDb.instance;
      await db.resetForTest(tempDir.path);
      SharedPreferences.setMockInitialValues({});
    });

    tearDown(() async {
      await db.resetForTest(tempDir.path);
      try {
        await tempDir.delete(recursive: true);
      } catch (_) {
        // Windows 上偶发占用，留给系统临时目录回收。
      }
    });

    AppState newState() =>
        AppState(IssueRepository(db), users: UserRepository(db));

    test('数据层：注入标记 seed 批次，清除只删演示数据，可再次注入', () async {
      final injected = await db.seedDemoData();
      expect(injected, greaterThan(0), reason: '空库应能注入 36 条');
      expect(await db.hasDemoData(), isTrue);

      final cleared = await db.clearDemoData();
      expect(cleared, injected);
      expect(await db.hasDemoData(), isFalse);

      final database = await db.database;
      // 阶段/评论/附件记录一并清干净，不留孤儿行。
      for (final table in ['issue_stages', 'comments', 'attachments']) {
        final row =
            (await database.rawQuery('SELECT COUNT(*) AS c FROM $table')).first;
        expect(row['c'], 0, reason: '$table 应清空');
      }

      // 关闭后再点「注入演示数据」必须能恢复（热更闭环）。
      expect(await db.seedDemoData(), injected);
      expect(await db.hasDemoData(), isTrue);
    });

    test('数据层：已有现场问题时也可追加演示数据（mock 不依赖库状态）', () async {
      final database = await db.database;
      await db.seedDemoData();
      await db.clearDemoData();

      // 模拟一条现场问题（非 seed）：旧实现见 issues 非空就拒绝注入。
      await database.insert('issues', {
        'id': 'ISS-REAL-1',
        'seq_no': '001',
        'machine_code': 'P7391101',
        'subproject_code': 'P7391-01',
        'project_id': LocalDb.demoProjectId,
        'title': '现场新增问题',
        'solution': '',
        'status': '待分派',
        'completion_text': '',
        'source_batch_id': 'excel',
        'version': 1,
        'updated_at': '2026-01-01T00:00:00Z',
      });

      final injected = await db.seedDemoData();
      expect(injected, 36, reason: '库里已有现场问题也应能追加 36 条演示数据');

      final rows = await database.query('issues');
      expect(rows.length, 37);
      expect(rows.where((r) => r['source_batch_id'] == 'seed').length, 36);
    });

    test('状态层：注入/关闭后立即 refresh，页面数字不用重启就更新', () async {
      final state = newState();
      await state.init();
      expect(state.issues, isEmpty);
      expect(state.hasDemoData, isFalse);

      final injected = await state.injectDemoData();
      expect(injected, greaterThan(0));
      expect(state.hasDemoData, isTrue);
      expect(state.issues.length, injected, reason: '注入后列表立即有数据');
      expect(state.stats?.total ?? 0, injected, reason: '统计同步刷新');

      final cleared = await state.clearDemoData();
      expect(cleared, injected);
      expect(state.hasDemoData, isFalse);
      expect(state.issues, isEmpty, reason: '关闭后列表立即回到空台账');
      expect(state.stats?.total ?? 0, 0);
    });
  });
}
