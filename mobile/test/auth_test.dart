import 'dart:io';
import 'dart:typed_data';

import 'package:flutter_test/flutter_test.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'package:sinan_mobile/data/issue_repository.dart';
import 'package:sinan_mobile/data/local_db.dart';
import 'package:sinan_mobile/data/password_hasher.dart';
import 'package:sinan_mobile/data/user_repository.dart';
import 'package:sinan_mobile/state/app_state.dart';
import 'package:sqflite_common_ffi/sqflite_ffi.dart';

/// 账号体系回归：PBKDF2 与桌面端互验、登录查库、注册落库、pull 下行对齐。
/// 纯规则 + 真库（sqflite_common_ffi），不依赖模拟器；头像文件用临时目录。
void main() {
  setUpAll(() {
    TestWidgetsFlutterBinding.ensureInitialized();
    sqfliteFfiInit();
    databaseFactory = databaseFactoryFfi;
  });

  group('PasswordHasher（与桌面端 PasswordHasher 同格式互验）', () {
    test('固定向量：桌面端同参数生成的哈希可校验', () {
      // salt = 16 个零字节；PBKDF2-HMAC-SHA256("123456", salt, 120000, 32)。
      // 该向量由 Python hashlib.pbkdf2_hmac 生成，与 C# Rfc2898DeriveBytes 同为标准实现。
      const stored =
          'pbkdf2\$120000\$AAAAAAAAAAAAAAAAAAAAAA==\$S2dxIA/ox3qWtlqOSkXqo2CW7NYDGtMh8F9/LDzUYuA=';
      expect(PasswordHasher.verify('123456', stored), isTrue);
      expect(PasswordHasher.verify('123457', stored), isFalse);
      expect(PasswordHasher.verify('', stored), isFalse);
    });

    test('hash → verify 往返；同密码两次哈希不同（随机盐）', () {
      final first = PasswordHasher.hash('dev123');
      final second = PasswordHasher.hash('dev123');
      expect(first, isNot(second));
      expect(PasswordHasher.verify('dev123', first), isTrue);
      expect(PasswordHasher.verify('dev123', second), isTrue);
      expect(PasswordHasher.verify('dev124', first), isFalse);
    });

    test('畸形存储串一律拒绝，不抛异常', () {
      for (final bad in [
        '',
        'plain-text',
        'md5\$abc',
        'pbkdf2\$0\$AAA=\$BBB=',
        'pbkdf2\$abc\$AAA=\$BBB=',
        'pbkdf2\$120000\$not-base64!!!\$AA==',
      ]) {
        expect(PasswordHasher.verify('x', bad), isFalse, reason: bad);
      }
    });
  });

  group('本地 users 副本（LocalDb v5）', () {
    late Directory tempDir;
    late LocalDb db;

    setUp(() async {
      tempDir = await Directory.systemTemp.createTemp('sinan-auth-test');
      db = LocalDb.instance;
      await db.resetForTest(tempDir.path);
    });

    tearDown(() async {
      // 先关库连接再删目录：Windows 上 SQLite 文件未释放时 delete 会 errno 32。
      await db.resetForTest(tempDir.path);
      try {
        await tempDir.delete(recursive: true);
      } catch (_) {
        // 删除失败不影响测试结论；系统临时目录会被回收。
      }
    });

    test('新库自动种内置账号：admin / 123456、dev / dev123 可登录', () async {
      final users = UserRepository(db);
      final admin = await users.authenticate('admin', '123456');
      expect(admin, isNotNull);
      expect(admin!.role, 'admin');
      expect(admin.name, '管理员');

      final dev = await users.authenticate('dev', 'dev123');
      expect(dev, isNotNull);
      expect(dev!.role, 'developer');
      expect(dev.name, '开发者');
    });

    test('工号不区分大小写，停用账号不可登录', () async {
      final users = UserRepository(db);
      expect(await users.authenticate('DEV', 'dev123'), isNotNull);
      expect(await users.authenticate('  Dev  ', 'dev123'), isNotNull);
      expect(await users.authenticate('dev', 'wrong'), isNull);

      final dev = await users.authenticate('dev', 'dev123');
      await (await db.database).update(
        'users',
        {'active': 0},
        where: 'id = ?',
        whereArgs: [dev!.id],
      );
      expect(await users.authenticate('dev', 'dev123'), isNull);
    });

    test('登录错误三分开：账号不存在 / 密码错误 / 已停用（与桌面同口径）', () async {
      final users = UserRepository(db);
      expect(
          (await users.authenticateDetailed('nobody', '123456')).error,
          'account_not_found');
      expect(
          (await users.authenticateDetailed('dev', 'wrong-pass')).error,
          'password_wrong');

      // 停用后：密码正确 → user_disabled（不是 account_not_found）；
      // 密码错 → 仍是 password_wrong（优先报最常见错误）。
      final dev = await users.authenticate('dev', 'dev123');
      await (await db.database).update(
        'users',
        {'active': 0},
        where: 'id = ?',
        whereArgs: [dev!.id],
      );
      expect((await users.authenticateDetailed('dev', 'dev123')).error,
          'user_disabled');
      expect((await users.authenticateDetailed('dev', 'oops')).error,
          'password_wrong');
    });

    test('applyServerUser 幂等 replace + 更新本地哈希', () async {
      final users = UserRepository(db);
      const serverRow = {
        'id': 'USR-wangl',
        'employeeNo': 'wangl',
        'name': '王工',
        'passwordHash': 'pbkdf2\$120000\$AAAAAAAAAAAAAAAAAAAAAA==\$S2dxIA/ox3qWtlqOSkXqo2CW7NYDGtMh8F9/LDzUYuA=',
        'role': 'engineer',
        'avatar': '',
        'active': 1,
      };
      await users.applyServerUser(serverRow);
      await users.applyServerUser(serverRow); // 重复下行幂等

      final user = await users.authenticate('WANGL', '123456');
      expect(user, isNotNull);
      expect(user!.name, '王工');

      await users.updatePasswordHash(user.id, PasswordHasher.hash('new-pass'));
      expect(await users.authenticate('wangl', 'new-pass'), isNotNull);
      expect(await users.authenticate('wangl', '123456'), isNull);
    });

    test('注册落库 upsertLocal 后立即可登录', () async {
      final users = UserRepository(db);
      await users.upsertLocal(
        id: 'USR-a1',
        employeeNo: 'zhaol',
        name: '赵工',
        role: 'engineer',
        passwordHash: PasswordHasher.hash('sinan123'),
      );
      final user = await users.authenticate('zhaol', 'sinan123');
      expect(user, isNotNull);
      expect(user!.name, '赵工');
    });

    test('头像文件：save 后 localAvatarPath 命中', () async {
      final users = UserRepository(db);
      UserRepository.testDirectory = tempDir.path;
      addTearDown(() => UserRepository.testDirectory = null);

      final path =
          await users.saveAvatar('USR-dev.png', Uint8List.fromList([1, 2, 3]));
      expect(File(path).existsSync(), isTrue);
      expect(await users.localAvatarPath('USR-dev.png'), path);
      expect(await users.localAvatarPath(''), isNull);
      expect(await users.localAvatarPath('missing.png'), isNull);
    });
  });

  group('自动登录（本地会话，不保存密码）', () {
    late Directory tempDir;
    late LocalDb db;

    setUp(() async {
      tempDir = await Directory.systemTemp.createTemp('sinan-session-test');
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

    test('登录后冷启动自动恢复，退出登录后回到登录页', () async {
      final first = newState();
      await first.init();
      expect(first.loggedIn, isFalse, reason: '首次启动没有会话');

      expect(await first.login('admin', '123456'), isNull);
      expect(first.loggedIn, isTrue);

      // 模拟杀进程重开：新实例 + 同一份 SharedPreferences。
      final second = newState();
      await second.init();
      expect(second.loggedIn, isTrue);
      expect(second.userAccount, 'admin');
      expect(second.restoring, isFalse);

      await second.logout();
      final third = newState();
      await third.init();
      expect(third.loggedIn, isFalse, reason: '主动退出后不再自动登录');
    });

    test('密码被改（指纹变化）后旧会话失效', () async {
      final first = newState();
      await first.init();
      expect(await first.login('admin', '123456'), isNull);

      // 模拟桌面端/其它设备改密后同步下来的新哈希：指纹对不上，会话作废。
      final users = UserRepository(db);
      final admin = await users.authenticate('admin', '123456');
      await users.updatePasswordHash(admin!.id, PasswordHasher.hash('newpass8'));

      final second = newState();
      await second.init();
      expect(second.loggedIn, isFalse, reason: '改密后必须重新登录');
    });
  });
}
