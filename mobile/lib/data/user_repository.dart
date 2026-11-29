import 'dart:io';
import 'dart:typed_data';

import 'package:flutter/foundation.dart' show visibleForTesting;
import 'package:path/path.dart' as p;
import 'package:path_provider/path_provider.dart';
import 'package:sqflite/sqflite.dart';

import 'local_db.dart';
import 'password_hasher.dart';

/// 账号（users 本地副本的行）。与桌面端 User 对齐，只留现场端用得上的字段；
/// passwordHash 仅用于离线登录校验，不进任何 UI。
class SinanUser {
  const SinanUser({
    required this.id,
    required this.employeeNo,
    required this.name,
    required this.passwordHash,
    required this.role,
    required this.avatar,
    required this.active,
  });

  final String id;
  final String employeeNo;
  final String name;
  final String passwordHash;
  final String role;
  /// 头像文件名（桌面端 avatars/ 目录下的名字，手机本地按同文件名缓存）；空 = 未设置。
  final String avatar;
  final bool active;

  /// 工号不区分大小写是登录口径（桌面 COLLATE NOCASE 对齐）；展示用原文。
  bool get isDev => employeeNo.toLowerCase() == 'dev';

  factory SinanUser.fromRow(Map<String, Object?> row) => SinanUser(
        id: row['id'] as String,
        employeeNo: row['employee_no'] as String,
        name: row['name'] as String,
        passwordHash: row['password_hash'] as String,
        role: row['role'] as String? ?? 'engineer',
        avatar: row['avatar'] as String? ?? '',
        active: (row['active'] as int? ?? 1) == 1,
      );

  /// pull users 下发的 camelCase JSON（契约第 8 节）。
  factory SinanUser.fromServer(Map<String, dynamic> map) => SinanUser(
        id: map['id'] as String? ?? '',
        employeeNo: map['employeeNo'] as String? ?? '',
        name: map['name'] as String? ?? '',
        passwordHash: map['passwordHash'] as String? ?? '',
        role: map['role'] as String? ?? 'engineer',
        avatar: map['avatar'] as String? ?? '',
        active: (map['active'] as num? ?? 1).toInt() == 1,
      );
}

/// 登录尝试结果：user 非 null 即成功；error ∈ account_not_found / password_wrong /
/// user_disabled，由登录页就地翻译成中文提示。
class LoginAttempt {
  const LoginAttempt({required this.user, this.error});

  final SinanUser? user;
  final String? error;
}

/// 账号仓储：登录校验、注册落库、pull 下行对齐、头像文件缓存。
///
/// 账号唯一真源在桌面主库；手机这张 users 表是副本（pull 全量 upsert），
/// 但登录**永远查本地副本**——现场无网时也能登录（离线优先的底线）。
class UserRepository {
  UserRepository(this._db);

  final LocalDb _db;

  /// 测试注入点：头像文件目录（sqflite_common_ffi 环境没有 path_provider）。
  @visibleForTesting
  static String? testDirectory;

  Future<Database> get _database => _db.database;

  /// 登录：工号不区分大小写（SQLite 存小写，输入统一 lower 后比对——与
  /// 桌面 COLLATE NOCASE 同口径），密码 PBKDF2 逐字校验。
  /// 判定顺序与桌面 AuthenticateDetailed 一致：查无工号 → account_not_found；
  /// 密码错 → password_wrong；密码对但停用 → user_disabled。
  /// 内部工作台把"账号不存在"与"密码错误"分开提示（用户要求，现场排障更快；
  /// 封闭调试组无防枚举需求）。
  Future<LoginAttempt> authenticateDetailed(String account, String password) async {
    final no = account.trim().toLowerCase();
    if (no.isEmpty || password.isEmpty) {
      return const LoginAttempt(user: null, error: 'account_not_found');
    }
    // 故意不带 active 过滤：停用账号也要先比对密码，才能把"密码错"与"已停用"分开。
    final rows = await (await _database).query(
      'users',
      where: 'LOWER(employee_no) = ?',
      whereArgs: [no],
      limit: 1,
    );
    if (rows.isEmpty) return const LoginAttempt(user: null, error: 'account_not_found');
    final user = SinanUser.fromRow(rows.first);
    if (!PasswordHasher.verify(password, user.passwordHash)) {
      return const LoginAttempt(user: null, error: 'password_wrong');
    }
    if (!user.active) return const LoginAttempt(user: null, error: 'user_disabled');
    return LoginAttempt(user: user);
  }

  /// 登录（简版）：失败统一返回 null——只需要布尔结果的调用方（如注册后自动登录）用这个。
  Future<SinanUser?> authenticate(String account, String password) async =>
      (await authenticateDetailed(account, password)).user;

  /// 全量账号（顶栏/设置页展示、待办按昵称过滤用）。
  Future<List<SinanUser>> all() async {
    final rows = await (await _database).query(
      'users',
      where: 'active = 1',
      orderBy: 'employee_no',
    );
    return rows.map(SinanUser.fromRow).toList();
  }

  Future<SinanUser?> byId(String id) async {
    final rows = await (await _database).query(
      'users',
      where: 'id = ?',
      whereArgs: [id],
      limit: 1,
    );
    return rows.isEmpty ? null : SinanUser.fromRow(rows.first);
  }

  /// pull users 下行：按 id 幂等 replace（桌面是主库，新者胜）。
  Future<void> applyServerUser(Map<String, dynamic> map) async {
    final user = SinanUser.fromServer(map);
    if (user.id.isEmpty || user.employeeNo.isEmpty) return;
    await (await _database).insert(
      'users',
      {
        'id': user.id,
        'employee_no': user.employeeNo,
        'name': user.name,
        'password_hash': user.passwordHash,
        'role': user.role,
        'avatar': user.avatar,
        'active': user.active ? 1 : 0,
        'updated_at': DateTime.now().toIso8601String(),
      },
      conflictAlgorithm: ConflictAlgorithm.replace,
    );
  }

  /// 注册成功后把新账号写入本地副本（立即能登录，不必等下一次 pull）。
  Future<void> upsertLocal({
    required String id,
    required String employeeNo,
    required String name,
    required String role,
    required String passwordHash,
  }) async {
    await (await _database).insert(
      'users',
      {
        'id': id,
        'employee_no': employeeNo,
        'name': name,
        'password_hash': passwordHash,
        'role': role,
        'avatar': '',
        'active': 1,
        'updated_at': DateTime.now().toIso8601String(),
      },
      conflictAlgorithm: ConflictAlgorithm.replace,
    );
  }

  /// 改密成功后更新本地哈希（响应的 passwordHash，不必等下一次 pull）。
  Future<void> updatePasswordHash(String userId, String hash) async {
    await (await _database).update(
      'users',
      {'password_hash': hash, 'updated_at': DateTime.now().toIso8601String()},
      where: 'id = ?',
      whereArgs: [userId],
    );
  }

  /// 改昵称后更新本地副本（桌面端是主库，本地只是即时反映）。
  Future<void> updateName(String userId, String name) async {
    await (await _database).update(
      'users',
      {'name': name, 'updated_at': DateTime.now().toIso8601String()},
      where: 'id = ?',
      whereArgs: [userId],
    );
  }

  /// 头像文件缓存：documents/avatars/{文件名}。
  /// pull 时对比 avatar 文件名，变了才重新下载（幂等）。
  Future<String?> localAvatarPath(String avatar) async {
    if (avatar.isEmpty) return null;
    final file = File(p.join(await _avatarDir(), avatar));
    return file.existsSync() ? file.path : null;
  }

  Future<String> saveAvatar(String fileName, Uint8List bytes) async {
    final dir = await _avatarDir();
    final file = File(p.join(dir, fileName));
    await file.writeAsBytes(bytes, flush: true);
    return file.path;
  }

  Future<String> _avatarDir() async {
    final testDir = UserRepository.testDirectory;
    final base = testDir != null
        ? Directory(testDir)
        : await getApplicationDocumentsDirectory();
    final dir = Directory(p.join(base.path, 'avatars'));
    if (!dir.existsSync()) dir.createSync(recursive: true);
    return dir.path;
  }
}
