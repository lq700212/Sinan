import 'dart:typed_data';

import 'package:image_picker/image_picker.dart';
import 'package:material_ui/material_ui.dart';

import '../app_info.dart';
import '../state/app_state.dart';
import '../theme/tokens.dart';
import '../widgets/brand_mark.dart';
import '../widgets/common.dart';
import 'avatar_crop_screen.dart';

/// 登录 / 注册单页双模式：
/// - 登录查本地 users 副本（PBKDF2，与桌面同格式），离线可用；
/// - 注册直达桌面主库（需已配对），支持昵称与可选头像，成功后自动登录。
class LoginScreen extends StatefulWidget {
  const LoginScreen({super.key, required this.state});

  final AppState state;

  @override
  State<LoginScreen> createState() => _LoginScreenState();
}

class _LoginScreenState extends State<LoginScreen> {
  bool _registerMode = false;
  // 账号默认回填上一次登录成功的工号（不预填演示账号）；密码永远不预填，
  // 常规场景由自动登录直接进主壳，登录页只在退出/会话失效时出现。
  final _account = TextEditingController();
  final _password = TextEditingController();
  final _nickname = TextEditingController();
  final _confirm = TextEditingController();
  String? _error;
  bool _busy = false;

  /// 裁剪后的头像（256×256 PNG）；null = 未设置。与桌面端同一口径。
  Uint8List? _avatarBytes;

  @override
  void initState() {
    super.initState();
    _account.text = widget.state.lastAccount;
  }

  @override
  void dispose() {
    _account.dispose();
    _password.dispose();
    _nickname.dispose();
    _confirm.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    setState(() {
      _busy = true;
      _error = null;
    });

    String? registerError;
    var ok = false;
    if (_registerMode) {
      if (_password.text.length < 6) {
        registerError = '密码至少 6 位。';
      } else if (_password.text != _confirm.text) {
        registerError = '两次输入的密码不一致。';
      } else if (_nickname.text.trim().isEmpty) {
        registerError = '请填写昵称。';
      } else {
        registerError = await widget.state.register(
          employeeNo: _account.text,
          name: _nickname.text,
          password: _password.text,
        );
        ok = registerError == null;
        if (ok && _avatarBytes != null) {
          // 注册头像（可选）：裁剪弹窗已输出 256×256 PNG，直接上传。
          try {
            await widget.state.updateProfile(
              avatarBytes: _avatarBytes,
              avatarMime: 'image/png',
            );
          } catch (_) {
            // 头像失败不阻断登录，账号已建好。
          }
        }
      }
    } else {
      // 登录错误三分开：账号不存在 / 密码错误 / 已停用（AppState.login 给出文案）。
      registerError = await widget.state.login(_account.text, _password.text);
      ok = registerError == null;
    }

    if (!mounted) return;
    setState(() {
      _busy = false;
      if (registerError != null) _error = registerError;
    });
  }

  /// 选图 → 裁剪页（QQ/微信式）：源图给 1024px 余量，裁剪页输出 256 方形 PNG。
  Future<void> _pickAvatar() async {
    try {
      final picked = await ImagePicker().pickImage(
        source: ImageSource.gallery,
        maxWidth: 1024,
        imageQuality: 90,
      );
      if (picked == null) return;
      final bytes = await picked.readAsBytes();
      if (!mounted) return;
      final cropped = await Navigator.of(context).push<Uint8List>(
        MaterialPageRoute(builder: (_) => AvatarCropScreen(sourceBytes: bytes)),
      );
      if (cropped != null) setState(() => _avatarBytes = cropped);
    } catch (_) {
      // 相册不可用（权限拒绝等）静默返回：头像本就是可选项。
    }
  }

  void _switchMode() {
    setState(() {
      _registerMode = !_registerMode;
      _error = null;
      _password.clear();
      _confirm.clear();
    });
  }

  @override
  Widget build(BuildContext context) {
    final p = context.palette;
    return Scaffold(
      body: AmbientBackground(
        child: SafeArea(
          child: Center(
            child: SingleChildScrollView(
              padding: const EdgeInsets.symmetric(horizontal: 24, vertical: 32),
              child: ConstrainedBox(
                constraints: const BoxConstraints(maxWidth: 420),
                child: Column(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    _brandMark(),
                    const SizedBox(height: 16),
                    Text(
                      '司南',
                      style: TextStyle(
                        fontSize: 32,
                        fontWeight: FontWeight.w800,
                        letterSpacing: 6,
                        color: p.fg,
                      ),
                    ),
                    const SizedBox(height: 4),
                    Text(
                      '现场问题闭环',
                      style: TextStyle(fontSize: 12.5, color: p.muted, letterSpacing: 1),
                    ),
                    const SizedBox(height: 26),
                    GlassCard(
                      padding: const EdgeInsets.fromLTRB(20, 22, 20, 18),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.stretch,
                        children: [
                          Text(_registerMode ? '注册新账号' : '工号登录',
                              style: TextStyle(
                                  fontSize: 16,
                                  fontWeight: FontWeight.w700,
                                  color: p.fg)),
                          const SizedBox(height: 4),
                          Text(
                              _registerMode
                                  ? '注册写入桌面端主库；工号重复、内置账号占用会就地提示。'
                                  : '离线优先，数据先存本机，联网后再同步。',
                              style: TextStyle(fontSize: 11.5, color: p.faint)),
                          const SizedBox(height: 18),
                          if (_registerMode) ...[
                            Center(
                              child: GestureDetector(
                                onTap: _pickAvatar,
                                child: CircleAvatar(
                                  radius: 28,
                                  backgroundImage: _avatarBytes != null
                                      ? MemoryImage(_avatarBytes!)
                                      : null,
                                  backgroundColor: p.well,
                                  child: _avatarBytes == null
                                      ? Icon(Icons.add_a_photo_outlined,
                                          size: 20, color: p.muted)
                                      : null,
                                ),
                              ),
                            ),
                            const SizedBox(height: 4),
                            Center(
                              child: Text('头像（可选，选图后可裁剪）',
                                  style: TextStyle(
                                      fontSize: 10, color: p.faint)),
                            ),
                            const SizedBox(height: 10),
                          ],
                          // 账号框与密码框统一用浮动标签：空框时"账号"显示在框内，
                          // 聚焦或有值后上浮到边框缺口；读屏语义由 labelText 提供，
                          // 不再额外包 Semantics，避免重复朗读。
                          TextField(
                            controller: _account,
                            textInputAction: TextInputAction.next,
                            decoration: const InputDecoration(
                              labelText: '工号',
                              prefixIcon: Icon(Icons.person_outline, size: 18),
                            ),
                          ),
                          if (_registerMode) ...[
                            const SizedBox(height: 12),
                            TextField(
                              controller: _nickname,
                              maxLength: 32,
                              textInputAction: TextInputAction.next,
                              decoration: const InputDecoration(
                                labelText: '昵称',
                                prefixIcon: Icon(Icons.badge_outlined, size: 18),
                              ),
                            ),
                          ],
                          const SizedBox(height: 12),
                          TextField(
                            controller: _password,
                            obscureText: true,
                            onSubmitted: (_) => _submit(),
                            decoration: InputDecoration(
                              labelText: _registerMode ? '密码（至少 6 位）' : '密码',
                              prefixIcon: const Icon(Icons.lock_outline, size: 18),
                            ),
                          ),
                          if (_registerMode) ...[
                            const SizedBox(height: 12),
                            TextField(
                              controller: _confirm,
                              obscureText: true,
                              onSubmitted: (_) => _submit(),
                              decoration: const InputDecoration(
                                labelText: '确认密码',
                                prefixIcon: Icon(Icons.lock_reset_outlined, size: 18),
                              ),
                            ),
                          ],
                          const SizedBox(height: 10),
                          // 配对状态行：注册需要与桌面端同局域网（主库在桌面），
                          // 未配对时注册提交会给出明确指引。
                          Row(
                            children: [
                              Icon(
                                  widget.state.syncConfigured
                                      ? Icons.link
                                      : Icons.link_off,
                                  size: 13,
                                  color: p.faint),
                              const SizedBox(width: 5),
                              Expanded(
                                child: Text(
                                    widget.state.syncConfigured
                                        ? '已配对 · ${widget.state.syncServerUrl.replaceFirst(RegExp(r'^https?://'), '')}'
                                        : _registerMode
                                            ? '注册需先在「同步」页配对桌面端'
                                            : '未配对 · 数据先存本机',
                                    maxLines: 1,
                                    overflow: TextOverflow.ellipsis,
                                    style:
                                        TextStyle(fontSize: 10.5, color: p.faint)),
                              ),
                              const SizedBox(width: 6),
                              SinanChip(
                                  text: widget.state.syncConfigured
                                      ? '离线可用'
                                      : '离线',
                                  tone: widget.state.syncConfigured
                                      ? 'ok'
                                      : 'warn',
                                  dense: true),
                            ],
                          ),
                          if (_error != null) ...[
                            const SizedBox(height: 10),
                            Text(_error!,
                                style: TextStyle(fontSize: 11.5, color: p.ng)),
                          ],
                          const SizedBox(height: 14),
                          FilledButton(
                            onPressed: _busy ? null : _submit,
                            child: _busy
                                ? const SizedBox(
                                    width: 18,
                                    height: 18,
                                    child: CircularProgressIndicator(strokeWidth: 2),
                                  )
                                : Text(_registerMode ? '注册并进入' : '进入现场端'),
                          ),
                          const SizedBox(height: 8),
                          TextButton(
                            onPressed: _busy ? null : _switchMode,
                            child: Text(
                              _registerMode ? '已有账号？返回登录' : '没有账号？注册新账号',
                              style: TextStyle(fontSize: 11.5, color: p.primary),
                            ),
                          ),
                        ],
                      ),
                    ),
                    const SizedBox(height: 14),
                    GlassCard(
                      padding: const EdgeInsets.fromLTRB(14, 12, 14, 10),
                      radius: 14,
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text('离线可用范围',
                              style: TextStyle(
                                  fontSize: 12,
                                  fontWeight: FontWeight.w700,
                                  color: p.fg)),
                          const SizedBox(height: 7),
                          _capability(p, '查看已同步的 ${widget.state.issues.length} 条问题', true),
                          _capability(p, '新建问题、拍照、推进阶段', true),
                          _capability(p, '跨人查询与统计需回到桌面端', false),
                        ],
                      ),
                    ),
                    const SizedBox(height: 14),
                    Text('${AppInfo.label} · 仅限现场调试组',
                        style: TextStyle(fontSize: 10.5, color: p.faint)),
                  ],
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }

  Widget _capability(SinanPalette p, String text, bool ok) {
    return Padding(
      padding: const EdgeInsets.only(bottom: 5),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Icon(ok ? Icons.check_circle_outline : Icons.remove_circle_outline,
              size: 14, color: ok ? p.ok : p.faint),
          const SizedBox(width: 6),
          Expanded(
            child: Text(text,
                style: TextStyle(fontSize: 10.5, height: 1.5, color: p.muted)),
          ),
        ],
      ),
    );
  }

  /// 品牌图标：与系统启动画面（Android 12 splash）显示的应用图标一致，
  /// 用共享组件 `BrandMark`（widgets/brand_mark.dart），60px 矢量清晰。
  Widget _brandMark() {
    return const BrandMark(size: 60);
  }
}
