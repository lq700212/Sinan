/// 应用版本（生成文件，勿手改）。
///
/// 唯一真源：仓库根 `version.props` 的 `MobileVersion` / `MobileBuildNumber`。
/// 改版本后运行 `python tools/sync_version.py`（`tools/build_release.py` 会自动调用）；
/// `pubspec.yaml` 的 `version:` 行与本文件由同一脚本生成，两处永远一致。
/// 手机端不发版号给用户看，但登录页和设置页必须显示同一个值，
/// 不允许两处各写一个对不上——桌面端 `AppInfo` 同一条纪律。
class AppInfo {
  const AppInfo._();

  static const String version = '0.1.0';
  static const String label = 'v$version';
  static const String productLabel = '司南 $label';
}
