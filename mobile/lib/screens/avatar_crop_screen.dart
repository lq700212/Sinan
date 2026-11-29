import 'dart:math' as math;
import 'dart:typed_data';
import 'dart:ui' as ui;

// 只 import material_ui：它 re-export 了 Material 组件库；
// 同时 import flutter/material.dart 会让 AppBar/Icons/Slider 等重名冲突。
import 'package:material_ui/material_ui.dart';

import '../theme/tokens.dart';

/// 头像裁剪（QQ/微信式）：注册/编辑资料选图后进入，圆形遮罩内即最终头像。
/// - 手势：单指拖动平移，双指捏合缩放；无多点触控时用底部滑条缩放；
/// - 约束：图片必须始终盖住裁剪圆（不允许圆内露底），缩放以手势焦点/圆心为锚；
/// - 确认后按显示坐标反算原图"圆内接正方形"，drawImageRect 一步缩放到 256×256 PNG。
///
/// 纯 Flutter 实现（ui.Image + CustomPainter + PictureRecorder.toImage），
/// 不引第三方裁剪库：image_cropper 依赖 Android uCrop 原生库与镜像仓库，
/// 环境成本高；圆形头像裁剪交互面小，一个页面足够。
class AvatarCropScreen extends StatefulWidget {
  const AvatarCropScreen({super.key, required this.sourceBytes});

  /// 选图得到的原始字节（JPEG/PNG），由调用方从 image_picker 读出。
  final Uint8List sourceBytes;

  @override
  State<AvatarCropScreen> createState() => _AvatarCropScreenState();
}

class _AvatarCropScreenState extends State<AvatarCropScreen> {
  /// 输出 PNG 边长：与桌面端裁剪口径一致（顶栏/设置页最大 80px @2x DPI）。
  static const double _outputEdge = 256;

  /// 画布四周留白（遮罩圆直径 = 视图宽 − 2×20）。
  static const double _margin = 20;

  /// 缩放上限：minScale 的倍数。
  static const double _maxScaleFactor = 6;

  ui.Image? _image;
  String? _error;

  double _viewSize = 0;
  double _scale = 1;
  double _minScale = 1;
  double _maxScale = 6;
  Offset _offset = Offset.zero;

  // 手势增量记录：Flutter 的 onScaleUpdate 给的是相对手势开始的累计值，
  // 这里记录上一帧的 scale/focal，换算成增量后连续应用（缩放锚定焦点 + 平移）。
  double _lastGestureScale = 1;
  Offset _lastFocal = Offset.zero;

  @override
  void initState() {
    super.initState();
    _load();
  }

  /// 解码原图。长边降到 1080 再解：现场照片动辄 12MP，全量解码慢且占内存；
  /// 输出只有 256px，1080 源精度已远超需要。
  Future<void> _load() async {
    try {
      final codec = await ui.instantiateImageCodec(
        widget.sourceBytes,
        targetWidth: 1080,
      );
      final frame = await codec.getNextFrame();
      if (!mounted) return;
      setState(() => _image = frame.image);
    } catch (_) {
      if (!mounted) return;
      setState(() => _error = '图片无法解码，换一张试试。');
    }
  }

  // ------------------------------------------------------------------
  // 几何
  // ------------------------------------------------------------------

  double get _cropDiameter => _viewSize - _margin * 2;

  /// 首帧拿到视图尺寸后初始化几何（幂等：同一尺寸跳过）。
  void _initFor(double viewSize) {
    final img = _image;
    if (img == null || _viewSize == viewSize) return;
    _viewSize = viewSize;
    _minScale = _cropDiameter / (img.width < img.height ? img.width : img.height);
    _maxScale = _minScale * _maxScaleFactor;
    _scale = _minScale * 1.05; // 初始略放大，打开即可直接拖
    final center = Offset(viewSize / 2, viewSize / 2);
    _offset = Offset(
        center.dx - img.width * _scale / 2, center.dy - img.height * _scale / 2);
    _offset = _clampOffset(_offset, _scale);
  }

  /// 图片必须覆盖裁剪圆：偏移钳在"圆右缘 − 图宽"到"圆左缘"之间。
  Offset _clampOffset(Offset o, double scale) {
    final img = _image;
    if (img == null || _viewSize == 0) return o;
    final center = _viewSize / 2;
    final half = _cropDiameter / 2;
    final dx = o.dx.clamp(center + half - img.width * scale, center - half);
    final dy = o.dy.clamp(center + half - img.height * scale, center - half);
    return Offset(dx, dy);
  }

  /// 以圆心为锚缩放（滑条走这里；手势缩放锚定手指焦点）。
  void _zoomAtCenter(double newScale) {
    final clamped = newScale.clamp(_minScale, _maxScale);
    final center = Offset(_viewSize / 2, _viewSize / 2);
    final p = (center - _offset) / _scale; // 圆心对应的显示坐标点
    setState(() {
      _offset = _clampOffset(center - p * clamped, clamped);
      _scale = clamped;
    });
  }

  // ------------------------------------------------------------------
  // 手势
  // ------------------------------------------------------------------

  void _onScaleStart(ScaleStartDetails details) {
    // ScaleStartDetails 没有 scale：手势开始时累计倍数恒为 1，第一帧 update 前
    // 任何 update 结果都视为无缩放增量。
    _lastGestureScale = 1;
    _lastFocal = details.localFocalPoint;
  }

  void _onScaleUpdate(ScaleUpdateDetails details) {
    if (_image == null || _viewSize == 0) return;
    final scaleDelta =
        _lastGestureScale == 0 ? 1.0 : details.scale / _lastGestureScale;
    final focal = details.localFocalPoint;
    final newScale = (_scale * scaleDelta).clamp(_minScale, _maxScale);
    // 1) 以手势焦点为锚缩放（焦点下的图像点不动）；
    // 2) 补上焦点位移（单指拖动就是纯平移）。
    var offset = focal - (focal - _offset) * (newScale / _scale);
    offset = offset + (focal - _lastFocal);
    setState(() {
      _offset = _clampOffset(offset, newScale);
      _scale = newScale;
      _lastGestureScale = details.scale;
      _lastFocal = focal;
    });
  }

  // ------------------------------------------------------------------
  // 确认导出
  // ------------------------------------------------------------------

  Future<void> _confirm() async {
    final img = _image;
    if (img == null || _viewSize == 0) return;

    // 圆内接正方形（画布坐标）→ 原图坐标；覆盖约束生效时必然在图内，仍防御性钳制。
    final center = Offset(_viewSize / 2, _viewSize / 2);
    final half = _cropDiameter / 2;
    final srcX = ((center.dx - half - _offset.dx) / _scale)
        .clamp(0.0, (img.width - 1).toDouble()).toDouble();
    final srcY = ((center.dy - half - _offset.dy) / _scale)
        .clamp(0.0, (img.height - 1).toDouble()).toDouble();
    final maxSize = math.min(img.width - srcX, img.height - srcY).toDouble();
    final srcSize =
        (_cropDiameter / _scale).clamp(1.0, math.max(1.0, maxSize)).toDouble();

    // 源矩形 → 256×256 一步缩放导出 PNG。
    final recorder = ui.PictureRecorder();
    Canvas(recorder).drawImageRect(
        img,
        Rect.fromLTWH(srcX, srcY, srcSize, srcSize),
        Rect.fromLTWH(0, 0, _outputEdge, _outputEdge),
        Paint()..filterQuality = FilterQuality.high);
    final picture = recorder.endRecording();
    final output = await picture.toImage(_outputEdge.round(), _outputEdge.round());
    final data = await output.toByteData(format: ui.ImageByteFormat.png);
    if (!mounted) return;
    Navigator.of(context).pop(data?.buffer.asUint8List());
  }

  @override
  Widget build(BuildContext context) {
    final p = context.palette;
    return Scaffold(
      appBar: AppBar(title: const Text('裁剪头像')),
      body: SafeArea(
        child: Column(
          children: [
            const Spacer(),
            // 裁剪画布：正方形视图，手势 + CustomPaint 同层。
            Padding(
              padding: const EdgeInsets.symmetric(horizontal: _margin),
              child: AspectRatio(
                aspectRatio: 1,
                child: LayoutBuilder(builder: (context, constraints) {
                  _initFor(constraints.maxWidth);
                  return GestureDetector(
                    onScaleStart: _onScaleStart,
                    onScaleUpdate: _onScaleUpdate,
                    child: ClipRRect(
                      borderRadius: BorderRadius.circular(14),
                      child: CustomPaint(
                        painter: _CropPainter(
                          image: _image,
                          scale: _scale,
                          offset: _offset,
                          viewSize: _viewSize,
                          well: p.well,
                        ),
                        child: const SizedBox.expand(),
                      ),
                    ),
                  );
                }),
              ),
            ),
            const Spacer(),
            // 缩放滑条：触屏捏合之外的无障碍兜底，锚定圆心。
            Padding(
              padding: const EdgeInsets.symmetric(horizontal: 28),
              child: Row(
                children: [
                  Icon(Icons.zoom_out, size: 16, color: p.muted),
                  Expanded(
                    child: Slider(
                      value: _scaleToSlider(_scale),
                      onChanged: _image == null
                          ? null
                          : (v) => _zoomAtCenter(_sliderToScale(v)),
                    ),
                  ),
                  Icon(Icons.zoom_in, size: 16, color: p.muted),
                ],
              ),
            ),
            Padding(
              padding:
                  const EdgeInsets.only(left: 28, right: 28, top: 6, bottom: 4),
              child: Text(
                '拖动调整位置，捏合或滑条调整大小；头像输出为 256×256 PNG。',
                style: TextStyle(fontSize: 10.5, color: p.faint),
                textAlign: TextAlign.center,
              ),
            ),
            Padding(
              padding: const EdgeInsets.fromLTRB(20, 10, 20, 16),
              child: Row(
                children: [
                  Expanded(
                    child: OutlinedButton(
                      onPressed: () => Navigator.of(context).pop(),
                      child: const Text('取消'),
                    ),
                  ),
                  const SizedBox(width: 12),
                  Expanded(
                    child: FilledButton(
                      onPressed: _image == null || _error != null ? null : _confirm,
                      child: const Text('确认裁剪'),
                    ),
                  ),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }

  // 滑条 ⇄ 缩放映射（指数：滑条线性、缩放呈几何级数，手感均匀）。
  double _sliderToScale(double v) => _minScale * math.pow(_maxScaleFactor, v / 100);

  double _scaleToSlider(double s) =>
      100 * math.log(s / _minScale) / math.log(_maxScaleFactor);
}

/// 裁剪画布：图片按 scale/offset 绘制 + 圆外压暗遮罩 + 白色圈线。
class _CropPainter extends CustomPainter {
  _CropPainter({
    required this.image,
    required this.scale,
    required this.offset,
    required this.viewSize,
    required this.well,
  });

  final ui.Image? image;
  final double scale;
  final Offset offset;
  final double viewSize;
  final Color well;

  @override
  void paint(Canvas canvas, Size size) {
    final diameter = viewSize - _AvatarCropScreenState._margin * 2;
    final center = Offset(viewSize / 2, viewSize / 2);
    canvas.drawRect(Offset.zero & size, Paint()..color = well);

    final img = image;
    if (img != null) {
      // drawImageRect：源=整张图，目标=按 scale 缩放后的位置与尺寸。
      canvas.drawImageRect(
        img,
        Rect.fromLTWH(0, 0, img.width.toDouble(), img.height.toDouble()),
        Rect.fromLTWH(offset.dx, offset.dy, img.width * scale, img.height * scale),
        Paint()..filterQuality = FilterQuality.medium,
      );
    }

    // 圆外压暗（QQ/微信裁剪观感）：整块矩形与圆做 difference。
    final mask = Path()
      ..fillType = PathFillType.evenOdd
      ..addRect(Offset.zero & size)
      ..addOval(Rect.fromCircle(center: center, radius: diameter / 2));
    canvas.drawPath(
        mask, Paint()..color = const Color(0x99000000));
    canvas.drawCircle(
      center,
      diameter / 2,
      Paint()
        ..color = const Color(0xE6FFFFFF)
        ..style = PaintingStyle.stroke
        ..strokeWidth = 1.2,
    );
  }

  @override
  bool shouldRepaint(_CropPainter oldDelegate) =>
      oldDelegate.image != image ||
      oldDelegate.scale != scale ||
      oldDelegate.offset != offset ||
      oldDelegate.viewSize != viewSize;
}
