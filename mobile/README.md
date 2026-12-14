# 司南 · 现场端（Flutter）

安装调试问题闭环系统的 Android 现场端，支持多个总项目并在其间切换。桌面端（`../desktop/`）是唯一主库，
本端是**离线副本 + 待传队列**：现场先写本机 SQLite，联网后按 outbox 补传。

## 环境

- Flutter 3.50 / Dart 3.14
- Android SDK 36（`flutter doctor` 可检查）
- 依赖：`sqflite`、`path_provider`、`shared_preferences`、`image_picker`、`flutter_localizations`

## 版本兼容（从 v0.0.1 起）

| 项 | 值 | 口径 |
|---|---|---|
| 手机端版本 | `0.1.2+19` | 与桌面端各自独立升版，默认只动第三位；唯一真源是根 `version.props`，`pubspec.yaml` / `lib/app_info.dart` 由 `tools/sync_version.py` 生成 |
| Android 最低 | API 24 / Android 7.0 | `minSdk`，Flutter 3.50 引擎下限，主流现场手机都能装 |
| Android 目标 | API 36 / Android 16 | `targetSdk`，行为适配目标，**不是装机上限** |
| Android 编译 | API 36 | `compileSdk`，与 Flutter 引擎一致 |
| iOS 最低 | 15.0 | `IPHONEOS_DEPLOYMENT_TARGET`，iPhone 6s 及以后 |

- **Android 没有 `maxSdk`**：`<uses-sdk android:maxSdkVersion>` 是 Android 1.x 时代的历史字段，
  早已废弃且 Google Play 不认；能装到哪一版由设备厂商的系统版本决定，App 侧只声明
  `minSdk`（下限）和 `targetSdk`（适配到哪一版）。
- **iOS 也没有“最高版本”**：只有 deployment target 当下限，上限由 iOS 版本与硬件能力决定；
  如需限制硬件能力（例如必须带相机），用 `UIRequiredDeviceCapabilities`，不是版本号。
- 三个 Android SDK 值显式写在 `android/app/build.gradle.kts`，没有沿用 `flutter.minSdkVersion`
  默认值——避免 Flutter 升级时默认值漂移，悄悄抬高最低版本把现场旧机踢出安装范围。
- 局域网同步走 `http://<IP>:5180`（无 TLS）：Android 9+ 要 `usesCleartextTraffic`，
  iOS 要 `NSAllowsLocalNetworking` + `NSLocalNetworkUsageDescription`，两个清单都已配好。

## 构建

```powershell
# 国内镜像（可选，本机网络下必需）
$env:FLUTTER_STORAGE_BASE_URL = 'https://storage.flutter-io.cn'
$env:PUB_HOSTED_URL = 'https://pub.flutter-io.cn'

flutter pub get
flutter test          # 纯规则回归，58 条
flutter analyze       # 应为 0 issue

# 开发调试包（体积大，不用于分发）
flutter build apk --debug
```

**发版包（推荐）**：在仓库根目录执行一键脚本，产物自动改成中文名并做签名/版本校验：

```powershell
python tools/build_release.py --mobile-only
```

输出 `dist/司南_0.1.2.apk`（universal）、`dist/司南_0.1.2_arm64-v8a.apk`、
`dist/司南_0.1.2_armeabi-v7a.apk` 与 `dist/SHA256SUMS.txt`。脚本会跑 `flutter test`、
用 `aapt dump badging` 核对 versionName/versionCode、用 `apksigner` 核对 v2+v3 签名；
任何一项不符直接失败，不会留下错包。Android Studio 手动构建仍可用
`flutter build apk --release --split-per-abi`。

`image_picker` 必须用官方源安装：镜像缺 `image_picker_android`，会解析失败。
`flutter pub get` 前去掉 `PUB_HOSTED_URL` / `FLUTTER_STORAGE_BASE_URL` 两个环境变量即可。

Gradle 已配置腾讯云镜像，Maven 已配置阿里云镜像，见
`android/gradle/wrapper/gradle-wrapper.properties` 与 `android/settings.gradle.kts`。
iOS 工程保留但本机无法构建（需 macOS）。

### 包体积口径（v0.0.6 起）

| 产物 | 体积 | 说明 |
|---|---|---|
| `app-debug.apk` | 约 86 MB | 开发调试用：三套 ABI + JIT 引擎 + 调试符号，**不要拿去现场装**（优化前 184MB） |
| `app-release.apk` | 约 24.6 MB | 通用发布包：仍含三套 ABI，只用于归档/兜底（单独执行 `flutter build apk --release`） |
| `app-arm64-v8a-release.apk` | 约 8.8 MB | **现场首选**：Android 7+ 的主流 64 位手机 |
| `app-armeabi-v7a-release.apk` | 约 8.5 MB | 32 位老机型兜底 |

体积来自三处收紧，改构建配置前先读 `android/app/build.gradle.kts` 里的注释：

- `--split-per-abi`：每个 APK 只带一套 `libflutter.so` / `libapp.so`，不再三套全塞；
- `jniLibs.useLegacyPackaging = true`：APK 内 `.so` 压缩存储（安装时系统解压），
  压缩后原生库体积约减半；
- `androidResources.localeFilters = ["zh", "en"]`：裁掉 AndroidX 自带的几十种语言资源。

`flutter build apk --split-per-abi` 会按 ABI 自动给 `versionCode` 加偏移
（arm64 为 `2000 + 版本号`，armv7 为 `1000 + 版本号`），这是 Flutter 的正常行为，
`versionName` 仍是 `pubspec.yaml` 里的值。

## 图标

启动器图标与 App 内 splash / 顶栏的 `BrandMark` **同一枚图形、同一套几何**：
圆形系统蓝地盘 `#0071E3` + 白色 45% 地盘环（半径 36 / 线宽 5）+ 绕中心 −38° 的磁勺
（勺头 r15 + 上宽下尖柄，与 `docs/branding/logo-2-ladle.svg` 同源）。
- 五档 legacy 位图 `android/app/src/main/res/mipmap-*/ic_launcher.png`
  （48/72/96/144/192，圆外透明），给 Android 7.x 与部分启动器兜底；
- 自适应图标 `mipmap-anydpi-v26/ic_launcher.xml`：橙色底 + 矢量前景
  `drawable/ic_launcher_foreground.xml`（Android 8+，含 Android 12 系统启动画面）。

改图标时以 `mobile/lib/widgets/brand_mark.dart` 的绘制几何为准，三处同源一起改：
原生矢量前景、五档 PNG、Flutter `BrandMark`（`docs/branding/logo-2-ladle.svg` 保留为
最初设计稿，圆角方块渐变版不再用于启动器）。

## 目录

```
lib/
├── main.dart              ← 应用根：主题、登录态、语言
├── app_info.dart          ← 版本号唯一来源（与 pubspec 一致）
├── theme/
│   ├── tokens.dart        ← SinanPalette 明/暗 Token（唯一色值来源）
│   └── app_theme.dart     ← ThemeData
├── models/
│   ├── issue.dart         ← 问题 / 阶段 / 状态
│   ├── attachment.dart    ← 附件（本机文件 + 同步状态）
│   └── rules.dart         ← 日期解析、状态推导、倒挂、逾期、归组、我的待办
├── data/
│   ├── local_db.dart      ← sqflite 建表（v3：附件 / outbox.base_version / sync_meta / conflicts）+ 首启种子
│   ├── attachment_store.dart ← 拍照/相册、压缩落盘（attachments/{issueId}/）
│   ├── sync_client.dart   ← 局域网同步客户端（ping / 配对 / 上行 / 下行 / 照片上传）
│   └── issue_repository.dart ← 查询、新建、附件、outbox、冲突、机台聚合
├── state/app_state.dart   ← 会话、主题、列表、统计、待传条数
├── widgets/
│   ├── common.dart        ← 玻璃卡片、Chip、阶段点、KPI、空状态
│   └── photo_tile.dart    ← 照片缩略图（缺失文件给明确占位，不伪装）
└── screens/
    ├── login_screen.dart      ← 工号登录（离线可用）
    ├── shell_screen.dart      ← 五槽底栏：待办 / 项目 / ＋ / 台账 / 同步
    ├── home_todo_screen.dart  ← 我的阶段任务、风险 Top3、扫码/拍照入口
    ├── project_list_screen.dart ← 当前总项目 + 切换入口 + 分项目卡 + 最近照片
    ├── subproject_screen.dart ← 分项目内按机台分组问题
    ├── issue_list_screen.dart ← 台账：搜索 / 筛选 / 倒挂逾期
    ├── issue_detail_screen.dart ← 详情、阶段推进、评论、真实附件 + 拍照
    ├── new_issue_screen.dart  ← 新建问题（离线落库 + 进 outbox）
    ├── machine_select_screen.dart ← 扫码 / 手输机台 + 最近机台
    ├── machine_scan_screen.dart ← 扫机台标签条码/二维码，提取机台号
    ├── pair_scan_screen.dart  ← 扫桌面端配对二维码
    ├── sync_screen.dart       ← 扫码配对 / 立即同步 / 冲突二选一 / 待传队列
    ├── photo_viewer_screen.dart ← 全屏看大图（左右切换 + 双指缩放）
    └── settings_screen.dart   ← 主题、账号、版本信息
```

## 数据口径

- 与桌面端同一份种子：`assets/seed/issues.seed.json`（36 条 / 31 台，虚构数据）。
- 日期双字段：`due_raw` 存原文，`due_date` 由原文解析；`/`、`已下图`、空白不参与逾期。
- 阶段状态：`not_started` / `in_progress` / `done` / `na`；问题状态由四阶段推导。
- 新建问题：责任阶段初始为 `in_progress`（选了阶段就代表正在做，即使责任人/日期未填），
  序号用 `L001` 占位，同步后由桌面主库重编号。
- 单机台号归组：`{项目号}101–{项目号}199` → 01，`…2xx` → 02，`…3xx` → 03；位数或前缀异常留“待确认”。
- 多总项目：项目字典由桌面端下发，手机端只读；当前项目存 `sync_meta.current_project_id`，
  台账/统计/新建/照片横条全部按当前项目过滤。
- 演示照片为占位值（12 张 / 6 条），汇总卡片标注“演示”，不冒充真实附件。

## 当前边界

- 移动端暂不直接解析 Excel（`.xls/.xlsx` 由桌面端处理）。
- 局域网同步已实现、待现场联调：与桌面端同一 WiFi，在「同步中心」扫桌面端
  顶栏手机图标弹出的配对二维码（也可手输地址 `http://192.168.0.89:5180` 和
  6 位一次性码），之后按 outbox 上行、按游标下行；冲突必须人工选择
  「保留手机 / 保留桌面」，界面只显示真实结果，不伪造连接成功。
- 拍照/相册已接入 `image_picker`（长边 1600px、质量 82）；选机台可扫机台标签的
  条码/二维码，识别 `{项目号}+3 位序号` 后直接带回，没有标签仍可手输。
- 附件存本机 `attachments/{issueId}/{uuid}.jpg`，同步时按 outbox 逐张上传；
  桌面端按 `attachmentId` 幂等归档。
- 登录态不持久化：每次冷启动都要输工号密码（共享现场设备的默认口径）。
  密码框不预填，debug 包同样如此。
