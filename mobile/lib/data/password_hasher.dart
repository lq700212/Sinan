import 'dart:convert';
import 'dart:math';
import 'dart:typed_data';

import 'package:crypto/crypto.dart';

/// 密码哈希（与桌面端 PasswordHasher 同格式、可互验）：
///
/// 存储格式 `pbkdf2$<iterations>$<salt_b64>$<hash_b64>`，
/// PBKDF2-HMAC-SHA256，默认 120000 次迭代、16 字节盐、32 字节哈希。
///
/// 为什么手写 PBKDF2：`crypto` 包只提供 Hmac/sha256 原语（已是依赖树成员，
/// 提为直接依赖零增量），PBKDF2 就是 HMAC 循环 ~40 行；引 pointycastle 只为
/// 这一个函数不值（包体积纪律）。两端同格式 ⇒ 桌面端注册/改密的账号，
/// 手机端 pull users 拿到哈希后即可离线校验，反之亦然。
class PasswordHasher {
  PasswordHasher._();

  static const int iterations = 120000;
  static const int _saltBytes = 16;
  static const int _hashBytes = 32;

  /// 生成哈希串。每次随机盐，同一密码两次结果不同（防彩虹表）。
  static String hash(String password) {
    final salt = _randomBytes(_saltBytes);
    final derived = _pbkdf2(utf8.encode(password), salt, iterations, _hashBytes);
    return 'pbkdf2\$$iterations\$${base64.encode(salt)}\$${base64.encode(derived)}';
  }

  /// 校验：解析存储串 → 同参数重算 → 恒时比较（防计时侧信道）。
  /// 格式不对 / 参数异常一律 false，不抛异常。
  static bool verify(String password, String stored) {
    final parts = stored.split('\$');
    if (parts.length != 4 || parts[0] != 'pbkdf2') return false;
    final rounds = int.tryParse(parts[1]);
    if (rounds == null || rounds <= 0 || rounds > 2_000_000) return false;
    final Uint8List salt, expected;
    try {
      salt = base64.decode(parts[2]);
      expected = base64.decode(parts[3]);
    } on FormatException {
      return false;
    }
    final actual = _pbkdf2(utf8.encode(password), salt, rounds, expected.length);
    return _constantTimeEquals(expected, actual);
  }

  /// PBKDF2-HMAC-SHA256：U1 = HMAC(p, salt‖INT_BE(block))，Ui = HMAC(p, U(i-1))，
  /// T = U1 ⊕ … ⊕ Uc；逐块拼出 keyLength 字节。
  static Uint8List _pbkdf2(
      List<int> password, List<int> salt, int rounds, int keyLength) {
    final hmac = Hmac(sha256, password);
    final blockCount = (keyLength + 31) ~/ 32;
    final result = BytesBuilder();

    for (var block = 1; block <= blockCount; block++) {
      final seed = BytesBuilder()
        ..add(salt)
        ..add(_uint32be(block));
      // U1；之后每轮对上一个 U 再算 HMAC，累加异或进 T。
      var u = Uint8List.fromList(hmac.convert(seed.toBytes()).bytes);
      final t = Uint8List.fromList(u);
      for (var i = 1; i < rounds; i++) {
        u = Uint8List.fromList(hmac.convert(u).bytes);
        for (var j = 0; j < t.length; j++) {
          t[j] ^= u[j];
        }
      }
      result.add(t);
    }
    final bytes = result.toBytes();
    return Uint8List.sublistView(bytes, 0, keyLength);
  }

  static Uint8List _randomBytes(int length) {
    final random = Random.secure();
    return Uint8List.fromList(
        List<int>.generate(length, (_) => random.nextInt(256)));
  }

  static Uint8List _uint32be(int value) => Uint8List.fromList([
        (value >> 24) & 0xff,
        (value >> 16) & 0xff,
        (value >> 8) & 0xff,
        value & 0xff,
      ]);

  /// 恒时比较：逐位异或累积，避免"前缀匹配更快"的计时泄露。
  static bool _constantTimeEquals(Uint8List a, Uint8List b) {
    if (a.length != b.length) return false;
    var diff = 0;
    for (var i = 0; i < a.length; i++) {
      diff |= a[i] ^ b[i];
    }
    return diff == 0;
  }
}
