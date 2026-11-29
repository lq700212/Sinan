import 'dart:io';
import 'dart:typed_data';

import 'package:image_picker/image_picker.dart';
import 'package:material_ui/material_ui.dart';

import '../app_info.dart';
import '../state/app_state.dart';
import '../theme/tokens.dart';
import '../widgets/brand_mark.dart';
import '../widgets/common.dart';
import '../widgets/surface.dart';
import 'avatar_crop_screen.dart';

class SettingsScreen extends StatelessWidget {
  const SettingsScreen({super.key, required this.state});

  final AppState state;

  @override
  Widget build(BuildContext context) {
    return ListenableBuilder(
      listenable: state,
      builder: (context, _) {
        final p = context.palette;
        return ListView(
          padding: const EdgeInsets.fromLTRB(16, 4, 16, 96),
          children: [
            SectionTitle(title: '外观', subtitle: '与桌面端同一套设计 Token'),
            const SizedBox(height: 8),
            GlassCard(
              padding: const EdgeInsets.fromLTRB(14, 12, 14, 12),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Row(
                    children: [
                      Icon(Icons.palette_outlined, size: 18, color: p.primary),
                      const SizedBox(width: 8),
                      Text('主题',
                          style: TextStyle(
                              fontSize: 13.5,
                              fontWeight: FontWeight.w600,
                              color: p.fg)),
                      const Spacer(),
                      Text(
                        state.themeMode == ThemeMode.dark ? '暗色' : '浅色',
                        style: TextStyle(fontSize: 11.5, color: p.muted),
                      ),
                    ],
                  ),
                  const SizedBox(height: 10),
                  Row(
                    children: [
                      Expanded(
                        child: _ThemeOption(
                          label: '晨光浅色',
                          icon: Icons.light_mode_outlined,
                          selected: state.themeMode == ThemeMode.light,
                          onTap: () => state.setThemeMode(ThemeMode.light),
                        ),
                      ),
                      const SizedBox(width: 10),
                      Expanded(
                        child: _ThemeOption(
                          label: '现场暗色',
                          icon: Icons.dark_mode_outlined,
                          selected: state.themeMode == ThemeMode.dark,
                          onTap: () => state.setThemeMode(ThemeMode.dark),
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 8),
                  Text('主题写入本机，下次打开自动恢复；默认浅色。',
                      style: TextStyle(fontSize: 10.5, color: p.faint)),
                ],
              ),
            ),
            const SizedBox(height: 12),
            SectionTitle(title: '账号', subtitle: '昵称 / 头像 / 密码可随时修改'),
            const SizedBox(height: 8),
            GlassCard(
              padding: const EdgeInsets.fromLTRB(14, 12, 14, 12),
              child: Column(
                children: [
                  Row(
                    children: [
                      CircleAvatar(
                        radius: 18,
                        backgroundColor: p.primaryDim,
                        backgroundImage: state.userAvatarPath.isNotEmpty
                            ? FileImage(File(state.userAvatarPath))
                            : null,
                        child: state.userAvatarPath.isEmpty
                            ? Text(
                                state.userName.isEmpty
                                    ? '?'
                                    : state.userName.substring(0, 1),
                                style: TextStyle(
                                    fontSize: 14,
                                    fontWeight: FontWeight.w700,
                                    color: p.primary),
                              )
                            : null,
                      ),
                      const SizedBox(width: 10),
                      Expanded(
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(state.userName,
                                style: TextStyle(
                                    fontSize: 13.5,
                                    fontWeight: FontWeight.w600,
                                    color: p.fg)),
                            Text('${state.userRole} · ${state.userAccount}',
                                style:
                                    TextStyle(fontSize: 10.5, color: p.faint)),
                          ],
                        ),
                      ),
                      OutlinedButton(
                        onPressed: () => showEditProfileSheet(context, state),
                        style: OutlinedButton.styleFrom(
                          foregroundColor: p.primary,
                          side: BorderSide(color: p.primary.withValues(alpha: 0.4)),
                          minimumSize: const Size(0, 36),
                          padding: const EdgeInsets.symmetric(horizontal: 14),
                          shape: const StadiumBorder(),
                        ),
                        child: const Text('编辑资料',
                            style: TextStyle(fontSize: 12)),
                      ),
                    ],
                  ),
                  const SizedBox(height: 10),
                  Row(
                    children: [
                      Expanded(
                        child: OutlinedButton(
                          onPressed: () => showChangePasswordSheet(context, state),
                          style: OutlinedButton.styleFrom(
                            foregroundColor: p.muted,
                            side: BorderSide(color: p.cardBorder),
                            minimumSize: const Size(0, 34),
                            shape: const StadiumBorder(),
                          ),
                          child: const Text('修改密码',
                              style: TextStyle(fontSize: 12)),
                        ),
                      ),
                      const SizedBox(width: 8),
                      Expanded(
                        child: OutlinedButton(
                          onPressed: state.logout,
                          style: OutlinedButton.styleFrom(
                            foregroundColor: p.ng,
                            side: BorderSide(color: p.ng.withValues(alpha: 0.4)),
                            minimumSize: const Size(0, 34),
                            shape: const StadiumBorder(),
                          ),
                          child: const Text('退出登录',
                              style: TextStyle(fontSize: 12)),
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 10),
                  Container(
                    width: double.infinity,
                    padding: const EdgeInsets.all(10),
                    decoration: BoxDecoration(
                      color: p.well,
                      borderRadius: BorderRadius.circular(10),
                    ),
                    child: Text(
                      '账号与密码以桌面端主库为准；昵称、头像、密码修改后随同步对齐，'
                      '修改密码需要连接桌面端。',
                      style: TextStyle(
                          fontSize: 10.5, height: 1.5, color: p.faint),
                    ),
                  ),
                ],
              ),
            ),
            const SizedBox(height: 12),
            SectionTitle(title: '数据', subtitle: '离线副本，桌面端为主库'),
            const SizedBox(height: 8),
            GlassCard(
              padding: const EdgeInsets.fromLTRB(14, 12, 14, 12),
              child: Column(
                children: [
                  _InfoRow(
                    icon: Icons.storage_outlined,
                    label: '本地数据库',
                    value: 'sinan_mobile.db',
                  ),
                  const SizedBox(height: 8),
                  _InfoRow(
                    icon: Icons.inventory_2_outlined,
                    label: '本机数据',
                    value:
                        '${state.issues.length} 条问题 / ${state.stats?.machines ?? 0} 台机台',
                  ),
                  const SizedBox(height: 8),
                  _InfoRow(
                    icon: Icons.sync_outlined,
                    label: '待同步',
                    value: '${state.pendingOutbox} 条操作',
                  ),
                  const SizedBox(height: 10),
                  Text(
                    '空库是正常状态：从「数据交换」导入或由桌面端同步获取真实台账；'
                    '本机新建的现场记录只存在这台手机，联网后按 outbox 队列补传。',
                    style:
                        TextStyle(fontSize: 10.5, height: 1.5, color: p.faint),
                  ),
                ],
              ),
            ),
            const SizedBox(height: 12),
            SectionTitle(title: '演示数据', subtitle: '开启 / 关闭即时生效，无需重启'),
            const SizedBox(height: 8),
            GlassCard(
              padding: const EdgeInsets.fromLTRB(14, 12, 14, 12),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Row(
                    children: [
                      Icon(Icons.play_circle_outline, size: 18, color: p.primary),
                      const SizedBox(width: 8),
                      Expanded(
                        child: Text(
                          state.hasDemoData
                              ? '演示数据已开启：关闭后立即回到空台账，可随时再次注入。'
                              : state.issues.isEmpty
                                  ? '当前是空库：注入后可获得种子问题、机台与演示照片占位。'
                                  : '当前台账已有数据：为避免演示数据混入真实台账，注入已禁用。',
                          style:
                              TextStyle(fontSize: 10.5, height: 1.5, color: p.faint),
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 10),
                  Wrap(
                    spacing: 10,
                    runSpacing: 8,
                    children: [
                      OutlinedButton(
                        onPressed: state.hasDemoData || state.issues.isNotEmpty
                            ? null
                            : () async {
                                final injected = await state.injectDemoData();
                                state.setSyncStatus(injected > 0
                                    ? '已注入演示数据 $injected 条（已即时刷新）。'
                                    : '已有数据，演示数据未注入。');
                              },
                        style: OutlinedButton.styleFrom(
                          foregroundColor: p.primary,
                          side: BorderSide(color: p.primary.withValues(alpha: 0.4)),
                          minimumSize: const Size(0, 34),
                          shape: const StadiumBorder(),
                        ),
                        child: Text(state.hasDemoData ? '已注入' : '注入演示数据',
                            style: const TextStyle(fontSize: 12)),
                      ),
                      if (state.hasDemoData)
                        OutlinedButton.icon(
                          onPressed: () async {
                            final removed = await state.clearDemoData();
                            state.setSyncStatus(
                                '已关闭演示数据：删除 $removed 条（已即时刷新，可再次注入）。');
                          },
                          icon: Icon(Icons.delete_outline, size: 15, color: p.ng),
                          label: Text('关闭演示数据',
                              style: TextStyle(fontSize: 12, color: p.ng)),
                          style: OutlinedButton.styleFrom(
                            foregroundColor: p.ng,
                            side: BorderSide(color: p.ng.withValues(alpha: 0.4)),
                            minimumSize: const Size(0, 34),
                            shape: const StadiumBorder(),
                          ),
                        ),
                    ],
                  ),
                ],
              ),
            ),
            const SizedBox(height: 12),
            SectionTitle(title: '关于', subtitle: '安装调试问题闭环'),
            const SizedBox(height: 8),
            GlassCard(
              padding: const EdgeInsets.fromLTRB(14, 12, 14, 12),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Row(
                    children: [
                      // 关于卡品牌位：与启动画面同源的磁勺图标（圆形地盘）。
                      SizedBox(
                        width: 34,
                        height: 34,
                        child: const BrandMark(size: 34),
                      ),
                      const SizedBox(width: 10),
                      Expanded(
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(AppInfo.productLabel,
                                style: TextStyle(
                                    fontSize: 13.5,
                                    fontWeight: FontWeight.w700,
                                    color: p.fg)),
                            Text('安装调试问题闭环系统 · 现场端',
                                style: TextStyle(
                                    fontSize: 10.5, color: p.faint)),
                          ],
                        ),
                      ),
                      const SinanChip(
                          text: '离线可用', tone: 'ok', dense: true),
                    ],
                  ),
                  const SizedBox(height: 10),
                  Text(
                    '四阶段：方案确定 → 设计下图 → 物料准备 → 装配调试。'
                    '问题状态由阶段自动推导，也允许人工覆盖。任何覆盖都留痕。',
                    style:
                        TextStyle(fontSize: 10.5, height: 1.5, color: p.faint),
                  ),
                ],
              ),
            ),
            const SizedBox(height: 16),
            Center(
              child: Text('数据脱敏 · 双端一致 · 离线优先',
                  style: TextStyle(fontSize: 10, color: p.faint)),
            ),
          ],
        );
      },
    );
  }
}

/// 编辑资料 bottom sheet：昵称 + 可选头像（选图后进裁剪页，保存走桌面主库）。
Future<void> showEditProfileSheet(BuildContext context, AppState state) async {
  final nickname = TextEditingController(text: state.userName);
  Uint8List? pickedPng;
  await showModalBottomSheet<void>(
    context: context,
    isScrollControlled: true,
    builder: (sheetContext) {
      var busy = false;
      return StatefulBuilder(
        builder: (sheetContext, setSheetState) => Padding(
          padding: EdgeInsets.fromLTRB(
              20, 16, 20, 16 + MediaQuery.of(sheetContext).viewInsets.bottom),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Text('编辑资料',
                  style: TextStyle(fontSize: 15, fontWeight: FontWeight.w700,
                      color: sheetContext.palette.fg)),
              const SizedBox(height: 16),
              Center(
                child: GestureDetector(
                  onTap: () async {
                    try {
                      // 选图给 1024px 余量，裁剪页输出 256 方形 PNG。
                      final image = await ImagePicker().pickImage(
                          source: ImageSource.gallery,
                          maxWidth: 1024,
                          imageQuality: 90);
                      if (image == null) return;
                      final bytes = await image.readAsBytes();
                      if (!sheetContext.mounted) return;
                      final cropped =
                          await Navigator.of(sheetContext).push<Uint8List>(
                        MaterialPageRoute(
                            builder: (_) =>
                                AvatarCropScreen(sourceBytes: bytes)),
                      );
                      if (cropped != null) {
                        setSheetState(() => pickedPng = cropped);
                      }
                    } catch (_) {
                      // 相册不可用时静默返回，头像可选项。
                    }
                  },
                  child: CircleAvatar(
                    radius: 28,
                    backgroundColor: sheetContext.palette.well,
                    backgroundImage: pickedPng != null
                        ? MemoryImage(pickedPng!)
                        : (state.userAvatarPath.isNotEmpty
                            ? FileImage(File(state.userAvatarPath))
                            : null),
                    child: pickedPng == null && state.userAvatarPath.isEmpty
                        ? Text(state.userName.isEmpty
                            ? '?'
                            : state.userName.substring(0, 1))
                        : null,
                  ),
                ),
              ),
              const SizedBox(height: 4),
              Center(
                child: Text('点击更换头像（选图后可裁剪）',
                    style: TextStyle(fontSize: 10, color: sheetContext.palette.faint)),
              ),
              const SizedBox(height: 14),
              TextField(
                controller: nickname,
                maxLength: 32,
                decoration: const InputDecoration(labelText: '昵称'),
              ),
              const SizedBox(height: 14),
              FilledButton(
                onPressed: busy
                    ? null
                    : () async {
                        setSheetState(() => busy = true);
                        final ok = await state.updateProfile(
                          name: nickname.text.trim(),
                          // 裁剪页输出固定是 PNG；avatarBytes 为 null 表示只改昵称。
                          avatarBytes: pickedPng,
                          avatarMime: 'image/png',
                        );
                        if (sheetContext.mounted && ok) Navigator.of(sheetContext).pop();
                        if (sheetContext.mounted) setSheetState(() => busy = false);
                      },
                child: busy
                    ? const SizedBox(width: 16, height: 16,
                        child: CircularProgressIndicator(strokeWidth: 2))
                    : const Text('保存'),
              ),
            ],
          ),
        ),
      );
    },
  );
}

/// 修改密码 bottom sheet：旧密码 + 新密码 + 确认，需连接桌面端（主库重哈希）。
Future<void> showChangePasswordSheet(BuildContext context, AppState state) async {
  final oldPassword = TextEditingController();
  final newPassword = TextEditingController();
  final confirm = TextEditingController();
  await showModalBottomSheet<void>(
    context: context,
    isScrollControlled: true,
    builder: (sheetContext) {
      var busy = false;
      String? error;
      return StatefulBuilder(
        builder: (sheetContext, setSheetState) => Padding(
          padding: EdgeInsets.fromLTRB(
              20, 16, 20, 16 + MediaQuery.of(sheetContext).viewInsets.bottom),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Text('修改密码',
                  style: TextStyle(fontSize: 15, fontWeight: FontWeight.w700,
                      color: sheetContext.palette.fg)),
              const SizedBox(height: 4),
              Text('密码以桌面端主库为准，修改后其他设备随同步拿到新哈希。',
                  style: TextStyle(fontSize: 10.5, color: sheetContext.palette.faint)),
              const SizedBox(height: 14),
              TextField(
                controller: oldPassword,
                obscureText: true,
                decoration: const InputDecoration(labelText: '旧密码'),
              ),
              const SizedBox(height: 10),
              TextField(
                controller: newPassword,
                obscureText: true,
                decoration: const InputDecoration(labelText: '新密码（至少 6 位）'),
              ),
              const SizedBox(height: 10),
              TextField(
                controller: confirm,
                obscureText: true,
                decoration: const InputDecoration(labelText: '确认新密码'),
              ),
              if (error != null) ...[
                const SizedBox(height: 8),
                Text(error!, style: TextStyle(fontSize: 11.5, color: sheetContext.palette.ng)),
              ],
              const SizedBox(height: 14),
              FilledButton(
                onPressed: busy
                    ? null
                    : () async {
                        if (newPassword.text.length < 6) {
                          setSheetState(() => error = '新密码至少 6 位。');
                          return;
                        }
                        if (newPassword.text != confirm.text) {
                          setSheetState(() => error = '两次输入的新密码不一致。');
                          return;
                        }
                        setSheetState(() => busy = true);
                        final ok = await state.changePassword(
                          oldPassword: oldPassword.text,
                          newPassword: newPassword.text,
                        );
                        if (ok) {
                          if (sheetContext.mounted) Navigator.of(sheetContext).pop();
                        } else {
                          setSheetState(() { busy = false; error = state.syncStatus; });
                        }
                      },
                child: busy
                    ? const SizedBox(width: 16, height: 16,
                        child: CircularProgressIndicator(strokeWidth: 2))
                    : const Text('确认修改'),
              ),
            ],
          ),
        ),
      );
    },
  );
}

class _ThemeOption extends StatelessWidget {
  const _ThemeOption({
    required this.label,
    required this.icon,
    required this.selected,
    required this.onTap,
  });

  final String label;
  final IconData icon;
  final bool selected;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final p = context.palette;
    return SinanSurface(
      radius: 12,
      color: selected ? p.primaryDim : p.well,
      border: Border.all(
        color: selected ? p.primary : p.cardBorder,
        width: selected ? 1.3 : 1,
      ),
      shadow: SinanShadow.none,
      padding: const EdgeInsets.symmetric(vertical: 12, horizontal: 10),
      onTap: onTap,
      child: Row(
          mainAxisAlignment: MainAxisAlignment.center,
          children: [
            Icon(icon, size: 17, color: selected ? p.primary : p.muted),
            const SizedBox(width: 6),
            Text(
              label,
              style: TextStyle(
                fontSize: 12,
                fontWeight: selected ? FontWeight.w700 : FontWeight.w500,
                color: selected ? p.primary : p.muted,
              ),
            ),
            if (selected) ...[
              const SizedBox(width: 4),
              Icon(Icons.check_circle, size: 13, color: p.primary),
            ],
          ],
        ),
    );
  }
}

class _InfoRow extends StatelessWidget {
  const _InfoRow({
    required this.icon,
    required this.label,
    required this.value,
  });

  final IconData icon;
  final String label;
  final String value;

  @override
  Widget build(BuildContext context) {
    final p = context.palette;
    return Row(
      children: [
        Icon(icon, size: 16, color: p.muted),
        const SizedBox(width: 8),
        Text(label, style: TextStyle(fontSize: 12, color: p.muted)),
        const Spacer(),
        Text(
          value,
          style: TextStyle(
            fontSize: 11.5,
            color: p.fg,
            fontFeatures: const [FontFeature.tabularFigures()],
          ),
        ),
      ],
    );
  }
}
