import 'package:material_ui/material_ui.dart';

/// 司南设计 Token，与桌面端 `Themes/Sinan.Light.xaml` / `Sinan.Dark.xaml` 同源。
///
/// 只允许在这里定义色值；页面与组件一律通过 `context.palette` 取值，
/// 禁止出现 `Color(0xFF...)` 之类的硬编码，否则双端换肤必然分叉。
@immutable
class SinanPalette extends ThemeExtension<SinanPalette> {
  const SinanPalette({
    required this.bg,
    required this.panel,
    required this.cardTop,
    required this.cardBottom,
    required this.cardBorder,
    required this.cardHi,
    required this.fg,
    required this.muted,
    required this.faint,
    required this.primary,
    required this.primary2,
    required this.primaryDim,
    required this.onPrimary,
    required this.accent,
    required this.accentSoft,
    required this.ok,
    required this.okSoft,
    required this.warn,
    required this.warnSoft,
    required this.ng,
    required this.ngSoft,
    required this.info,
    required this.infoSoft,
    required this.well,
    required this.sepLine,
    required this.inputBg,
    required this.glassLine,
    required this.glassHi,
    required this.isDark,
  });

  final Color bg;
  final Color panel;
  final Color cardTop;
  final Color cardBottom;
  final Color cardBorder;
  final Color cardHi;
  final Color fg;
  final Color muted;
  final Color faint;
  final Color primary;
  final Color primary2;
  final Color primaryDim;
  final Color onPrimary;
  final Color accent;
  final Color accentSoft;
  final Color ok;
  final Color okSoft;
  final Color warn;
  final Color warnSoft;
  final Color ng;
  final Color ngSoft;
  final Color info;
  final Color infoSoft;
  final Color well;
  final Color sepLine;
  final Color inputBg;
  final Color glassLine;
  final Color glassHi;
  final bool isDark;

  /// 品牌渐变：按钮、主进度条、选中态。
  LinearGradient get primaryGradient => LinearGradient(
        begin: Alignment.centerLeft,
        end: Alignment.centerRight,
        colors: [primary, primary2],
      );

  /// 卡片玻璃底：上亮下暗，模拟桌面端 `Brush.GlassBg`。
  LinearGradient get cardGradient => LinearGradient(
        begin: Alignment.topLeft,
        end: Alignment.bottomRight,
        colors: [cardTop, cardBottom],
      );

  static const light = SinanPalette(
    bg: Color(0xFFF5F5F7),
    panel: Color(0xFFFFFFFF),
    cardTop: Color(0xF2FFFFFF),
    cardBottom: Color(0xE8F5F5F7),
    cardBorder: Color(0xFFD2D2D7),
    cardHi: Color(0xFAFFFFFF),
    fg: Color(0xFF1D1D1F),
    muted: Color(0xFF636368),
    faint: Color(0xFF8E8E93),
    primary: Color(0xFF0071E3),
    primary2: Color(0xFF0A84FF),
    primaryDim: Color(0x1A0071E3),
    onPrimary: Color(0xFFFFFFFF),
    accent: Color(0xFF5E5CE6),
    accentSoft: Color(0x1F5E5CE6),
    ok: Color(0xFF248A3D),
    okSoft: Color(0x1F248A3D),
    warn: Color(0xFFB25000),
    warnSoft: Color(0x1FB25000),
    ng: Color(0xFFD70015),
    ngSoft: Color(0x1FD70015),
    info: Color(0xFF0071E3),
    infoSoft: Color(0x1A0071E3),
    well: Color(0xFFF2F2F7),
    sepLine: Color(0xB3D2D2D7),
    inputBg: Color(0xFFFFFFFF),
    glassLine: Color(0xF2FFFFFF),
    glassHi: Color(0xFCFFFFFF),
    isDark: false,
  );

  static const dark = SinanPalette(
    bg: Color(0xFF0B0B0D),
    panel: Color(0xFF1C1C1E),
    cardTop: Color(0xF21C1C1E),
    cardBottom: Color(0xEB161618),
    cardBorder: Color(0xFF2C2C2E),
    cardHi: Color(0x1FFFFFFF),
    fg: Color(0xFFF5F5F7),
    muted: Color(0xFF98989D),
    faint: Color(0xFF7E7E84),
    primary: Color(0xFF0A84FF),
    primary2: Color(0xFF409CFF),
    primaryDim: Color(0x330A84FF),
    onPrimary: Color(0xFFFFFFFF),
    accent: Color(0xFF7D7AFF),
    accentSoft: Color(0x267D7AFF),
    ok: Color(0xFF30D158),
    okSoft: Color(0x2630D158),
    warn: Color(0xFFFF9F0A),
    warnSoft: Color(0x26FF9F0A),
    ng: Color(0xFFFF453A),
    ngSoft: Color(0x26FF453A),
    info: Color(0xFF0A84FF),
    infoSoft: Color(0x330A84FF),
    well: Color(0x0AFFFFFF),
    sepLine: Color(0x1AFFFFFF),
    inputBg: Color(0xFF1C1C1E),
    glassLine: Color(0x1FFFFFFF),
    glassHi: Color(0x1FFFFFFF),
    isDark: true,
  );

  @override
  SinanPalette copyWith({
    Color? bg,
    Color? panel,
    Color? cardTop,
    Color? cardBottom,
    Color? cardBorder,
    Color? cardHi,
    Color? fg,
    Color? muted,
    Color? faint,
    Color? primary,
    Color? primary2,
    Color? primaryDim,
    Color? onPrimary,
    Color? accent,
    Color? accentSoft,
    Color? ok,
    Color? okSoft,
    Color? warn,
    Color? warnSoft,
    Color? ng,
    Color? ngSoft,
    Color? info,
    Color? infoSoft,
    Color? well,
    Color? sepLine,
    Color? inputBg,
    Color? glassLine,
    Color? glassHi,
    bool? isDark,
  }) {
    return SinanPalette(
      bg: bg ?? this.bg,
      panel: panel ?? this.panel,
      cardTop: cardTop ?? this.cardTop,
      cardBottom: cardBottom ?? this.cardBottom,
      cardBorder: cardBorder ?? this.cardBorder,
      cardHi: cardHi ?? this.cardHi,
      fg: fg ?? this.fg,
      muted: muted ?? this.muted,
      faint: faint ?? this.faint,
      primary: primary ?? this.primary,
      primary2: primary2 ?? this.primary2,
      primaryDim: primaryDim ?? this.primaryDim,
      onPrimary: onPrimary ?? this.onPrimary,
      accent: accent ?? this.accent,
      accentSoft: accentSoft ?? this.accentSoft,
      ok: ok ?? this.ok,
      okSoft: okSoft ?? this.okSoft,
      warn: warn ?? this.warn,
      warnSoft: warnSoft ?? this.warnSoft,
      ng: ng ?? this.ng,
      ngSoft: ngSoft ?? this.ngSoft,
      info: info ?? this.info,
      infoSoft: infoSoft ?? this.infoSoft,
      well: well ?? this.well,
      sepLine: sepLine ?? this.sepLine,
      inputBg: inputBg ?? this.inputBg,
      glassLine: glassLine ?? this.glassLine,
      glassHi: glassHi ?? this.glassHi,
      isDark: isDark ?? this.isDark,
    );
  }

  @override
  SinanPalette lerp(ThemeExtension<SinanPalette>? other, double t) {
    if (other is! SinanPalette) return this;
    return t < 0.5 ? this : other;
  }

  static SinanPalette of(BuildContext context) =>
      Theme.of(context).extension<SinanPalette>() ??
      (Theme.of(context).brightness == Brightness.dark ? dark : light);
}

extension SinanPaletteAccess on BuildContext {
  SinanPalette get palette => SinanPalette.of(this);
}
