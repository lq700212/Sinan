import 'dart:convert';

import 'package:flutter/foundation.dart' show visibleForTesting;
import 'package:flutter/services.dart' show rootBundle;
import 'package:path/path.dart' as p;
import 'package:path_provider/path_provider.dart';
import 'package:sqflite/sqflite.dart';

import '../models/issue.dart';
import '../models/rules.dart';
import 'password_hasher.dart';

/// 移动端本地 SQLite（离线副本）。
///
/// 口径与桌面端 `shared/db/schema.sql` 对齐，但只保留现场记录需要的字段；
/// 写操作同时落 `outbox`，联网后按队列补传（MVP 先记账，同步服务随后接）。
class LocalDb {
  LocalDb._();

  static final LocalDb instance = LocalDb._();

  /// 首启演示总项目：与桌面端 SeedBootstrapper 的 id/code/名称保持一致，
  /// 这样手机端先离线产生的问题，同步到桌面后仍落在同一个总项目里。
  static const demoProjectId = 'PRJ-P7391';
  static const demoProjectCode = 'P7391';

  /// 内置账号（与桌面端 SeedBootstrapper.SeedAccounts 同源）：
  /// admin 是内置管理员；dev 是开发者后门（最高权限，不对用户宣传）。
  /// 昵称未改时默认分别是"管理员"/"开发者"，头像为空（显示首字占位圆）。
  static const _builtInUsers = [
    (
      id: 'USR-admin',
      no: 'admin',
      name: '管理员',
      role: 'admin',
      password: '123456',
    ),
    (
      id: 'USR-dev',
      no: 'dev',
      name: '开发者',
      role: 'developer',
      password: 'dev123',
    ),
  ];

  /// 纯 Dart 测试注入点（sqflite_common_ffi 环境）：非空时 `database` 在该
  /// 目录开库、跳过 assets 种子灌入（测试环境没有 path_provider/rootBundle，
  /// 也不该灌 36 条演示数据）。生产代码永远不赋值，路径仍是应用文档目录。
  @visibleForTesting
  static String? testDirectory;

  Database? _db;

  Future<Database> get database async {
    final existing = _db;
    if (existing != null) return existing;
    final testDir = LocalDb.testDirectory;
    final path = testDir != null
        ? p.join(testDir, 'sinan_mobile_test.db')
        : p.join((await getApplicationDocumentsDirectory()).path,
            'sinan_mobile.db');
    final db = await openDatabase(
      path,
      version: 7,
      onConfigure: (d) => d.execute('PRAGMA foreign_keys = ON'),
      onCreate: _create,
      onUpgrade: _upgrade,
    );
    await _seedUsersIfEmpty(db);
    // 演示业务数据不再随启动灌入（mock 收拢为手动操作）：新库只有内置账号，
    // 台账/项目为空是正常状态；需要演示数据在设置页手动注入。
    _db = db;
    return db;
  }

  /// 手动注入演示数据（设置页「注入演示数据」按钮）：只追加/恢复演示批次，
  /// 不检查库里有没有现场数据（mock 与真实台账互不影响）。返回本次新增条数，
  /// 0 表示演示数据已完整存在。
  Future<int> seedDemoData() async {
    final db = await database;
    final before = Sqflite.firstIntValue(await db.rawQuery(
          "SELECT COUNT(*) FROM issues WHERE source_batch_id = 'seed'",
        )) ??
        0;
    await _seedIfEmpty(db);
    final after = Sqflite.firstIntValue(await db.rawQuery(
          "SELECT COUNT(*) FROM issues WHERE source_batch_id = 'seed'",
        )) ??
        0;
    return after - before;
  }

  /// 本机是否有演示批次数据（设置页按钮状态与"关闭"入口）。
  Future<bool> hasDemoData() async {
    final db = await database;
    final rows = await db.rawQuery(
        "SELECT 1 FROM issues WHERE source_batch_id = 'seed' LIMIT 1");
    return rows.isNotEmpty;
  }

  /// 关闭演示数据（设置页「关闭演示数据」按钮）：物理删除本机种子批次的问题，
  /// 连同阶段、评论、附件记录、待传操作与冲突行；演示数据没有保留价值，
  /// 清完立即回到空台账（本机离线副本，不需要软删除）。
  /// 已配对时若桌面端也关闭了 mock，会通过同步下发 deletedAt，这条路径
  /// 只保证本机点完立刻生效、不用重启。返回删除的问题条数（0 = 本机没有演示数据）。
  Future<int> clearDemoData() async {
    final db = await database;
    final rows = await db
        .query('issues', columns: ['id'], where: "source_batch_id = 'seed'");
    if (rows.isEmpty) return 0;

    final ids = rows.map((r) => r['id'] as String).toList();
    final placeholders = List.filled(ids.length, '?').join(',');
    await db.transaction((txn) async {
      // comments / attachments 在手机端没有外键级联，必须显式删。
      await txn.delete('issue_stages',
          where: 'issue_id IN ($placeholders)', whereArgs: ids);
      await txn.delete('comments',
          where: 'issue_id IN ($placeholders)', whereArgs: ids);
      await txn.delete('attachments',
          where: 'issue_id IN ($placeholders)', whereArgs: ids);
      // 待传队列：问题本身 entity_id = issueId，阶段是 "issueId:stage_code"。
      for (final id in ids) {
        await txn.delete('outbox',
            where: 'entity_id = ? OR entity_id LIKE ?',
            whereArgs: [id, '$id:%']);
        await txn.delete('conflicts',
            where: 'entity_id = ? OR entity_id LIKE ?',
            whereArgs: [id, '$id:%']);
      }
      await txn.delete('issues', where: 'id IN ($placeholders)', whereArgs: ids);
    });
    return ids.length;
  }

  /// 测试里每个用例换独立目录重建库：关旧连接、清缓存，下一个 `database`
  /// 读取时按 [directory] 重新建表，用例之间互不污染。
  @visibleForTesting
  Future<void> resetForTest(String directory) async {
    final old = _db;
    _db = null;
    testDirectory = directory;
    await old?.close();
  }

  Future<String> databasePath() async {
    final dir = await getApplicationDocumentsDirectory();
    return p.join(dir.path, 'sinan_mobile.db');
  }

  Future<void> _create(Database db, int version) async {
    await db.execute('''
      CREATE TABLE issues(
        id TEXT PRIMARY KEY,
        seq_no TEXT NOT NULL,
        machine_code TEXT NOT NULL,
        subproject_code TEXT,
        project_id TEXT NOT NULL DEFAULT '',
        title TEXT NOT NULL,
        solution TEXT NOT NULL DEFAULT '',
        status TEXT NOT NULL,
        completion_text TEXT NOT NULL DEFAULT '',
        start_at TEXT,
        end_at TEXT,
        source_row INTEGER,
        source_batch_id TEXT,
        photo_count INTEGER NOT NULL DEFAULT 0,
        version INTEGER NOT NULL DEFAULT 1,
        updated_at TEXT NOT NULL
      )
    ''');
    await db.execute('''
      CREATE TABLE issue_stages(
        issue_id TEXT NOT NULL,
        stage_code TEXT NOT NULL,
        owner_text TEXT NOT NULL DEFAULT '',
        due_raw TEXT NOT NULL DEFAULT '',
        due_date TEXT,
        state TEXT NOT NULL DEFAULT 'not_started',
        actual_date TEXT NOT NULL DEFAULT '',
        remark TEXT NOT NULL DEFAULT '',
        version INTEGER NOT NULL DEFAULT 1,
        PRIMARY KEY(issue_id, stage_code),
        FOREIGN KEY(issue_id) REFERENCES issues(id) ON DELETE CASCADE
      )
    ''');
    await db.execute('''
      CREATE TABLE comments(
        id INTEGER PRIMARY KEY AUTOINCREMENT,
        issue_id TEXT NOT NULL,
        author TEXT NOT NULL,
        body TEXT NOT NULL,
        created_at TEXT NOT NULL
      )
    ''');
    await db.execute('''
      CREATE TABLE outbox(
        id INTEGER PRIMARY KEY AUTOINCREMENT,
        entity TEXT NOT NULL,
        entity_id TEXT NOT NULL,
        op TEXT NOT NULL,
        payload TEXT NOT NULL,
        base_version INTEGER NOT NULL DEFAULT 0,
        created_at TEXT NOT NULL,
        synced_at TEXT
      )
    ''');
    await db.execute('CREATE INDEX idx_issues_machine ON issues(machine_code)');
    await db.execute('CREATE INDEX idx_outbox_pending ON outbox(synced_at)');
    await _createProjects(db);
    await db.execute(
        'CREATE INDEX IF NOT EXISTS idx_issues_project ON issues(project_id)');
    await _createAttachments(db);
    await _createSyncTables(db);
    await _createUsers(db);
  }

  /// v4 新增：总项目 / 分项目字典。手机端只读（桌面端主库下发），
  /// 但必须本地落表才能在离线时展示项目列表与切换。
  Future<void> _createProjects(Database db) async {
    await db.execute('''
      CREATE TABLE IF NOT EXISTS projects(
        id TEXT PRIMARY KEY,
        code TEXT NOT NULL UNIQUE,
        name TEXT NOT NULL DEFAULT '',
        customer TEXT NOT NULL DEFAULT '',
        status TEXT NOT NULL DEFAULT 'active',
        updated_at TEXT NOT NULL
      )
    ''');
    await db.execute('''
      CREATE TABLE IF NOT EXISTS subprojects(
        id TEXT PRIMARY KEY,
        project_id TEXT NOT NULL,
        code TEXT NOT NULL,
        name TEXT NOT NULL DEFAULT '',
        machine_range TEXT NOT NULL DEFAULT '',
        sort_no INTEGER NOT NULL DEFAULT 0,
        updated_at TEXT NOT NULL
      )
    ''');
    await db.execute(
        'CREATE INDEX IF NOT EXISTS idx_subprojects_project ON subprojects(project_id)');
  }

  /// v2 新增：现场照片附件表（字段对齐共享 schema，去掉桌面端同步专用列）。
  /// 已有安装升级时不能重建库，否则现场记录会丢，只能补表。
  Future<void> _upgrade(Database db, int oldVersion, int newVersion) async {
    if (oldVersion < 2) {
      await _createAttachments(db);
    }
    if (oldVersion < 3) {
      // v3：上行操作补 base_version（桌面端据此判乐观锁），并新增同步元数据与冲突表。
      await db.execute(
          'ALTER TABLE outbox ADD COLUMN base_version INTEGER NOT NULL DEFAULT 0');
      await _createSyncTables(db);
    }
    if (oldVersion < 4) {
      // v4：多总项目。补项目字典表 + 给问题加 project_id。
      // 升级前的数据只可能属于 P7391（多项目是 v4 才引入的），统一归演示项目。
      await _createProjects(db);
      await db.execute(
          "ALTER TABLE issues ADD COLUMN project_id TEXT NOT NULL DEFAULT ''");
      final now = DateTime.now().toIso8601String();
      await _seedDemoProject(db, now);
      await db.rawUpdate(
          'UPDATE issues SET project_id = ? WHERE project_id = ?',
          [demoProjectId, '']);
      await db.execute(
          'CREATE INDEX IF NOT EXISTS idx_issues_project ON issues(project_id)');
    }
    if (oldVersion < 5) {
      // v5：账号体系。users 表本地副本（含 password_hash/头像文件名），
      // 登录改查库校验；内置账号在 _seedUsersIfEmpty 补齐。
      await _createUsers(db);
    }
    if (oldVersion < 6) {
      // v6：问题补来源批次。演示数据统一标 source_batch_id='seed'，
      // 设置页「关闭演示数据」据此精确物理删除，不误伤现场真实台账。
      await db.execute('ALTER TABLE issues ADD COLUMN source_batch_id TEXT');
    }
    if (oldVersion < 7) {
      // v7：时间管理（客户 2026-11-29 需求）。问题级实际开始/结束时间，
      // UTC ISO、可空；历史数据与演示种子没有值，保持 NULL 不伪造。
      await db.execute('ALTER TABLE issues ADD COLUMN start_at TEXT');
      await db.execute('ALTER TABLE issues ADD COLUMN end_at TEXT');
    }
  }

  /// v5 新增：users 本地副本（字段对齐共享 schema，去掉桌面端 dept/phone）。
  /// 登录校验、注册落库、pull users 下发都走这张表。
  Future<void> _createUsers(Database db) async {
    await db.execute('''
      CREATE TABLE IF NOT EXISTS users(
        id TEXT PRIMARY KEY,
        employee_no TEXT NOT NULL UNIQUE,
        name TEXT NOT NULL,
        password_hash TEXT NOT NULL,
        role TEXT NOT NULL DEFAULT 'engineer',
        avatar TEXT NOT NULL DEFAULT '',
        active INTEGER NOT NULL DEFAULT 1,
        updated_at TEXT NOT NULL
      )
    ''');
  }

  /// 内置账号种子（幂等）：admin / 123456、dev / dev123（开发者后门）。
  /// 哈希运行时用 PBKDF2 现算——与桌面端同格式，同密码互验。
  Future<void> _seedUsersIfEmpty(Database db) async {
    final count = Sqflite.firstIntValue(
          await db.rawQuery('SELECT COUNT(*) FROM users'),
        ) ??
        0;
    if (count > 0) return;

    final now = DateTime.now().toIso8601String();
    for (final user in _builtInUsers) {
      await db.insert(
        'users',
        {
          'id': user.id,
          'employee_no': user.no,
          'name': user.name,
          'password_hash': PasswordHasher.hash(user.password),
          'role': user.role,
          'avatar': '',
          'active': 1,
          'updated_at': now,
        },
        conflictAlgorithm: ConflictAlgorithm.ignore,
      );
    }
  }

  /// 首启/升级时补演示总项目与三个分项目。
  /// id / code / 名称 / 机台范围全部与桌面端 SeedBootstrapper 对齐，避免双端各一套。
  Future<void> _seedDemoProject(DatabaseExecutor db, String now) async {
    await db.insert(
      'projects',
      {
        'id': demoProjectId,
        'code': demoProjectCode,
        'name': '$demoProjectCode 安装调试问题闭环',
        'customer': '',
        'status': 'active',
        'updated_at': now,
      },
      conflictAlgorithm: ConflictAlgorithm.ignore,
    );

    const subs = [
      (
        id: 'SUB-P7391-01',
        code: 'P7391-01',
        name: '机台 1xx 段',
        machineRange: 'P7391101 – P7391110',
        sort: 1
      ),
      (
        id: 'SUB-P7391-02',
        code: 'P7391-02',
        name: '机台 2xx 段',
        machineRange: 'P7391201 – P7391208',
        sort: 2
      ),
      (
        id: 'SUB-P7391-03',
        code: 'P7391-03',
        name: '机台 3xx 段',
        machineRange: 'P7391301 – P7391312',
        sort: 3
      ),
    ];
    for (final sub in subs) {
      await db.insert(
        'subprojects',
        {
          'id': sub.id,
          'project_id': demoProjectId,
          'code': sub.code,
          'name': sub.name,
          'machine_range': sub.machineRange,
          'sort_no': sub.sort,
          'updated_at': now,
        },
        conflictAlgorithm: ConflictAlgorithm.ignore,
      );
    }
  }

  /// 同步运行态：服务器地址 / token / 游标存 sync_meta（键值对），
  /// 冲突单独成表，保留桌面当前值供用户"保留桌面"时落地。
  Future<void> _createSyncTables(Database db) async {
    await db.execute('''
      CREATE TABLE IF NOT EXISTS sync_meta(
        key TEXT PRIMARY KEY,
        value TEXT NOT NULL
      )
    ''');
    await db.execute('''
      CREATE TABLE IF NOT EXISTS conflicts(
        id INTEGER PRIMARY KEY AUTOINCREMENT,
        entity TEXT NOT NULL,
        entity_id TEXT NOT NULL,
        op TEXT NOT NULL,
        payload TEXT NOT NULL,
        server_version INTEGER NOT NULL,
        server_payload TEXT NOT NULL,
        message TEXT NOT NULL DEFAULT '',
        created_at TEXT NOT NULL
      )
    ''');
  }

  Future<void> _createAttachments(Database db) async {
    await db.execute('''
      CREATE TABLE IF NOT EXISTS attachments(
        id TEXT PRIMARY KEY,
        issue_id TEXT NOT NULL,
        file_name TEXT NOT NULL,
        stored_name TEXT NOT NULL,
        stored_path TEXT NOT NULL,
        size INTEGER NOT NULL DEFAULT 0,
        mime TEXT NOT NULL DEFAULT 'image/jpeg',
        created_at TEXT NOT NULL,
        is_demo INTEGER NOT NULL DEFAULT 0,
        sync_state TEXT NOT NULL DEFAULT 'local'
      )
    ''');
    await db.execute(
        'CREATE INDEX IF NOT EXISTS idx_attachments_issue ON attachments(issue_id)');
  }

  /// 种入 36 条虚构演示数据（与桌面端同一份 JSON）。
  /// 幂等：按固定 id 插入，已存在的种子问题/阶段跳过（ignore），不覆盖现场对演示数据的改动；
  /// 不检查库里有没有其他数据——演示批次只追加自己的 36 条，真实台账不受影响。
  Future<void> _seedIfEmpty(Database db) async {
    final raw = await rootBundle.loadString('assets/seed/issues.seed.json');
    final list = (jsonDecode(raw) as List).cast<Map<String, dynamic>>();
    final now = DateTime.now().toIso8601String();
    await _seedDemoProject(db, now);
    final batch = db.batch();

    for (final entry in list.asMap().entries) {
      final item = entry.value;
      final machine = (item['machine'] as String? ?? '').trim();
      final id = item['id'] as String;
      batch.insert('issues', {
        'id': id,
        'seq_no': item['seq']?.toString() ?? '',
        'machine_code': machine,
        'subproject_code': Rules.resolveSubproject(machine,
            projectCode: demoProjectCode),
        'project_id': demoProjectId,
        'title': item['title'] ?? '',
        'solution': item['solution'] ?? '',
        'status': item['status'] ?? IssueStatuses.unassigned,
        'completion_text': item['completion'] ?? '',
        'source_row': item['source_row'],
        // 批次标记：设置页「关闭演示数据」按它精确删除，不碰现场真实台账。
        'source_batch_id': 'seed',
        // 与桌面端演示口径一致：12 张占位照片 / 6 条问题，界面标注"演示值"。
        'photo_count': entry.key < 6 ? 2 : 0,
        'version': 1,
        'updated_at': now,
      }, conflictAlgorithm: ConflictAlgorithm.ignore);

      final stages = (item['stages'] as Map).cast<String, dynamic>();
      for (final code in StageCodes.all) {
        final stage = (stages[code] as Map?)?.cast<String, dynamic>() ?? {};
        final dueRaw = stage['raw_due'] as String? ?? '';
        final dueText = stage['due'] as String?;
        batch.insert('issue_stages', {
          'issue_id': id,
          'stage_code': code,
          'owner_text': stage['owner'] ?? '',
          'due_raw': dueRaw,
          'due_date': dueText,
          'state': stage['state'] ?? 'not_started',
          'actual_date': '',
          'remark': stage['note'] ?? '',
          'version': 1,
        }, conflictAlgorithm: ConflictAlgorithm.ignore);
      }
    }

    await batch.commit(noResult: true);
  }
}
