<div align="center">

# 司南 · Sinan

**设备安装调试期的现场问题闭环系统：一份数据，双端记录，原表能进能出。**

![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white)
![WPF](https://img.shields.io/badge/WPF-Windows-0078D4?logo=windows&logoColor=white)
![Flutter](https://img.shields.io/badge/Flutter-Dart%203.14-02569B?logo=flutter&logoColor=white)
![SQLite](https://img.shields.io/badge/SQLite-WAL-003B57?logo=sqlite&logoColor=white)
![Excel](https://img.shields.io/badge/Excel-.xls%20%2B%20.xlsx-217346?logo=microsoftexcel&logoColor=white)
![Version](https://img.shields.io/badge/version-v0.1.13-0071E3)

</div>

---

## 这是什么

设备安装调试现场，问题散在微信、纸质单、和几十个 Excel 副本里。谁在改、改到哪一步、哪条已经逾期，没人说得清。

**司南**把这件事收进一套软件：总项目 → 分项目 → 机台 → 问题 → 四阶段推进，每条问题都有责任人和计划时间，倒挂与逾期自动标红。现场用手机拍照记录，办公室用桌面端排期、追踪、导出；客户发来的原表能直接导入，导出的文件也能原样还原回去。

首个落地项目为 **P7391**（虚构编号）；系统支持同时维护多个总项目并在其间切换。

> **演示数据声明**：仓库内全部项目号、机台号、人员、问题标题、解决措施均为随机生成的虚构数据，**不含任何真实客户信息**。设计稿与截图里的照片是占位图并标注"演示"。

## 两端一览

| 端 | 面向谁 | 技术栈 | 当前状态 |
| --- | --- | --- | --- |
| **桌面端** | 办公室：排期、追踪、Excel 导入导出 | WPF · .NET 10 · SQLite 主库 | 可用：10 个业务页面 + 13 个弹窗 |
| **手机端（现场端）** | 现场：拍照记录、推进阶段、离线待传 | Flutter · Android 7.0+ | Android 可构建可用；iOS 仅设计支持 |

两端共用同一份数据模型与种子数据，桌面端是唯一主库，手机端是离线副本 + 待传队列。

界面统一采用 Apple 式「**C 清透系统 · 精致玻璃态**」单方案：中性灰阶 + 系统蓝（亮 `#0071E3` / 暗 `#0A84FF`），
全量 24×24 线性图标（`GlyphIcon` / `Sinan.Icons.xaml`，手机端 Material 图标走同一套 Token），
弹窗标题栏系统蓝渐变 + 白色填充图标，品牌标为系统蓝磁勺（`docs/branding/logo-2-ladle.svg` 同源）；明暗双主题齐全。

## 界面速览

### 桌面端

| 项目总览 · 浅色 | 项目总览 · 深色 |
| --- | --- |
| ![](docs/images/02_overview.png) | ![](docs/images/08_overview_dark.png) |

| 工作台：今天必须看的一件事 | 问题台账：倒挂优先排序 |
| --- | --- |
| ![](docs/images/03_dashboard.png) | ![](docs/images/04_issues.png) |

| 问题详情：四阶段逐段填 | 统计报表：口径全部实时算 |
| --- | --- |
| ![](docs/images/05_detail.png) | ![](docs/images/06_report.png) |

| 分项目 · 设备问题预览 | 数据交换：导入预览 / 导出三版式 |
| --- | --- |
| ![](docs/images/10_subproject.png) | ![](docs/images/07_exchange.png) |

| 新建问题（弹窗） | 开始导出（弹窗） |
| --- | --- |
| ![](docs/images/12_dialog_new.png) | ![](docs/images/13_dialog_export.png) |

| 手机扫码配对（弹窗） | |
| --- | --- |
| ![](docs/images/16_dialog_pair.png) | |

| 登录 | 系统设置 |
| --- | --- |
| ![](docs/images/01_login.png) | ![](docs/images/11_settings.png) |

| 问题详情 · 深色 | 分项目 · 深色 |
| --- | --- |
| ![](docs/images/14_detail_dark.png) | ![](docs/images/15_subproject_dark.png) |

| 问题台账 · 深色 | |
| --- | --- |
| ![](docs/images/09_issues_dark.png) | |

### 手机端

<p align="center">
  <img src="docs/images/mobile/01_login.png" width="200" alt="现场登录">
  <img src="docs/images/mobile/02_todo.png" width="200" alt="我的待办">
  <img src="docs/images/mobile/03_projects.png" width="200" alt="分项目">
  <img src="docs/images/mobile/04_issues.png" width="200" alt="问题台账">
</p>
<p align="center">
  <img src="docs/images/mobile/06_detail.png" width="200" alt="问题详情">
  <img src="docs/images/mobile/07_new.png" width="200" alt="新建问题">
  <img src="docs/images/mobile/05_sync.png" width="200" alt="本机待传">
  <img src="docs/images/mobile/08_machine_scan.png" width="200" alt="扫码选机台">
</p>
<p align="center">
  <img src="docs/images/mobile/09_settings.png" width="200" alt="系统设置">
  <img src="docs/images/mobile/10_todo_dark.png" width="200" alt="我的待办 · 暗色">
</p>

> 手机端截图为 Android 模拟器渲染（1080×2400），账号与数据均为演示值；iOS 构建需 macOS，暂无实机截图。

## 系统级能力（两端共用）

**一套数据模型**

桌面端 WPF 是主库，手机端 Flutter 是离线副本。两端共用同一份 SQLite DDL 与同一份 36 条种子数据，字段语义不会各写一套。

**多总项目与切换**

一套库可以同时维护多个总项目（`P7391`、`P7392`…）。桌面端在总览头卡的"切换项目"里新建或点选，新建时自动带 `01/02/03` 三个分项目；手机端在项目页顶部同样可切换。选择会被记住，重启回到上次项目；总览、台账、报表、导入导出、同步上行全部跟随当前项目，不会把 A 项目的问题写进 B 项目。新总项目由桌面端创建，手机端同步后可见。

**四阶段推进带审计**

方案确定 → 设计下图 → 物料准备 → 装配调试，逐段填责任人与计划。改计划日必须写变更原因，字段级 old/new 全部留痕。状态机自动推导，也允许人工覆盖，覆盖同样留痕。

**统计只认数据库**

逾期、倒挂、阶段填写率、责任人负载全部实时算，页面不写死结果值；手机上同样只读本地库，不展示假数字。

## 桌面端

**Excel 无损往返**

每个可能被人工改写的字段同时存语义值和原文。`due_date` 用于逾期计算，`due_raw` 用于原样导出——原表里写 `11.5`，导出还是 `11.5`，不会被"规范化"成 `2026-11-05`。`/`（不适用）与空白（未填）在数据库、统计、导出中始终区分。同时支持 `.xls` 与 `.xlsx`。

**导入前先看清，冲突逐条决策**

导入不是"选个文件就写库"。解析完先给预览：将写入几条、按 ID 更新几条、几条倒挂、几条是文本计划、几台机台号异常。同 ID 已存在且两边都改过的行算冲突，逐条显示"系统值 vs 原表值"，由人决定用哪边——不做全局开关静默丢数据。

**导出三种版式**

客户原表版式（三行表头、两级列组、列宽冻结，回给客户用）、标准明细（一行一条，四阶段拆独立列）、统计汇总（总览 + 责任人负载 + 阶段填写率 + 倒挂清单）。范围可按全部 / 仅倒挂 / 仅逾期 / 有照片筛选。

**主库与附件归档**

桌面端是唯一主库，负责建库、迁移、附件归档与导出。照片按 `attachments/{issueId}/` 存放，导出 ZIP 同时生成 `manifest.csv`；删除问题只写 `deleted_at`，不物理删附件。

**时间管理（v0.1.1 新增）**

新建问题时记录"实际开始/结束时间"（点击输入框弹出日历 + 时钟表盘，选完小时自动切分钟）：开始默认当前时刻，结束可留空；问题关闭且结束为空时自动补当前时刻。详情页按 `结束 − 开始` 展示实际耗时，进行中的问题显示"已用多久"。该口径只作展示，逾期统计仍只认阶段计划日 `due_date`。

## 手机端

**离线优先，先记后传**

没有网络也能记录：新建问题、推进阶段、拍照全部先落本机 SQLite，同时写入 outbox 待传队列。同步页展示真实队列与真实结果：配对后按队列补传，冲突逐条让人工选择，不伪造"已同步 / 已连接"。

新建问题用系统日期 + 时间选择器记下实际开始/结束时间（结束可留空），详情页展示实际耗时；数据随问题一起上行，桌面端收下同一份值。

**拍照与看图**

现场拍照压缩到长边 1600px、单张 ≤2MB，按 `attachments/{issueId}/{uuid}.jpg` 落盘；详情页可直接查看，看图器支持左右切换与双指缩放。

**我的待办**

按"我负责的阶段 + 倒挂 + 逾期"排序，打开手机先看今天该做什么，不用在 36 条全量台账里翻。

**机台选择与扫码**

机台标签上的条码/二维码可直接扫：识别 `{项目号}+3 位序号` 后带回新建页；
没有标签时用"手输机台号 + 全部机台列表"兜底。扫到非本项目的码只提示、不误填。

**明暗双主题**

与桌面端同一套语义 Token（清透系统 · 精致玻璃态：Apple 式中性灰 + 系统蓝），现场强光与夜间都能看清。

## 账号与权限

新装库只有两个内置账号（台账为空；演示数据可在"系统设置 → 数据与备份"手动注入），
登录页支持注册新账号（昵称与可选头像，选图后先经 QQ/微信式圆形裁剪，注册后可随时修改）：

| 账号 | 角色 | 说明 |
| --- | --- | --- |
| `admin` | 管理员 | 内置管理员，日常管理 + 人员与设置管理 |
| `dev` | 开发者 | 开发者后门账号（最高权限），不对现场用户开放 |
| （注册） | 工程师 | 登录页"注册新账号"，写入桌面主库并同步到手机端 |

> 内置账号口令为初始值，首次登录后请在账号菜单"修改密码"中修改。
> `engineer` 演示账号已移除；老库升级时自动停用，历史记录不受影响。
>
> **登录体验**：桌面端登录页默认回填上次工号，可勾选「记住密码」（Windows DPAPI
> 加密存本机，仅当前电脑账户可解密，换机/换账户自动回落手动输入）；手机端登录后
> 自动保持登录态，冷启动直接进主壳，只有主动退出、改密或账号停用才需要重新输入。
> 两端都不保存明文密码。

## 架构

```mermaid
graph LR
    subgraph 桌面端["桌面端 · Windows"]
        A1[WPF MVVM 界面]
        A2[SQLite 主库]
        A3[Excel 通道 NPOI]
        A1 --> A2
        A1 --> A3
        A3 --> A2
    end

    subgraph 手机端["手机端 · Android"]
        B1[Flutter 界面]
        B2[本地 SQLite 副本]
        B3[outbox 待传队列]
        B1 --> B2
        B2 --> B3
    end

    subgraph 共享["共享契约 · 唯一真源"]
        C1[schema.sql]
        C2[36 条种子 JSON]
    end

    C1 -.-> A2
    C1 -.-> B2
    C2 -.-> A2
    C2 -.-> B2
    A3 <-.->|Excel 原表往返| D[(客户原表)]
```

- **桌面端是唯一主库**，不做双主库双向合并；手机端是离线副本 + 待传队列。
- **跨端共享只放在 `shared/`**：数据库 DDL、种子、同步契约。两端互不引用对方源码。
- **通用 WPF 控件回写公司复用库** `Kaleidoscope.UI`（git submodule），司南只升级子模块指针。

## 目录结构

```text
Sinan/
├── AGENTS.md                  ← 总纲：数据模型、业务口径、跨端铁律、脱敏
├── version.props              ← 双端版本号唯一真源（桌面/手机各自独立）
├── desktop/                   ← ① Windows 桌面端（WPF 解决方案根）
│   ├── AGENTS.md              ← 桌面端细则：MVVM、界面、Excel、构建
│   ├── Sinan.sln
│   ├── src/
│   │   ├── Sinan.Core/        ← 领域模型、枚举、纯规则（无 UI / 无数据库）
│   │   ├── Sinan.Data/        ← SQLite 仓储、种子、Excel 通道
│   │   └── Sinan.App/         ← WPF：Views / ViewModels / Services / Themes
│   ├── installer/             ← Inno Setup 安装包脚本 + 品牌向导图
│   ├── tests/Sinan.Tests/     ← xUnit 回归：仓储、Excel 往返、统计口径、离屏渲染
│   └── ThirdParty/            ← Windows 专用依赖
│       └── Kaleidoscope/      ← 公司级 WPF 复用库（git submodule）
├── mobile/                    ← ② 手机端（Flutter 工程根）
│   ├── AGENTS.md              ← 手机端细则：兼容口径、页面、outbox、构建
│   ├── lib/                   ← 主题 Token / 页面 / 状态 / 数据层
│   ├── assets/seed/           ← 与桌面端同一份 36 条种子
│   ├── test/                  ← 日期 / 状态 / 归组 / 风险口径回归
│   └── android/               ← Flutter Android 宿主壳 + 启动器图标
├── shared/                    ← 双端共享契约（唯一真源）
│   ├── db/schema.sql          ← SQLite DDL（15 张表）
│   └── db/seed/               ← 36 条脱敏演示种子
├── docs/                      ← 设计稿、调研方案、品牌标、截图
│   ├── ui_design_mockups.html ← 双端设计稿（单文件、离线可开）
│   ├── 调研与方案.md
│   ├── branding/              ← 系统蓝磁勺品牌标源文件（SVG + 多尺寸图标）
│   └── images/                ← README 截图：桌面端平铺 + mobile/ 手机端
└── tools/
    ├── build_release.py       ← 一键发版：同步版本 → 测试 → 安装包/APK → 校验 → 中文命名
    ├── sync_version.py        ← 从 version.props 生成手机端 pubspec / app_info
    ├── desensitize_scan.py    ← 脱敏扫描
    ├── ui_smoke/              ← 后台静默 UI 冒烟：登录、逐页与弹窗截图、圆角自检
    └── mobile_e2e/            ← 手机端真机 UI 回归：adb + 无障碍树，15 条只读用例
```

> `source/`、`data/` 只用于本机真实资料自测，已在 `.gitignore` 中排除，不属于交付物，软件运行时也不读取。

## 技术基线

| 项 | 选型 |
| --- | --- |
| 桌面端 | .NET 10 + WPF（`net10.0-windows`），MVVM，自写最小 `ObservableObject` / `RelayCommand` |
| 手机端 | Flutter + Dart 3.14，MVVM，`sqflite` + `shared_preferences`（Android 可构建，iOS 仅设计支持） |
| 手机端兼容 | Android 7.0+（`minSdk` 24 / `targetSdk` 36）、iOS 15.0+；手机端版本 v0.1.2 |
| 数据库 | SQLite（WAL，单文件），`Microsoft.Data.Sqlite` 10.0；15 张表 |
| Excel | NPOI 2.7.3，同时支持 `.xls`（BIFF8）与 `.xlsx` |
| 复用库 | `Kaleidoscope.UI`：窗基类、标题栏、胶囊圆角控件、圆角自检 |
| 界面基准 | 桌面 1440×900（最小 1280×800），现场端 390×844；明暗双主题 |

## 构建与运行

### 桌面端

**发版 / 分发给别人用**（推荐，收件人无需装任何 .NET）：

```powershell
python tools/build_release.py --desktop-only   # 只打桌面安装包 + 绿色版
python tools/build_release.py                  # 双端一起出包（先同步版本、跑两端测试）
```

主交付是 `dist/司南_0.1.13_安装包.exe`——向导式安装（Inno Setup 6）：左侧品牌欢迎图、
可自选安装目录（默认 `Program Files\司南`）、默认勾选创建桌面快捷方式与开始菜单项，
装完可直接勾选运行司南；卸载会保留 `%LOCALAPPDATA%\Sinan` 下的现场数据。
同时产出 `dist/司南_0.1.13_win-x64.zip` 绿色版（自包含 .NET 运行时，解压即用、免安装，
约 80.7MB），现场排障或临时机器更方便。脚本同时刷新 `dist/SHA256SUMS.txt`。
直接拷贝 `bin\Debug` 目录是不行的：目标机器没装 .NET Desktop Runtime 时会弹
"You must install or update .NET to run this application"。
旧的 `desktop/publish.ps1` 保留为兼容入口，内部同样调用该脚本。

> 安装包需要本机装 Inno Setup 6（`ISCC.exe`）；发版脚本会自动从注册表定位，
> 也可用环境变量 `ISCC` 指定。欢迎页品牌图由 `python desktop/installer/make_assets.py` 生成。

版本号唯一真源是仓库根 `version.props`（桌面/手机各自独立）；桌面构建直接 Import，
手机端 `pubspec.yaml` 与 `lib/app_info.dart` 由 `python tools/sync_version.py` 生成，
发版脚本会自动同步，**不要手改生成物**。

开发环境从源码跑：

```powershell
# 还原 + 构建
dotnet build desktop/Sinan.sln -c Debug

# 运行
dotnet run --project desktop/src/Sinan.App/Sinan.App.csproj

# 回归（256 条）
dotnet test desktop/tests/Sinan.Tests/Sinan.Tests.csproj -c Debug

# 后台静默 UI 冒烟：登录 → 逐页/弹窗截图 → 圆角自检，不抢焦点
dotnet run --project tools/ui_smoke/UiSmoke.csproj -c Debug -- --launch --restart

# 端到端写入验证（新建 → 详情 → 删除），用独立临时库，不碰主库
dotnet run --project tools/ui_smoke/UiSmoke.csproj -c Debug -- --launch --restart `
  --no-pages --write-test --data-dir "$env:TEMP\sinan-e2e"
```

> 子模块首次拉取需要一并初始化：
> `git clone --recurse-submodules <repo-url>`，已克隆过的用 `git submodule update --init --recursive`。

### 手机端（Flutter）

```powershell
cd mobile
flutter pub get
flutter test          # 规则回归 58 条
flutter analyze       # 应为 0 issue

# 开发调试包（体积大，不用于分发）
flutter build apk --debug
```

**正式发版包（推荐，双端统一入口）**：

```powershell
python tools/build_release.py --mobile-only   # 只打 Android 包
python tools/build_release.py                 # 双端一起出包
```

产物统一落在仓库根 `dist/`，文件名用软件中文名 + 版本号：

| 文件 | 说明 |
|---|---|
| `司南_0.1.2.apk` | universal 单包（约 32.7MB）：一个包覆盖所有机型，微信/U 盘分享首选 |
| `司南_0.1.2_arm64-v8a.apk` | 现场首选（约 12.5MB）：Android 7+ 主流 64 位手机 |
| `司南_0.1.2_armeabi-v7a.apk` | 32 位老机型兜底（约 11.9MB） |
| `SHA256SUMS.txt` | 上述产物的 SHA-256，便于传输后校验 |

脚本会先跑 `flutter test`，再依次构建 universal 与 split 包，并自动用 `aapt` 复核
versionName/versionCode、用 `apksigner` 复核 v2+v3 签名；任何一项不符直接失败，不会
把错包留在 `dist/`。调试包与 Android Studio 手动构建仍按下面的原生命令。

**release 签名（重要）**：release 包只会用本机 `mobile/android/key.properties`
指向的正式证书签名（RSA 4096 / 100 年，v2+v3 方案）。该文件与
`mobile/android/keystore/sinan-release.jks` 都已 gitignore，**公开仓库不入库**。
换电脑首次构建前先放好这两样，否则 release 包不会回落到 debug 证书，而是产出
未签名、不可安装的 APK。证书丢失会导致现场已装手机无法覆盖升级，请离线备份
keystore 与密码。

> 旧版本（用 debug 证书签名的 v0.0.12 及更早）与新包签名不同，**升级前需先卸载旧包**；
> 之后的版本只要用同一份 keystore 打包，就能直接覆盖升级。

**安装失败 -9477 / 提示"未退出 Google 账号的设备重置后无法直接安装"**：
这是手机的 Google FRP（恢复出厂保护）拦截，**不是 APK 或签名问题**。
设备恢复出厂前登录过 Google 账号、重置时没有退出，系统会拒绝安装任何未知来源应用。
按提示打开"谷歌基础服务"→ 登录**重置前使用的那个 Google 账号**（需要海外网络）即可解除，
与司南的版本、签名无关。
Android 构建走国内镜像：Gradle 腾讯云、Maven 阿里云（已写入
`mobile/android/gradle/wrapper/gradle-wrapper.properties` 与 `settings.gradle.kts`）。
Flutter 资源与 pub 包建议设置 `FLUTTER_STORAGE_BASE_URL=https://storage.flutter-io.cn`、
`PUB_HOSTED_URL=https://pub.flutter-io.cn`。

### 手机端 UI 回归（真机/模拟器）

`flutter test` 只覆盖纯规则；界面改动另有一套 adb + `uiautomator` 的 UI 回归，装好
`app-debug.apk` 后即可跑，不需要重编译、不装第三方库：

```powershell
python tools/mobile_e2e/run.py --list                 # 列出 15 条用例
python tools/mobile_e2e/run.py --module smoke         # 登录 + 四页可达
python tools/mobile_e2e/run.py --module projects      # 多总项目 / 切换 / 空项目
python tools/mobile_e2e/run.py --module ledger        # 搜索 / 倒挂筛选 / 详情
python tools/mobile_e2e/run.py                        # 全部只读用例（约 3.5 分钟）
python tools/mobile_e2e/run.py --cold --module smoke  # 冷启动：有会话自动进主壳，无会话停登录页
```

用例只读、不写库；失败在 `tools/mobile_e2e/artifacts/` 留截图与 UI 树（已 gitignore）。
用法与新增用例见 `tools/mobile_e2e/README.md`。

### 运行时数据

不写入仓库，全部落在 `%LOCALAPPDATA%\Sinan`（可用环境变量 `SINAN_DATA_DIR` 覆盖）：

| 目录 | 内容 |
| --- | --- |
| `data\sinan.db` | 主库 |
| `attachments\` | 现场照片与附件 |
| `archive\` | 导入归档、导出产物 |
| `logs\` | 滚动文件日志 |

干净首启的种子规模：**36 条问题 / 31 台机台 / 144 条阶段 / 12 条演示附件 / 3 个分项目 / 2 个账号**。

## 当前进度

- [x] 需求澄清与方案调研：总项目 → 分项目 → 机台 → 问题 → 四阶段闭环
- [x] 双端 UI 设计稿：桌面 10 页 + 安卓 10 页 + 11 个弹窗（桌面 8 / 移动 3），单方案「清透系统 · 精致玻璃态」× 明暗双主题
- [x] 桌面端工程骨架：`Sinan.Core` / `Sinan.Data` / `Sinan.App`，`Kaleidoscope.UI` 子模块接入
- [x] 数据层：SQLite DDL（15 张表）、脱敏种子（36 条 / 31 台）、仓储、统计口径
- [x] 桌面端 10 个业务页面：登录 / 项目总览 / 分项目设备预览 / 工作台 / 问题台账 / 问题详情 / 数据交换 / 统计报表 / 系统设置 / 设备清单
- [x] 桌面端 13 个独立弹窗：新建问题 / 推进阶段 / 删除确认 / 查看照片 / 导入确认 / 导出确认 / 手机扫码配对 /
      新建项目 / 切换项目 / 修改密码 / 编辑资料 / 头像裁剪 / 提示确认
      （配对弹窗直接显示当前监听地址与一次性 6 位码，手机扫码即完成配对；分项目预览与设备清单为独立页面）
- [x] 界面视觉重设计（v0.1.12）：Apple 式「清透系统 · 精致玻璃态」单方案，中性灰阶 + 系统蓝（亮 `#0071E3` / 暗 `#0A84FF`）；
      全量 24×24 线性图标（桌面 `GlyphIcon` + `Sinan.Icons.xaml`，手机 Material 图标走同一套 Token），
      13 个弹窗标题栏系统蓝渐变 + 白色填充图标；品牌标改为系统蓝磁勺（桌面 `app.ico`、Android/iOS 图标、安装向导图同步）；
      README 界面速览全部截图与设计稿同步刷新，明暗双主题覆盖两端全部页面
- [x] Excel 无损通道：`.xls` + `.xlsx`，36 条往返 0 新增 0 更新，冲突逐条决策
- [x] 附件与演示照片：上传 / 查看 / 导出 ZIP + `manifest.csv`
- [x] 手机端全部页面：登录 / 待办 / 项目 / 分项目 / 台账 / 详情 / 新建 / 选机台 / 同步 / 拍照 / 照片查看 / 设置，
      五槽底栏 + 离线 SQLite + outbox 记账；拍照与相册已接入 `image_picker`
- [x] 手机端 Android 模拟器实机截图（10 张，`docs/images/mobile/`）：登录 / 待办 / 项目 / 台账 / 详情 / 新建 / 同步 / 扫码选机台 / 设置 / 待办暗色
- [x] 桌面端自动化回归 256 条（`desktop/tests/Sinan.Tests`：仓储 / 统计口径 / 日期解析 /
      Excel 三种版式往返 / 导入冲突 / 局域网同步配对与冲突 / 权限 + 6 页 × 明暗双主题离屏渲染）
- [x] 桌面端后台静默 UI 冒烟（`tools/ui_smoke`）：不抢焦点地登录、逐页截图、弹窗截图、圆角自检
- [x] 手机端真机 UI 回归（`tools/mobile_e2e`）：adb + 无障碍树，15 条只读用例覆盖登录 / 四页 /
      待办 / 多总项目与切换 / 台账搜索筛选详情 / 同步 / 设置 / 刷新 / 新建表单，按模块几十秒跑完
- [x] 手机端规则回归 58 条（`mobile/test`：日期 / 状态 / 归组 / 风险口径 / 本地账号与同步）
- [x] **局域网同步**：桌面端内嵌 Kestrel 配对服务（端口 5180，仅局域网），
      手机端扫桌面端生成的配对二维码（手输 6 位码保留兜底）+ Bearer 令牌；
      手机端按 outbox 上行（问题 / 阶段 / 状态 / 评论 / 照片）、按游标下行快照，
      冲突逐条人工选择"保留手机 / 保留桌面"
- [x] 现场端附件上传（拍照落本机后按 outbox 补传，桌面端按 `attachmentId` 幂等归档）
- [ ] iOS 构建（需 macOS）

## 关键设计

**双字段存储**：导出优先用原文，语义值只参与计算。

```sql
due_date  TEXT          -- 2026-11-05，用于逾期计算
due_raw   TEXT          -- "11.5" / "已下图" / "/"，用于原样导出
```

**机台号带后缀**：`{项目号}\d{3}(-\d)?`（如 `P7391106`、`P7392106`）。`P73913118` 属已知笔误，保留原文并归入"待确认"，**不静默改正**。

**软删除 + 审计**：问题删除只写 `deleted_at`，不物理删除；状态、责任人、计划时间变更写 `activity_log`，字段级 old/new。

**乐观锁**：所有可同步实体带 `version`，更新 `WHERE id=? AND version=?`，影响行数为 0 即判冲突。

## 已知限制

| 项 | 现状 |
| --- | --- |
| 局域网同步 | 已实现，待现场多机联调。桌面端监听 5180（仅局域网），手机端扫桌面端二维码配对（手输 6 位码兜底）；不做外网穿透、不做双主库双向合并 |
| 相机扫码 | 已接入：同步中心扫桌面端配对二维码；选机台扫机台标签条码/二维码（识别 `{项目号}+3 位序号`）。非本项目的码只提示、不误填；没有标签仍可手输 |
| 手机端附件上传 | 已实现：拍照存本机 `attachments/{issueId}/`，同步时按 outbox 逐张上传；桌面端按 `attachmentId` 幂等归档 |
| 手机端登录态 | 登录一次长期保持（自动登录）：只存用户 id + 密码哈希指纹，不存密码；主动退出、改密、账号停用才回登录页 |
| 传递依赖漏洞 | `SixLabors.ImageSharp` 2.1.10 中危（GHSA-rxmq-m78w-7wmc）。修复需 NPOI 升 2.8.x + OSMF 商业许可；本项目不调用 ImageSharp API，风险路径不走 |
| iOS | 仅设计支持，构建需 macOS |

## 数据脱敏

- 演示项目号、机台号、人员、问题标题、解决措施全部为虚构随机数据，唯一真源是 `shared/db/seed/issues.seed.json`。
- 真实原始表与解析样例只允许在本机 `source/`、`data/` 中使用，已 gitignore。
- 任何代码、文档、设计稿、截图、提交信息都不得出现真实数据。
- 提交前运行 `python tools/desensitize_scan.py`（敏感词清单由本机 `.sensitive.local` 提供，不入库）。

## 文档导航

| 文档 | 内容 |
| --- | --- |
| [`docs/ui_design_mockups.html`](docs/ui_design_mockups.html) | 双端设计稿，20 页 + 11 弹窗，浏览器直接打开（单文件、离线可用） |
| [`docs/调研与方案.md`](docs/调研与方案.md) | 业务规则、Excel 无损口径、架构与风险 |
| [`AGENTS.md`](AGENTS.md) | 总纲：项目定位、数据模型红线、业务口径、跨端铁律、脱敏 |
| [`desktop/AGENTS.md`](desktop/AGENTS.md) | 桌面端细则：MVVM、WPF 界面规范、Excel、弹窗、构建验证 |
| [`mobile/AGENTS.md`](mobile/AGENTS.md) | 手机端细则：Android/iOS 兼容口径、页面、outbox、构建验证 |
| [`tools/mobile_e2e/README.md`](tools/mobile_e2e/README.md) | 手机端 UI 回归：环境、15 条用例、参数、新增用例 |
| [`CHANGELOG.md`](CHANGELOG.md) | 逐轮变更记录与修复说明 |
| [`shared/db/schema.sql`](shared/db/schema.sql) | SQLite DDL，双端唯一真源 |
| [`shared/db/seed/issues.seed.json`](shared/db/seed/issues.seed.json) | 36 条脱敏演示种子 |
