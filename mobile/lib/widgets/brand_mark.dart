import 'dart:math' as math;

import 'package:material_ui/material_ui.dart';

/// 司南品牌磁勺图标（与 Android 12 启动画面显示的应用图标一致）。
///
/// 几何来源 `docs/branding/logo-2-ladle.svg`（128×128 设计坐标）：
/// 系统蓝地盘圆盘 + 白色 45% 圆环 + 绕中心逆时针 38° 的磁勺（勺头圆 + 上宽下尖柄）。
/// 背景色取 `android/res/values/colors.xml` 的 `ic_launcher_background`（#0071E3），
/// 即系统启动画面的圆形裁剪效果——顶栏、设置页、登录页共用这一个组件，
/// 保证所有页面的品牌图标与 splash 完全同源，矢量绘制任意尺寸都清晰。
class BrandMark extends StatelessWidget {
  const BrandMark({super.key, this.size = 36});

  /// 品牌地盘色（#0071E3，Apple 系统蓝），与 `android/res/values/colors.xml` 的
  /// `ic_launcher_background` 同色。顶栏圆形容器与磁勺盘同色无缝衔接。
  static const Color plate = Color(0xFF0071E3);

  /// 品牌图标边长；顶栏 36、设置页 34、登录页 60。
  final double size;

  @override
  Widget build(BuildContext context) {
    return SizedBox(
      width: size,
      height: size,
      child: CustomPaint(painter: const LadleMarkPainter()),
    );
  }
}

/// 绘制司南磁勺图标（128×128 设计坐标，等比缩放到目标尺寸）。
/// 几何与 `logo-2-ladle.svg` 逐点对应，差异有两处：把 SVG 的圆角方块地盘
/// 改成圆形（即启动画面里系统的圆形裁剪效果）；圆环半径 42 → 36——
/// 自适应图标前景只有中心 66dp 可视安全区，42 会被系统圆形裁切裁掉，
/// 两端取同值保证页面图标与 splash/桌面图标完全同源。
class LadleMarkPainter extends CustomPainter {
  const LadleMarkPainter();

  static const double _design = 128; // SVG viewBox 边长
  static const Color _plate = Color(0xFF0071E3); // 与 ic_launcher_background 同色

  @override
  void paint(Canvas canvas, Size size) {
    final s = size.width / _design;
    final center = Offset(size.width / 2, size.height / 2);
    final white = Paint()
      ..color = Colors.white
      ..isAntiAlias = true;

    // 地盘：实心圆
    canvas.drawCircle(
      center,
      64 * s,
      Paint()
        ..color = _plate
        ..isAntiAlias = true,
    );

    // 地盘圆环：白色 45% 透明、线宽 5、半径 36（与启动图标矢量一致）
    canvas.drawCircle(
      center,
      36 * s,
      Paint()
        ..style = PaintingStyle.stroke
        ..strokeWidth = 5 * s
        ..color = Colors.white.withValues(alpha: 0.45)
        ..isAntiAlias = true,
    );

    // 磁勺：绕中心逆时针 38°，与 SVG 的 rotate(-38 64 64) 一致
    canvas.save();
    canvas.translate(center.dx, center.dy);
    canvas.rotate(-38 * math.pi / 180);
    canvas.translate(-center.dx, -center.dy);

    // 勺头
    canvas.drawCircle(Offset(64 * s, 44 * s), 15 * s, white);

    // 勺柄：上宽下尖的多边形（与 SVG 同一组坐标）
    final stem = Path()
      ..moveTo(56 * s, 51 * s)
      ..lineTo(72 * s, 51 * s)
      ..lineTo(67 * s, 82 * s)
      ..lineTo(64 * s, 90 * s)
      ..lineTo(61 * s, 82 * s)
      ..close();
    canvas.drawPath(stem, white);

    canvas.restore();
  }

  @override
  bool shouldRepaint(covariant LadleMarkPainter oldDelegate) => false;
}
