## v0.1.15（2026-12-31）Kaleidoscope.UI 升 V2.11.19：揭示收尾改新主题终态 + 旧图 PrintWindow 直抓（缩短换肤同步阻塞）

### 复用库升级
- **Kaleidoscope 子模块升到最新 `46e9f57`（`eadc33a → 46e9f57`，Kaleidoscope.UI V2.11.17 → V2.11.19）**；
  司南只升子模块指针（库提交在 Kaleidoscope 仓库）：
  - 带入 V2.11.18：`KxThemeRevealTransition` 收缩方向按钮镜像由单 stage 改**新旧两套 stage 按揭示权重逐像素混合**
    （旧/新快照底色 + 旧/新前景色），收尾驻留只用新主题 stage（修浅→深收尾残留浅色圆盘/衔接生硬）；
    换肤回调后库内同步 `UpdateLayout()` 再拍新快照（新图仍走 RTB），并做快照缓冲/采样性能优化；
  - 带入 V2.11.19：旧图改 `PrintWindow(PW_RENDERFULLCONTENT)` 直抓窗口表面 + 按内容根圆角几何重建四角 alpha
    （不满足窗口/根圆角条件时自动回退 RTB），旧/新快照复用静态像素缓冲（尺寸不变零分配），
    捕获逻辑拆出 `KxThemeRevealTransition.Capture.cs`；
  - 公开 API 未变：`TryPlayForApplication(applyTheme, accentColorProvider = null, converge = false)`。
- **司南宿主无需改接线**：`ThemeManager.Apply` 继续调 `KxThemeRevealTransition.TryPlayForApplication`；
  `MainWindow` 根 `Border CornerRadius=18` + 底色 `Brush.Bg` + `ShellRoot` Grid 正好满足新库的
  捕获源/覆盖层宿主结构前提（不满足时库自动降级）。同步更新 `ThemeManager.cs`、`MainWindow.xaml`
  注释与 `desktop/AGENTS.md` 的版本口径/文件导航。

### 界面自检修复
- **设置页「危险操作」卡头补 `MinHeight="38"`**（`desktop/src/Sinan.App/Views/SettingsPage.xaml`）：
  该卡头 `CornerRadius="0,19,0,0"` 但没有其它卡片的 20px 图标底盒，实际内容高 17.2 + 上下内边距 18 = 35.2 < 38，
  WPF 把纵向圆角钳成 17.6 而触发 `KxRadiusAudit` WARN（浅/暗主题各一条）；撑到 2×19 后与其它卡头等高、圆角自检恢复全通过。

### 验证
- `version.props` 桌面端 `0.1.14 → 0.1.15`（手机端保持 `0.1.2+19`），`python tools/sync_version.py --check` 一致（README 徽章与产物名同步）。
- `dotnet build desktop/Sinan.sln -c Debug` 0 error（仅既有 NuGet ImageSharp 与库内 nullable 警告）；`dotnet test` 256 / 256 通过。
- `tools/ui_smoke --launch --restart`：登录 / 6 页 / 弹窗 + 明暗双主题截图全部生成，圆角自检 26 行 warn=0。
- 实机抓帧目检主题揭示（1536×864 屏、25ms 间隔抓屏）：深→浅扩散与浅→深收缩均连续过渡、最终明/暗主题稳定、无残留旧主题/四角异常。
- `kx_ui_audit.py`（库 V2.11.19）：仅既有 1 条 HIGH（KX003 豁免）+ 1 条 info；`python tools/desensitize_scan.py` PASS。

## v0.1.14（2026-12-30）Kaleidoscope.UI 升 V2.11.17：主题按钮图标位改由司南宿主显式 IconSize=20（库默认恢复 14px）

### 复用库升级
- **Kaleidoscope 子模块升到最新 `eadc33a`（`a4215dc → eadc33a`，Kaleidoscope.UI V2.11.15 → V2.11.17）**；
  司南只升子模块指针（库提交在 Kaleidoscope 仓库）：
  - 带入 V2.11.16：主题揭示过渡重写为双快照位图合成 + 原生分层覆盖窗（消除软件渲染换肤卡顿）；
  - V2.11.17 纠正 V2.11.15 默认值方向：`KxThemeSwitchButton` 图标位**库默认恢复 14px**
    （V2.11.15 的 20px 是司南单项目诉求，不应成为所有宿主默认）；`KxIconButton` 其它图标按钮仍默认 20px。
- **司南顶栏 `KxThemeSwitchButton` 显式 `IconSize="20"`**（`desktop/src/Sinan.App/Views/MainWindow.xaml`）：
  保持与同组手机 / 刷新按钮视觉等大；`SunMoonGlyph` 尺寸、模板 `PART_Glyph` 与揭示按钮镜像层均跟随该属性。
  `MainWindow.xaml` 注释、`desktop/AGENTS.md` 控件口径与文件导航同步更新。

### 验证
- `version.props` 桌面端 `0.1.13 → 0.1.14`（手机端保持 `0.1.2+19`），`python tools/sync_version.py --check` 一致（README 徽章与产物名同步）。
- `dotnet build desktop/Sinan.sln -c Debug` 0 error（仅既有 NuGet ImageSharp 与库内 nullable 警告）；`dotnet test` 256 / 256 通过。
- `tools/ui_smoke --launch --restart`：登录 / 6 页 / 弹窗 + 明暗双主题截图全部生成，圆角自检 108 行 warn=0。
- 顶栏三按钮放大目检（浅色 `00-main.png` 深色像素包围盒）：手机 14×18、刷新 18×16、主题月牙 16×16，视觉等大；
  深色 `01-overview-dark.png` 太阳 20px 图标居中不碰圆框——`IconSize="20"` 生效且与库 V2.11.15 时期的观感一致。
- `python tools/desensitize_scan.py` PASS（未命中敏感词）。

## v0.1.13（2026-12-30）Kaleidoscope.UI 升 V2.11.15：主题按钮连续形变 + 整窗双向圆形揭示 + 图标等大修复（桌面 v0.1.13 / 手机 v0.1.2）

### 复用库升级
- **Kaleidoscope 子模块跟进 `origin/main` 并回写一轮库内修复（`c04e1b8 → a4215dc`，Kaleidoscope.UI V2.7.2 → V2.11.15）**；司南只升子模块指针。
  同库还带入 KxIconButton 动效内核 / KxNavButton / KxLiquidGlassBar / KxSelectBox / ChromeWindow 圆角策略等更新，构建与界面实机目检无回归。
- 库内新增 `KxThemeRevealTransition`（双向圆形揭示过渡静态类）；`KxThemeSwitchButton` 图标由 `MoonPhaseGlyph` 换为
  `SunMoonGlyph` 三段链式形变（纯描边线描，共 0.64s）。
- **`KxThemeSwitchButton` 图标位 14px → 20px（V2.11.15，库内 `GlyphSize`）**：修复实机反馈"主题按钮比左边手机/刷新按钮明显小一圈"——
  `KxIconButton.IconSize` 默认已是 20，主题按钮却仍写死 14，月牙在 24 网格里只占 R9 外圆，实际仅 ~12px；
  调大后与 `KxIconButton` 默认值同口径；`KxThemeRevealTransition` 镜像层尺寸兜底同步 14 → 20（正常路径读真实图标 ActualWidth/Height）。

### 桌面端主题切换适配
- **顶栏 `KxThemeSwitchButton`**：只绑 `IsDarkTheme`（`Mode=TwoWay`，不绑 `Click`/`Command`）；点击瞬间（第 0 拍）控件自己翻转写回，
  `ShellViewModel.IsDarkTheme` setter → `ThemeManager.Apply` 换肤。图标形变：
  - 浅→深（月亮→太阳）：月牙铺满 0.18s → 满月缩成太阳圆 + 光芒外端向内聚拢 0.46s；
  - 深→浅（太阳→月亮）：光芒外扩缩短 + 太阳圆放大成满月并行 0.46s → 满月收出缺口变月牙 0.18s。
  - 同步更新 `MainWindow.xaml` 里过时的"三段时序/对应拍子"注释。
- **整窗揭示过渡统一收在 `ThemeManager`**：拆出 `ApplyCore`（同步替换主题字典 + `Current` + `ui.json` 持久化 + `Changed` 广播），
  `Apply` 在主窗可见时调 `KxThemeRevealTransition.TryPlayForApplication(() => ApplyCore(kind), ResolveRevealAccent, converge: dark)`：
  - 切深色（`converge: true`）旧图从四周向顶栏主题按钮圆心收缩；切浅色（`converge: false`）从按钮轮廓向外扩散，
    整窗 560ms，边界主色柔光带；`ResolveRevealAccent` 取新主题 `Brush.Primary`（取不到时库自动回落按钮配色）；
  - 库返回 false（启动未显示 / 最小化 / 离屏）直接 `ApplyCore`；同主题重复 `Apply` 直接忽略；`Initialize` 启动直接 `ApplyCore` 不播过渡；
  - `MainWindow.OnClosed` 与离屏渲染回归 `UiRenderTests` 在关窗/截图前调 `KxThemeRevealTransition.CancelCurrent()`。
- `desktop/AGENTS.md` 增补 `KxThemeSwitchButton` / `KxThemeRevealTransition` 口径与文件导航。

### 验证
- `version.props` 桌面端 `0.1.12 → 0.1.13`（手机端保持 `0.1.2+19`），`python tools/sync_version.py --check` 一致。
- `dotnet build desktop/Sinan.sln -c Debug` 0 error（库内既有 12 条 nullable 警告，位于 `KxRoundedClip.cs`/`KxScreenFit.cs`，与本轮无关）；`dotnet test` 256 / 256 通过。
- 实机抓帧目检主题揭示：浅→深收缩、深→浅扩散、边界光晕、揭示结束后按钮形变收尾、最终明/暗主题稳定均正常。
- 顶栏三按钮放大目检（浅色 `00-main.png` 暗像素包围盒）：手机 14×16、刷新 18×15、主题月牙 16×15，视觉等大；
  深色太阳 20×17 居中不碰圆框（`01-overview-dark.png`）。
- `ui_smoke`（`--launch --restart`）：登录/6 页/弹窗 + 明暗双主题截图完成，圆角自检 warn=0；
  `kx_ui_audit.py` 仅剩既有 1 条 HIGH（KX003 豁免）+ 1 条 info；`desensitize_scan.py` PASS。

## v0.1.12（2026-12-14）主色重设计：Apple 式「清透系统」+ 线性图标体系 + 系统蓝磁勺品牌标（桌面 v0.1.12 / 手机 v0.1.2）

### 设计稿（唯一视觉真源：docs/ui_design_mockups.html + docs/_build/extra.css）
- **方案更名「C 清透系统 · 精致玻璃态」**（仍是单方案 C），明暗 Token 全量替换：
  - 主色：亮 `#0071E3` / `#0A84FF`；暗 `#0A84FF` / `#409CFF`；强调靛紫 `#5E5CE6`（暗 `#7D7AFF`）。
  - 表面：亮底 `#F5F5F7` + 白卡 + 边框 `#D2D2D7`；暗底 `#0B0B0D` + 卡片 `#1C1C1E` + 边框 `#2C2C2E`。
  - 语义色：绿 `#248A3D` / 橙 `#B25000` / 红 `#D70015`（暗：`#30D158` / `#FF9F0A` / `#FF453A`）。
  - 阴影一律中性黑（card-lift / glass-shadow / nav-shadow 不再带暖棕偏色）；玻璃态保留但降低染色。
- 清理 `extra.css` 与 `p1..p9` 里残留的全部暖色/棕色值；`callout` 改中性低对比底；滚动条改中性灰。
- 环形图第三段由 `--warn` 橙改 `--chart3` 绿（`p7.html`），报表页「现场照片」KPI 去掉 `ok` 绿色（`p4.html`）。
- **线性图标体系**：新增 `docs/_build/make_icons.py` 生成 45 个 24×24 SF Symbols 风格图标（CSS mask + currentColor，尺寸跟随字号）；并批量替换 p1..p9 共 200+ 处几何字符（⌂ ◈ ▤ ⇥ ▦ ⚙ …）与 emoji（📷 📱），图标颜色随状态/主题自动继承。
- 顶栏 `app-logo` 统一为品牌磁勺 SVG（原来是「司」/▤/⇤/◱ 字符）；`.sel::after` 下拉箭头由 `content:"▾"` 改线性 chevron，并去掉 HTML 内重复的 ▾；手机返回键改 chevron；手机状态栏信号格改线性信号图标。

### 品牌图标与安装包
- `docs/branding/logo-2-ladle.svg` 重新设计：Apple 系统蓝渐变 `#3FA2FF → #0061D5` + 顶部高光，磁勺几何加大加饱满（勺头 r17 / cy43，柄 55-73 / 50-87），圆环线宽 6、45% 白。
- 桌面 `Assets/app.ico` 由新 SVG 重新生成（16–256 八帧）。
- 手机：`tools/make_mobile_icons.py` 同步系统蓝 + 新几何并重新生成五档 legacy 圆形 mipmap；`ic_launcher_foreground.xml` 矢量与 `colors.xml`（背景 `#0071E3`）同步；iOS AppIcon 全尺寸重生成；`values-night/colors.xml` 新增夜间启动底色 `#0B0B0D`，浅色启动底色改 `#F5F5F7`。
- `BrandMark` 地盘色改 `#0071E3`，几何与 SVG/矢量前景同步（勺头 r15 / cy44、圆环线宽 5 / 45%）。
- `desktop/installer/make_assets.py` 色板改系统蓝并重新生成向导大图/小图。

### 桌面端（WPF）
- `Sinan.Light.xaml` / `Sinan.Dark.xaml` 全量替换为「清透系统」Token（含 GlassBg / NavGlass / Mesh / NavActive / 柔影 / Kaleidoscope 别名键）；导航选中改系统蓝渐变 + 白字（压深半档保 12px 白字 ≥4.5:1）。
- 新增 `Controls/GlyphIcon.cs`（24×24 矢量 Geometry 描边渲染，颜色继承 `TextElement.Foreground`，与 TextBlock 同一条继承链）与 `Themes/Sinan.Icons.xaml`（45 个线性 Geometry + 12 个 `Ico.Fill.*` 填充 Geometry，由 `tools/gen_icons_xaml.py` 从设计稿图标同源生成，App.xaml 合并索引 2）。
- 导航 6 项（`NavItem.Icon` 改 `Geometry`）与 9 个页面共 34 处字符图标（◷ ▥ ▤ ✓ ◫ ⚙ ▣ ◉ ▾ ◔ ✎ ◈ ⇥ ⓘ）全部换成 `GlyphIcon` 矢量。
- **全部页面二次排查（残留字符图标清零）**：`DashboardPage` / `ReportPage` 的 ◍ → `Ico.People`，`DashboardPage` / `ExchangePage` / `IssueDetailPage` / `SettingsPage` 的 ⚠ → `Ico.Warning`，`IssueListPage` 搜索 ⌕ → `Ico.Search`，问题台账/分项目面包屑 › → `Ico.ChevRight`；导入步骤条完成态 ✓ 改 `GlyphIcon` + 触发器；问题详情阶段圆点（✓ / ● / 商）改 `GlyphIcon` + 白点 `Ellipse`；`MainWindow` 最小化/最大化/关闭与 `LoginWindow` 关闭按钮改 `Ico.Minus` / `Ico.Square` / `Ico.Xmark`（新增 2 个线性图标，`make_icons.py` 重跑幂等并带上品牌/下拉箭头段）。
- **13 个弹窗标题栏对齐设计稿 `.dlg-title`**：根节点 `TitleBackground` 改 `Brush.TitleGrad`（系统蓝渐变），对话框级资源覆盖 `Brush.TopbarFg` / `Brush.Shell.TitleSubFg` 为白/85% 白，`TitleIconChar` 全部换成 `TitleIcon="{StaticResource Ico.Fill.*}"`（新增 12 个 24×24 填充几何 `Ico.Fill.*`），白色标题图标胶囊终于可见、与设计稿一致。
- `PhotoViewerDialog` 大图区冷蓝黑 `#06121A` / `#3A4A54` / `#8FA3AE` 改中性 `#111113` / `#71717A` / `#98989D`；`SubprojectPage` 演示照片占位保持设计稿 `.photo-thumb.a` 冷灰蓝（非暖色）。`PairQrDialog` 过期提示红改 `Brush.Ng`。
- 总览环形图第三段由 `Brush.Warn` 改 `Brush.Ok`（`OverviewViewModel`）。

### 手机端（Flutter）
- `SinanPalette` 明/暗 Token 全量换新（含 `onPrimary` 暗色改白、`well` 明色改 `#F2F2F7`）；`app_theme.dart` SnackBar 改中性炭黑底 + 浅灰字；`ColorScheme` 补齐 `surfaceContainer*` / `primaryContainer` / `secondaryContainer` / `onSurfaceVariant`，避免 Material 组件退回种子派生杂色。
- `widgets/surface.dart` 的 `SinanShadow.card` / `floating` 阴影去掉残留的暖棕 `#8A5A2B`，改中性黑（5% / 8%）；`AmbientBackground` 注释口径同步为系统蓝 / 靛紫 / 天蓝。
- 设置页主题选项文案旧方案名残留 `晨光浅色` / `现场暗色` → `浅色` / `暗色`（与右侧当前主题状态文案一致）。

### 版本与文档
- `version.props`：桌面 `0.1.12`、手机 `0.1.2+19`；`sync_version.py` 徽章色改 `0071E3` 并刷新 README/手机 README。
- 根 `AGENTS.md`、`desktop/AGENTS.md`、`README.md`、`mobile/README.md`、`docs/调研与方案.md`、`docs/branding/preview.html` 的口径同步为新方案名与色值；README 的页面/弹窗数量（10 个业务页面 + 13 个弹窗）与测试条数（桌面 256 / 手机 58）同步，目录结构补 `docs/branding/`。
- 注释与文档里残留的旧背景描述（登录页「暖色渐变 / 琥珀主光」、侧栏「琥珀胶囊」、Dock「暖色偏」、调研文档三层柔光斑「琥珀 / 深青 / 暖橙」）改为系统蓝 / 靛紫 / 天蓝与中性柔影。
- **README 界面速览截图全部重截**：桌面 16 张取自新主题 `ui_smoke` 截图（含登录 / 总览明暗 / 工作台 / 台账明暗 / 详情明暗 / 报表 / 数据交换 / 分项目明暗 / 设置 / 三个弹窗），手机 10 张由 Android 模拟器（1080×2400）安装 v0.1.2 release 包后实机重截（登录 / 待办浅色 / 项目 / 台账 / 详情 / 新建 / 扫码或手输机台号 / 同步 / 设置 / 待办暗色）；删除不再引用的旧方案孤立截图 `docs/_build/shots/01b_login.png`。

### 验证
- 桌面：`dotnet build` 0 error / 0 warning；`dotnet test` 256 通过；`tools/ui_smoke` 明暗各页 + 弹窗截图目检，圆角自检 0 WARN。
- 手机：`flutter analyze` 0 issue；`flutter test` 58 通过；`flutter build apk --release` 成功（32.9 MB）并在 Android 模拟器覆盖安装逐页截图复核。
- 设计稿：`assemble.py` 重拼后截图目检总览/台账/报表/设置/弹窗/手机页/暗色页；`tools/desensitize_scan.py` PASS。

## v0.1.11（2026-12-10）底部导航改真悬浮：覆盖式 Dock + 半透明磨砂透出页面内容 + 修选中文字看不清（桌面 v0.1.11 / 手机 v0.1.1）
### 桌面端
- **问题一：Dock 是"单独一块遮挡栏"，不是悬浮**。v0.1.9/v0.1.10 的布局是
  「页面 `*` + Dock `Auto`」两行，Dock 独占一条 55px 高的带状区域，页面内容在它上方
  就被截断。视觉上就是"页面下面另起一条栏"，玻璃背后永远只有页面留白，
  磨砂没有内容可透——再怎么调参数都像一块白板。
- **问题二：玻璃不透明，看不出是"磨砂玻璃"**。v0.1.10 的 `Brush.NavGlass` 是 96% 白，
  等于一块不透明的白板把磨砂层整层盖住。合成公式是
  「内容 × (1-a填充) + 白 × a填充」，填充 alpha=96% 时背后内容只剩 4%。
- **问题三（历史遗留，本次一并修掉）：选中项文字看不清**。暗色主题截图采样发现
  选中胶囊里文字取到的是 `Brush.Muted`（#B7A18C 浅米色）而不是
  `NavActiveForeground`（#451A03 深棕）——浅米压在亮橙上对比度只有约 2:1，糊成一片。
  根因是 `KxNavButton.ActiveForeground` 的自动绑定未生效（该控件本次未改动，
  说明问题自 v0.1.9 起就存在）。

#### 布局：改为覆盖式悬浮（与 iOS/macOS floating tab bar 同构）
- `MainWindow.xaml` 去掉「页面 `*` + Dock `Auto`」两行，改成**同一个 Grid 单元**：
  `PageHost` 占满整行高度，Dock 靠 `VerticalAlignment=Bottom` 浮在页面上方
  （XAML 中写在后面 = Z 序在上）。页面内容可以一直滚到窗口底部，玻璃背后就是
  真实的卡片与文字。
- `FrostSource` 从 `MeshLayer`（整窗背景层）换成 **`PageHost`（页面内容本身）**：
  磨砂取样的就是页面文字与卡片，模糊后能透出字形轮廓——这才是 `backdrop-filter`
  该有的样子。Dock 是 `PageHost` 的**兄弟节点**（不在其视觉子树里），所以取样
  天然不会拍到 Dock 自己，省掉了"截取期间临时 Opacity=0"的自截兜底。
- **底部安全区**：Dock 不占行高了，页面滚到底时最后一行不能被玻璃永久遮住。
  按页面类型分两种处理，全部落在页面自己身上（壳层不加边）：
  - 整页滚动型（`DashboardPage` / `OverviewPage` / `SettingsPage`）：滚动内容尾部
    留 84（Dock 55 + 间距 9 + 余量 20）；
  - 固定高度 Grid 型（`IssueListPage` / `MachinesPage` / `ExchangePage` /
    `ReportPage` / `SubprojectPage` / `IssueDetailPage`）：根 `Grid` 底部留 64，
    整体上移，避免表格统计条/卡底操作被盖住。
- **`desktop/AGENTS.md` 4.4 口径同步更新**：原来写"页面 `*` + Dock `Auto` 两行，
  Dock 本身不覆盖页面"，现在改为"覆盖式悬浮 + 页面自留底部安全区"，
  并保留"主操作不放进整页滚动区"这条真正要防的红线（详情页卡底按钮仍常驻可见，
  已实测 1440×900 与 1280×800 均未被遮挡）。

#### 玻璃：真半透明磨砂
- **`Brush.NavGlass` 从 96% 白降到 ~30% 白**（明主题 `#4D/#47/#40`，暗主题
  `#5C/#52/#48`）。内容透出率从 4% 提到约 70%，玻璃内部能看见背后卡片的轮廓与
  文字走向。
- **磨砂只做模糊、不叠色**：新增 `FrostSettings` 显式传入 `TintArgb="0"`
  （库默认档带 α90 白雾化，那是给"整窗磨砂弹窗"用的；浮在内容上的导航条再叠
  一层白雾就只剩白板）。整体提亮改由 `GlassFill` 负责，两者分工：
  **磨砂 = 模糊内容，玻璃填充 = 提亮 + 暖色偏**。
- 模糊半径从默认 3 提到 5（`Radius="5"`），内容糊得更彻底，字形只留柔和的色块，
  不会"透得太清楚反而干扰导航文字"。
- `FrostOpacity` 由 0.55 提到 **1.0**：磨砂层现在是不透明的内容快照，透过率由
  玻璃填充的 alpha 控制（上一版反过来，磨砂半透明 + 填充近不透明，两头都不对）。

#### 选中文字：显式绑 `IsActive`，不再依赖控件内部状态
- `MainWindow.xaml` 的导航项内容 `StackPanel` 加 `Style` + `DataTrigger`：
  常态 `TextElement.Foreground = Brush.Muted`，`IsActive=True` 时切
  `Brush.NavActiveForeground`。绑的是 `NavItem.IsActive`（数据源头），
  本地值优先级高于继承值，图标与标签一起继承；徽标那枚 `TextBlock` 有自己的
  `Foreground`，不受影响。
- 实测采样（暗色主题，选中胶囊内）：修复前笔画色 `(183,161,140)` = `#B7A18C`
  （Muted，糊）；修复后 `(69,26,3)` = `#451A03`（NavActiveForeground，清晰），
  对比度约 7:1。亮色主题同样正常。

### 验证
- `dotnet build desktop/Sinan.sln -c Debug` **0 error / 0 warning**；
- `dotnet test` **256 / 256 通过**；
- `kx_ui_audit.py` 结果与改动前一致（KX003 为已人工确认保留项，见 `desktop/AGENTS.md` 8）；
- `desensitize_scan.py` **PASS**；
- 实机截图目检：
  - 明主题 1440×900 / 暗主题：Dock 浮在页面之上，玻璃半透明能透出背后内容；
  - 设置页内容滚到玻璃下方时，"提醒与逾期"卡片文字在玻璃内呈柔和轮廓；
  - 页面切换（项目总览 → 统计报表）：选中胶囊滑动 + 文字转深棕，均正常；
  - 最小 1280×800：导航与各卡底部均未被遮挡；
  - 问题详情：卡底「编辑主信息/填写阶段/删除」完整可见（AGENTS.md 4.4 红线）。

## v0.1.10（2026-12-10）底部液态玻璃"看不出来"整改：真磨砂 + 双层边界 + 下沉柔影（桌面 v0.1.10 / 手机 v0.1.1）
### 桌面端
- **问题**：v0.1.9 接入 `KxLiquidGlassBar` 后，用户反馈"看不出来是液态玻璃"。
  排查结论是**接上了、但视觉强度全都不够**，不是控件没生效（滑动胶囊一直正常）。
  四条根因（都在实测采样/叠色计算里坐实）：
  1. **玻璃填充与底色差 2~10 个色阶**：`Brush.GlassBgStrong`（56% 白）叠在 `#FBF6EE`
     上合成 rgb(253,251,248)，1x 屏上肉眼不可见；
  2. **只有一条纯白 1px 边**：白底上等于没有边界，缺设计稿的暖棕外圈（`--glass-ring`）；
  3. **完全没有阴影**：ClearType 红线禁了 `DropShadowEffect`，玻璃贴在背景上、
     没有任何"悬浮"锚点（副作用被误当成"玻璃没做"）；
  4. **背后没有可透的内容**：WPF 没有 `backdrop-filter`，V2.7.0 只有玻璃的形。
- **库侧升级 Kaleidoscope.UI V2.7.0 → V2.7.1**（`KxLiquidGlassBar` 补三件事）：
  - **真磨砂背景**：新增 `FrostSource` / `FrostSettings` / `FrostOpacity` / `FrostBackdrop`
    四个依赖属性，用库内 `KxWpfFrost` 把导航条正后方的像素截下来做盒式模糊再贴回玻璃底。
    重截时机合并到一次 `Render` 优先级排队（`Loaded` / 源 `SizeChanged` / 源 `ScrollChanged` /
    自身 `Arrange` 尺寸变化），同一消息泵内只截一次。截取期间临时 `Opacity=0` 防"磨砂套磨砂"。
  - **暖棕细外圈**（`RingBrush`）+ **下沉柔影**（`ShadowBrush`）：柔影用 9 层递减 alpha
    圆角矩形手绘，**不用 Effect**（Effect 会关掉子树 ClearType，与 `desktop/AGENTS.md` 4.3-3 同一红线）。
  - **新增 `KxWpfFrost.TryCreateRegionBackdrop`**：只渲染目标区域（`VisualBrush` + 绝对
    `Viewbox`），比整窗渲染省 90% 像素；带 `backdropFill` 打底参数。
- **踩坑（已固化到库注释与 CHANGELOG）**：`RenderTargetBitmap` 渲染透明区域得到**透明黑**
  （RGB=0, A=0），模糊内核在非预乘空间平均会把这块拖暗 → **玻璃条变深灰**。
  必须先用不透明页面底色（`Brush.Bg`）打底再取内容。
- **绘制顺序**：下沉柔影 → 磨砂层 → 玻璃填充/外圈/亮边 → 选中胶囊。影子必须在磨砂之下。
- **`MainWindow.xaml`**：`GlassFill` 换新增的 `Brush.NavGlass`（明 96% 白 / 暗深棕亮一档），
  补 `RingBrush`（`Brush.GlassRing`）/ `ShadowBrush`（`Brush.NavShadow`）/
  `FrostBackdrop`（`Brush.Bg`）/ `FrostSource`（整窗背景层 `MeshLayer`）。
- **布局不变**：仍是"页面 `*` + Dock `Auto`"独立两行，不做覆盖式。覆盖会违反
  `desktop/AGENTS.md` 4.4（详情页主操作曾被 Dock 遮住），且背后是白卡片/橙光斑时
  玻璃左右割裂、文字发浅（实测截图已确认）。磨砂在这里的作用是"让玻璃内部有真实的
  背景色偏移"，不是"透出滚动内容"。
- **新增主题键**：`Brush.NavGlass`、`Brush.NavShadow`（明 `#24784814` / 暗 `#66000000`），
  明暗双主题各一档。
### 验证
- `dotnet build desktop/Sinan.sln -c Debug` **0 error**（8 个警告均为库内既有 Nullable 警告）；
- `dotnet test` **256 / 256 通过**；
- `kx_ui_audit.py` 结果与改动前一致（KX003 为已人工确认保留项，见 `desktop/AGENTS.md` 8）；
- 实机截图目检：明主题（1440×900）、暗主题、最小分辨率 1280×800、页面切换（胶囊滑动）、
  问题台账、问题详情（**底部"编辑主信息/填写阶段/删除"完整可见，未被 Dock 遮挡**）均正常。

## v0.1.9（2026-12-08）底部导航改液态玻璃：玻璃底 + 弹簧滑动选中胶囊（桌面 v0.1.9 / 手机 v0.1.1）

### 桌面端

- **底部导航换成 Apple Liquid Glass 观感**（Kaleidoscope.UI 回写 **V2.7.0** 新控件
  `KxLiquidGlassBar`）：原来 `KxCapsuleBorder` + 一排 `KxNavButton` 的选中底色是按钮自己的
  背景，切页时"整块瞬间跳过去"；现改为**一块固定玻璃底 + 一颗弹簧驱动的选中胶囊**，
  胶囊在 6 个 tab 间滑动，切换不同宽度 tab（如问题台账带角标）时会被"拖长"再回弹，
  按住选中项放大 1.06 倍抬升、松手回弹。弹簧参数与 glisse `spring.ts` 的解析解同构
  （位置 `1024/58.9`，宽度 `760/52`）。
- **`MainWindow.xaml` 接入**：`ItemsPanelTemplate` 换 `ui:KxLiquidGlassBar`
  （`GlassFill`/`GlassStroke`/`ActiveFill`/`ActiveRim` 全部由主题键注入），
  `KxNavButton` 加 `ui:KxLiquidGlassBar.IsActive="{Binding IsActive}"` 且
  `ActiveBackground="Transparent"`——玻璃底与胶囊由容器画，按钮只负责 hover/文字状态。
- **两个关键坑已固化到控件注释与库 CHANGELOG**：
  1. 作为 `ItemsControl.ItemsPanel` 的 `Panel` **不能自带额外视觉子层**
     （最初胶囊是独立 `DrawingVisual`，触发 `ItemsPresenter` 的
     `SR.ItemsPanelNotSingleNode`「ItemsPanelTemplate 的 VisualTree 必须是单个元素」；
     胶囊最终画在 `OnRender` 里，绘制内容不参与 `VisualChildrenCount`）；
  2. `CompositionTarget.Rendering` **不是无条件 60Hz 时钟**，由渲染脏区驱动；
     订阅后必须自己 `InvalidateVisual()` 制造首帧，且目标已重合时不要订阅——
     否则 `_ticking` 卡 true、下一次切页不重绘，胶囊会卡在旧位置。

### 性能验收（本次重点）

| 指标（1440×900，16 逻辑核） | 修复前（空转订阅） | 修复后（静止） |
| --- | --- | --- |
| 进程 CPU（`dotnet-counters`，全机） | 1.2% | **0 ~ 0.2%** |
| 分配率 | ~2.9 MB/s | **24 ~ 65 KB/s** |
| Gen 0 GC | 1 次/秒 | **0 次/秒** |

- 独立验证工程反射读控件私有状态：首帧 `_ticking=false`；切换后 50ms `_ticking=true`
  且胶囊在两项之间；1.25s 后 `_ticking=false`、`pillX==target`；再静置 800ms 仍 false。
  全 PASS。
- 全程零 `Effect`（不挂 `DropShadowEffect`/`BlurEffect`），文字保持 ClearType；
  玻璃底缓存为冻结 `DrawingGroup`，动画期间零重建、零刷子分配，只重绘 2~3 个圆角矩形。

### 库侧（Kaleidoscope 子模块）

- 新增 `Kaleidoscope.UI/WPF/Views/KxLiquidGlassBar.cs`；
- `Kaleidoscope.UI/WPF/README.md`：内容清单与「按场景查」索引各登记一条（含两条坑的提醒）；
- `Kaleidoscope/CHANGELOG.md`：新增 V2.7.0 小节（原理/用法/两条坑/性能实测）；
- `Kaleidoscope.UI/WPF/Kaleidoscope.UI.csproj`：`Version` `2.5.3 → 2.7.0`（对齐 CHANGELOG
  已到 V2.6.4 的版本线）；
- 库侧独立构建（默认 `net472;net8.0-windows` 双目标）：**0 警告 0 错误**（提交时基于 `359a43b`）。
- 子模块指针跟随 `origin/main` 到 `d2f1789`（`359a43b → d2f1789`）：除本次 V2.7.0 外，
  同时带入库端 V1.6.2 ~ V1.8.5 / V2.6.5（`KxTitleBar` 通用标题栏、`KxScreenFit` 弹窗屏幕适配、
  `KxFrost` 毛玻璃沉库等；WPF 引用路径不变，司南当前未调用这些新能力，升级无行为影响）。
- 文档：`desktop/AGENTS.md` 的控件族与文件导航同步登记 `KxLiquidGlassBar`（含两条红线）。

### 顺手修复既有圆角自检 WARN

- 数据交换页三处卡片底部工具条 `CornerRadius="0,0,19,19"`，卡片被压到 35.2px 高时
  圆角 19 超过短边一半（17.6），WPF 会把底角钳成椭圆（`KxRadiusAudit` 报 WARN）；
  改为 `0,0,18,18`（与 `Fn.ShellRadius` 一致，视觉仅差 1px）。修复后新一轮扫描
  WARN 归零（`ui_smoke` 的 `warn=` 是整份日志累计口径，日志里残留的 2 行是修复前记录）。

### 验证

- `dotnet build desktop/Sinan.sln -c Debug`：**0 错误**；警告为既有
  `SixLabors.ImageSharp 2.1.10` NuGet 审计提示 + 8 个库内 `KxScreenFit.cs` 的 nullable
  警告（库端 V2.6.5 代码，随子模块指针带入，非本次改动），与功能无关；
- `dotnet test`：**256 通过**；
- 实机登录后连续切换 5 个 tab（项目总览 → 工作台 → 问题台账 → 数据交换 → 统计报表）：
  每次胶囊都正确滑动、宽度随角标自适应；
- 明/暗双主题 + 1440×900 / 1280×800 四档截图目检：玻璃底、1px 亮边、顶部柔光、
  胶囊圆角均正常，无破边；
- 空闲 5 秒进程 CPU `0.0 ms`（`dotnet-counters` 同步复核 0 ~ 0.2% 全机）。

## v0.1.8（2026-12-04）Kaleidoscope 子模块升级，WPF 控件按平台分目录（桌面 v0.1.8 / 手机 v0.1.1）
### 桌面端
- **Kaleidoscope 子模块跟随 `origin/main`（`6d8a58c → 359a43b`）**：库从 V1.6.0 起按平台重构，
  WPF 控件库整体移入 `Kaleidoscope.UI/WPF/`，新增 `Kaleidoscope.UI/WinForms/`
  （司南不引用 WinForms，不参与构建）。
- **同步所有引用路径**：`desktop/Sinan.sln`、`Sinan.App.csproj` 的 ProjectReference 指向
  `Kaleidoscope.UI/WPF/Kaleidoscope.UI.csproj`；`desktop/AGENTS.md` 控件导航表与
  `Sinan.Controls.xaml` 的复用索引注释同步到 `WPF/README.md` / `WPF/Views/`。
- 命名空间 `Kaleidoscope.UI.Views` / `Kaleidoscope.UI.Converters` 与程序集名不变，
  页面 XAML / C# 引用零改动。
- **库内顺带更新**：`KxIconButton` 新增 `Nod`（垂直轻点头，V2.6.4）、弹窗标题栏图标与标题补
  10px 间距（V2.6.2）、主题切换按钮换肤提前到点击第一拍（V2.6.3）——司南现有调用不需要改。
- 桌面版本号 `0.1.7 → 0.1.8`（根 `version.props`，手机端保持 `0.1.1+18`）。

### 验证
- `dotnet build desktop/Sinan.sln -c Debug` 0 错误（仅剩既有 `SixLabors.ImageSharp 2.1.10`
  NuGet 审计提示，与本次无关）；
- `dotnet test` **256 通过**；
- 全仓检索确认无旧路径 `Kaleidoscope.UI/Views`、`Kaleidoscope.UI/README.md` 残留；
- `kx_ui_audit.py` 复用审计：修掉注释里 `CornerRadius="99"` 的误报，仅剩
  `InverseBoolToVisibilityConverter`（反向显隐，库内无等价物、WPF 不支持转换器串联，保留）。

## v0.1.7（2026-12-02）顶栏三钮改用库内开箱控件，主题动画收进 Kaleidoscope（桌面 v0.1.7 / 手机 v0.1.1）
### 桌面端
- **顶栏「手机配对 / 刷新 / 主题」改用 Kaleidoscope.UI V2.6.1 下沉控件**（本轮回写库）：
  - `KxPairPhoneButton`（手机轮廓 + 摇摆）、`KxRefreshButton`（箭头顺时针转一圈、刻意不扫光弧）、
    `KxThemeSwitchButton`（月亮↔太阳单向链形变，0.44s）；
  - `MainWindow.xaml` 只留配色与 `Command` / `IsDarkTheme` 绑定；按钮尺寸、图标几何、动效时序、
    ToolTip、无障碍名全部由控件提供；
  - 删除 `MainWindow.xaml.cs` 约 140 行宿主动画编排（`OnThemeToggleClick` / `PlayThemeSwitchAsync` /
    `PlayMoonToSunAsync` / `PlaySunToMoonAsync` / `FadeTo` / `ScaleTo` / `ClearThemeGlyphAnimations`
    与 `_themeSwitching`）；主题按钮不再绑 `Click`——控件在动画对应拍子自行翻转 `IsDarkTheme`，
    宿主再切一次会互相覆盖，表现为"闪一下又变回去"；
  - 删除宿主 `Controls/MoonPhaseGlyph.cs`（月相几何已下沉到库，避免两份实现）。
- **`ShellViewModel.IsDarkTheme` 由只读改为可写**：getter 直读 `ThemeManager`（不缓存第二份状态），
  setter 只在值实际变化时换主题字典；`ThemeManager.Changed` 订阅继续刷新 `IsDarkTheme`/`ThemeTip`，
  快捷键与设置页仍走原 `ToggleThemeCommand`。
- **Kaleidoscope 子模块跟随 `origin/main`（`aeb670f → 6d8a58c`，UI 库 V2.6.1）**：
  本批语义按钮由库仓库先落（含库内 V2.6.0 授权工具改动）；司南只引用 `Kaleidoscope.UI`，
  不涉及授权/通讯代码。
- 桌面版本号 `0.1.6 → 0.1.7`（根 `version.props`，手机端保持 `0.1.1+18`）。

### 验证
- `dotnet build desktop/Sinan.sln -c Debug` 0 错误（30 条警告全部是 NuGet 审计对既有
  `SixLabors.ImageSharp 2.1.10` 的漏洞提示，非编译警告、与本次无关）；
- `Kaleidoscope.UI` 单独 `dotnet build` 0 警告 0 错误；
- `dotnet test` **256 通过**；
- `tools/ui_smoke --launch --restart`：6 页明/暗 + 详情/分项目 + 6 弹窗截图全部生成；
  `ThemeToggleButton` 经 UIA 点击两次（进暗色轮、再切回），主题正常切换、顶栏三钮图标正确；
  圆角自检 `warn=0` 全通过；
- `python tools/desensitize_scan.py` PASS。

## v0.1.6（2026-11-30）登录页水面重做：波光粼粼 + 点击落水水花（桌面 v0.1.6 / 手机 v0.1.1）
### 桌面端
- **登录页品牌区水面重做**（`KxWaterRippleLayer`，Kaleidoscope.UI 回写 V2.5.3）：
  - 删掉两道固定静态同心圆（实线 420 / 虚线 260）与 `HighlightBrush` 颜色口：完整圆环 +
    描边在实机上被读成无线电波 / 等高线 / 指纹；
  - 常驻波改为 7 道径向渐变波脊，按 `Perspective`（默认 0.45）纵向压扁成俯视水面，
    沿波脊切线排 18 条细长反光条 + 3 处柔光。浅米底上白色高光只有 4~17 个色阶，
    所以波脊用主色压暗、碎光用近白，靠明暗对照读出"波光粼粼"，暗主题下碎光最明显；
  - 点击落水拆两段坐标系：水面压痕 + 3 道同心涟漪 + 沿脊光斑在压扁空间里；
    主水锥 + 左右水翼 + 14 颗抛物线水珠在屏幕空间立起（被压扁就只是"地上摊开的圈"）；
  - 点击瞬间 0 延迟起第一道涟漪（原先延迟 90ms、起点仅 4px，读成"水花和波纹分离"）；
    每次点击只保留最新一组浪花，旧组立即让位，波纹永远跟同一次落水同源；
  - 系统关闭窗口动画时整层静止省电，点击会强制播完这一次再自动退订渲染事件；
  - 保留零 Freezable 分配：7 道波脊 + 126 条反光条 + 18 处柔光，颜色刷按主题色缓存。
- **删除登录页底部"首次使用请先在「数据交换」导入 Excel…"提示**：与卡片内"数据文件 /
  数据目录 / 手机端配对"重复，用户反馈没有意义；连带去掉为它加的换行约束。
- 桌面版本号 `0.1.5 → 0.1.6`（根 `version.props`，手机端保持 `0.1.1+18`）。

### 验证
- 桌面 `dotnet build` 0 错误；`dotnet test` **256 通过**；
- 实机连拍（约 70ms/帧）目检：点击后 120ms 水花与涟漪同心，落点处水锥可见；
  连点两次时旧组让位，不再出现"水花在一处、波纹在另一处"；
- 1440×900 明/暗主题各一次：明主题是柔和波脊 + 极淡碎光，暗主题碎光沿脊成串、水面感最强，
  文字与 KPI 不受遮挡；
- `python tools/desensitize_scan.py` PASS。

## v0.1.5（2026-11-30）刷新/主题图标动效重做 + 导航选中态提亮 + 总览 KPI 可点（桌面 v0.1.5 / 手机 v0.1.1）
### 桌面端
- **刷新按钮改成"图标干净转一圈"**：去掉 `ShowMotionArc` 光弧（光弧扫过会让 14px 的箭头
  看起来忽胖忽瘦、像变形），缓动由 `EaseOut` 改为 `QuadraticEase EaseInOut`——起步和收尾
  都慢、中段快，360° 落点与起始角度严格重合，不会看着"没转满一圈"。
  同时修正库内光弧的旋转圆心为按钮圆心 `(13,13)`（原先绕 Path 包围盒中心甩出，
  Kaleidoscope.UI 回写为 V2.5.2）。
- **主题切换按钮不再整圈旋转**（月亮是带缺口的非对称图形，转一圈缺口扫过一周，很怪）：
  - 新增 `Controls/MoonPhaseGlyph`：同一几何同时承担**静态线描月亮**与**动画月相**——
    外圆 R9 / 咬洞圆 R7 与设计稿路径逐点重合，`Phase` 控制"圆 ↔ 缺"；
  - **实心 ↔ 空心不再交叉淡入淡出，而是同一轮廓的"注墨 / 抽墨"**：`FillOpacity` 与
    `StrokeOpacity` 互补渐变（加起来恒为 1），形状全程不动。早期版本用"实心图形淡出 +
    线描图形淡入"两套图形交叉，填充与描边的视觉重量差一个数量级，看起来就是
    "实心突然消失"（用户两次实机反馈）；
  - 浅→深：线描月牙 →(注墨 0.12s) 实心月牙 →(变圆 0.16s) 满月 →(绽放 0.16s) 太阳；
    深→浅严格对称：太阳 → 满月 → 实心月牙 →(抽墨) 线描月牙。每一段起点形状都等于
    上一段终点，月相只负责"圆 ↔ 缺"、日月交接只负责"实心圆 ↔ 线描光芒"，全程无折返、无硬切；
  - 满月直径按 24 单位坐标系对齐线描月亮外轮廓（R9），不再出现"月亮膨胀"。
- **底部导航选中态提亮**：新增专用 `Brush.NavActive`（设计稿琥珀三段
  `#FBBF24 → #F59E0B 45% → #D97706`）——不再复用从深到浅的 `Brush.PrimaryGrad`。
  文字改用深棕 `Brush.NavActiveForeground`（`#451A03`，约 6:1）：白字在 `#F59E0B` 上只有
  2.2~3:1，实机看就是"糊在橙底里"（用户两次反馈）；字重固定 `Bold`（设计稿 700）。
  明/暗两套主题同一组值，选中项一眼可辨。
- **总览页四格 KPI 全部可点**：3 分项目 → 工作台（分项目汇总）、31 设备 → 设备清单、
  36 问题 → 问题台账、5 倒挂 → 台账只看倒挂。数字与标签版式不动，只把每格换成无边框按钮
  （`Kpi.Link`：悬停暖底 + 手型），宽度保持 70/70/70/74、分隔线不变，hero 卡不位移。

### 验证
- 桌面 `dotnet build` 0 错误、无编译警告；NuGet 审计另报 `SixLabors.ImageSharp 2.1.10`
  已知漏洞（既有依赖，与本次改动无关，待单独升级）；`dotnet test` **256 通过**；
- 实机抓帧（按钮区 24×24、12 倍放大、每帧约 33ms）：
  - 刷新：0ms 与 499ms 箭头角度一致（顺时针恰好一圈），全程无光弧、图标形状不变；
  - 浅→深：0ms 线描月牙 → 42~116ms 同一轮廓逐渐注墨（无重影）→ 152ms 实心月牙 →
    181~283ms 逐渐变圆 → 316ms 满月 → 350ms 背景转暗 → 383ms 太阳绽放 → 448ms 稳定；
  - 深→浅：0~33ms 太阳 → 64~165ms 满月升起 → 268~368ms 逐渐变缺 → 401~466ms 抽墨
    （填充淡出、描边显现）→ 533ms 线描月牙，无硬切；
- 1440×900 与最小 1280×800 明/暗各一次：导航选中深棕字＋亮琥珀底清晰，KPI 四格不挤压；
- 四个 KPI 入口逐个点击验证跳转正确；Debug 日志 `[圆角自检·…]` 全通过；
- `python tools/desensitize_scan.py` PASS。
## v0.1.4（2026-11-30）提醒动效循环 / 登录页整块水波 / 环形图命中重写（桌面 v0.1.4 / 手机 v0.1.1）
### 桌面端
- **顶栏「手机配对」按钮改为循环提醒**（Kaleidoscope.UI V2.5.1 `KxIconButton.IsNudging`）：
  气泡出现时按钮按点击动效的节奏持续循环（图标摇摆 + 涟漪），用户点击按钮或关闭气泡后
  立即停止并回正；顺带修掉模板 `Seal` 冻结 Freezable 后 `RotateTransform`/`ScaleTransform`
  无法 `BeginAnimation` 的「对象已密封或已冻结」崩溃。
- **登录页品牌区新增整块水波动效**（`KxWaterRippleLayer`）：常驻 6 圈同心水波 +
  缓慢游走的水面反光 + 24 点波光碎点，静止时整块区域也在流动；页面空白处点击激起
  三层透视涟漪 + 中心水滴 + 带重力水珠（0.28s 冷却、最多 6 组）。颜色全部走本页主题键，
  明/暗主题自动跟随，不遮挡文字。
- **首页环形图修掉边缘抖动**（悬停扇区沿中角浮起 5px、命中仍用静态几何，鼠标贴内缘、
  沿段间缝隙微调时每帧反复切换）。两个根因都修掉。
  ① **命中测试重写**：WPF 对自绘弧线 + 粗 `Pen` 的 `StrokeContains` 判定不稳定——鼠标物理不动，
  `Mouse.DirectlyOver` 也会在图表与下层卡片间反复跳变，无限触发 `MouseLeave`/`MouseMove`；
  改为重写 `HitTestCore`，直接按 `_center/_radius/_thickness` 的环带判定，绘制与命中同源。
  ② 几何边界处加不对称滞回：进入内缘 +1px / 外缘 +3px，已选中后径向放宽 ±9px、
  角度自适应（`max(3°, atan2(浮起+2, 内缘))`）才退出；命中边界对齐绘制缝隙中线。
  气泡 Adorner 同时改为整体鼠标穿透（`IsHitTestVisible=false` + `HitTestCore` 返回 null），
  气泡不再可能抢走鼠标。
- **暗色主题 `Brush.OnPrimary` 改为 `#FFFFFF`**：底部导航选中项、主按钮、项目印章文字
  恢复设计稿口径（`--oncolor:#fff`），原先暗棕字在橙底上发暗发脏。

### 验证
- 桌面 `dotnet build` 0 error / 0 warning；`dotnet test` 256 通过；
- 实机 1440×900 明/暗截图：气泡出现时按钮持续循环摇摆（逐帧对比涟漪亮/灭）、
  点击按钮后停止并打开配对弹窗、关闭气泡同样停止；
- 登录页常驻水波相邻两帧 **33.5% 像素变化**（整块在动），点击处三层涟漪可见；
- 环形图实测：悬停后连续 24 帧（3.5s）**零像素变化**；从圆心向外 r=0..90 只在 r=66 进入、
  r=90 离开（各一次）；内缘径向 r=60..68 往返 13 步、段边界切向 ±2px 13 步均 **0 变化**；
  暗色主题底部导航选中态橙底白字。
## v0.1.3（2026-11-30）统计胶囊点击修复 + 四个通用控件沉淀回库（桌面 v0.1.3 / 手机 v0.1.1）
### 桌面端
- **修复顶栏三个统计胶囊点击无响应**：三个 `Button` 位于 `CaptionHeight=46` 的 WindowChrome
  标题栏拖拽区，点击被系统当成拖窗吞掉；补 `shell:WindowChrome.IsHitTestVisibleInChrome="True"`
  后恢复：「N 个分项目」→ 项目总览、「N 台设备」→ 设备清单、「N 条倒挂」→ 台账只看倒挂。
- **顶栏工具组与导航胶囊改吃库控件**（Kaleidoscope.UI V2.5.0）：
  - 三个图标按钮改用 `ui:KxIconButton`（配对 Wobble / 刷新 Spin + 光弧 / 主题 Flip），
    删除司南 `Btn.IconFx` 样式与手写模板；
  - 玻璃边框工具组改用 `ui:KxToolGroup`；修掉 UIA 把整组识别成 ListItem、语义点击落空的问题
    （覆盖 AutomationPeer 为 Group）；
  - 底部导航项改用 `ui:KxNavButton`，选中态由 `IsActive` 驱动，删除 `Nav.Item` 手写
    ControlTemplate，样式只保留主题色映射。
- **首页环形图改用 `ui:KxDonutChart`**：删除 `Sinan.App/Controls/DonutChart.cs`（宿主实现），
  段色/气泡色由页面主题键注入，交互（浮起/压暗/环绕气泡/入场扫入/图例联动）原样保留。
- 修复 `KxIconButton` 悬停"黄色一坨"：模板 DataTrigger 兜底把柔光覆盖成实心 Foreground；
  改为代码绑定 + `OpacityBrushConverter` 降透明度（柔光 14%、描边 45%）。
### 验证
- 桌面 `dotnet build` 0 error / 0 warning；`dotnet test` **256 通过**；
- 实机 1440×900 明/暗主题截图：三个统计胶囊逐一点击跳转、三个图标按钮语义点击生效、
  底部导航选中态正确、环形图渲染正常；
- 离屏探针：themed 柔光 `#1FD97706` / fallback 半透明灰；环形图气泡白卡在环外侧、未飞出窗口；
- 圆角自检 0 WARN。
## v0.1.2（2026-11-30）顶栏工具组重做 + 三个统计胶囊可点击下钻（桌面 v0.1.2 / 手机 v0.1.1）

### 桌面端

- **顶栏三个图标按钮重做**（手机配对 / 刷新 / 主题）：
  - 图标从字体字符（⟳ / ☾ / Segoe MDL2）全部换成 24 网格矢量 Path，统一 2.2 描边、
    圆头端点，任何 DPI 下线条粗细一致；
  - 三个 26px 圆钮装进一个玻璃胶囊工具组，与右侧窗口控制用竖线分隔，视觉上归成
    "功能"而不是"窗口按钮"；
  - 新增 `Btn.IconFx` 样式：悬停主色柔光 + 描边点亮 + 图标放大 1.1，按压 0.86 回弹
    （BackEase），点击涟漪扩散；模板不统一做旋转，语义动效由各按钮 Content 独立实现；
  - 刷新：图标顺时针转 360°（0.6s），同时一道主色 90° 光弧逆时针扫过并淡出（0.7s）；
  - 配对：手机图标左右摇摆（-14° → 12° → -7° → 0），像被"唤醒"；
  - 主题：太阳/月亮双 Path 叠放，按 `IsDarkTheme` 显隐，点击转 360° 完成"翻面"。
- **顶栏三个统计胶囊改为可点入口**（视觉与 Chip 完全一致，手型光标 + 悬停放大 6% +
  按下回弹）：
  - 「N 个分项目」→ 项目总览（分项目卡片）；
  - 「N 台设备」→ 新增**设备清单**二级页：全部设备按分项目归组，列出问题/倒挂/逾期/
    照片/状态，每行「查看问题」直达该设备的设备问题预览并自动选中该设备；
  - 「N 条倒挂」→ 问题台账，并清掉其他筛选、只留"只看倒挂"。
- **设备清单页数据口径与顶栏同源**：设备数/问题数/倒挂/逾期全部由 Issue 实时聚合，
  不另写一套统计（避免"顶栏 5 条倒挂、点进来 4 条"）；每次进入重建 VM，导入后即时反映。
- `INavigationService` 新增 `NavigateToMachines()`；`NavigateToSubproject` 增加可选
  `machineCode` 参数用于定位设备；`IssueListViewModel` 新增 `ShowInvertedOnly()`。
- 设备表列宽收紧（操作列 350 → 120），1280×800 下不再横向滚动。

### 验证

- 桌面 `dotnet build` 0 error / 0 warning；`dotnet test` **256 通过**；
- 实机 1440×900 明/暗主题、1280×800 各截图目检；顶栏刷新动效逐帧抓图确认
  （图标旋转 + 光弧扫过 + 悬停柔光）；三个胶囊跳转逐一点击验证
  （设备清单 → 查看问题 → 自动选中设备）；
- 圆角自检日志 0 WARN。

## v0.1.1（2026-11-30）启动器图标与 splash 统一 · 新建问题支持开始/结束时间（桌面 v0.1.1 / 手机 v0.1.1）

### 手机端

- **启动器图标与 splash 页 BrandMark 统一**：五档 `mipmap-*/ic_launcher.png`
  重绘为圆形橙色地盘 `#C5540A` + 白色 50% 地盘环（半径 36 / 线宽 4）+ −38° 磁勺，
  几何与 `BrandMark` / 矢量前景逐点一致；圆环按"50% 白叠橙色"手工混成不透明色，
  避免半透明像素在深色壁纸上发灰。APK 内图标已用哈希核对与源文件一致。
- **新建问题支持开始/结束时间**：开始默认当前时刻，结束可留空；用系统日期 +
  时间选择器（`showDatePicker` + `showTimePicker`），结束早于开始就地拦截；
  "保存并继续"后开始时间重置为新时刻。
- **详情页新增时间管理卡**：展示开始/结束与实际耗时（`Rules.durationLabel`），
  未结束显示"进行中 · 已 X"；缺时间显示破折号，不编数字。
- 本地库 schema v7：`issues.start_at` / `issues.end_at`（UTC ISO，可空），
  老库按 `ALTER TABLE` 幂等补列；新建 outbox payload 带 `start_at` / `end_at`；
  问题被推进/改为"已关闭"且结束为空时，本机自动补当前时刻。

### 桌面端

- **新建问题弹窗新增"时间管理"**：点击输入框弹出**日历 + 时钟表盘**
  （`Controls/DateTimeField` + `ClockFace`：左边点日期，右边拨 0–23 小时 /
  00–55 分钟，选完小时自动切分钟，确定才写回）；开始/结束**并排一行**、
  固定 238 宽（客户反馈上下两行 + 拉满整行"太长很丑"）；结束时间可清空。
  开始时间默认当前时刻；结束早于开始拒绝保存。
  （初版曾用 `DatePicker` + 时/分数字框，客户反馈太碎，当日按反馈重做。）
- **总览头卡项目入口文案**：`切换项目 ⇄` 改为 `切换 / 新建项目`（弹窗标题同步为
  `切换 / 新建总项目`），明确告知该入口既能切换也能新建，不再只写"切换"。
- **详情页**：右栏新增时间块（开始 → 结束 + 实际耗时），"编辑主信息"里用同一
  日期时间控件改开始/结束时间；字段变更写 `activity_log`。
- 仓储：`Create` / `UpdateDetails` 支持 `start_at` / `end_at`；状态改为"已关闭"
  （含阶段推进推导出的关闭）且结束为空时自动补当前时刻，已填值不被覆盖。
- `Database.SchemaVersion` 升 `4`，启动时幂等补列；详情页耗时口径与手机
  `Rules.durationLabel` 对齐（只作展示，不参与逾期统计）。

### 共享契约

- `shared/db/schema.sql`：`issues` 增加 `start_at` / `end_at`（UTC ISO，可空）。
- `shared/api/sync-api.md`：`issue/create` payload 增加 `start_at` / `end_at`；
  pull 快照字段说明补充 `startAt` / `endAt` 与关闭自动补时口径。

### 验证

- 桌面 `dotnet build` 0 error；`dotnet test` **256 通过**（新增 5 条时间管理用例）。
- 手机 `flutter analyze` 0 issue；`flutter test` **58 通过**（新增 4 条时间口径用例）。
- 桌面 UI 冒烟：新建问题弹窗/详情页截图正常，`--write-test` 新建 → 详情 → 推进 →
  删除全链路 PASS，圆角自检 0 warn。
- 日期时间控件冒烟实测：点击输入框弹出"日历 + 时钟"面板（24 小时表盘 + 分钟表盘），
  点表盘后自动切换到时/分模式，点「确定」值写回输入框，输入框文字随之更新。
- 手机 `flutter build apk --release --split-per-abi` 成功；`aapt` 反查
  `versionName=0.1.1` / `versionCode=2018`（arm64）；APK 内 192px 图标 SHA-256
  与源文件一致。
- 本机无 Android 设备在线，手机端界面未跑真机 UI 回归（`flutter analyze`/`test` 已过）。

## v0.1.0（2026-11-29）首个正式版 · 桌面安装包 + 一键发版 · 版本号收拢 + 三处修复（桌面 v0.1.0 / 手机 v0.1.0）

- 发版号经用户指定升到 **v0.1.0（首个正式版）**：桌面 `0.0.15 → 0.1.0`，手机
  `0.0.13+14 → 0.1.0+17`（此前同名版本与 tag 已撤回并删除，本次为正式发版）。
- 本版内容：桌面向导式安装包、双端版本号收拢到 `version.props`、账号菜单空行修复、
  环形图气泡裁剪修复、演示数据注入不再受库中数据限制。

### 桌面安装包（新增）

- 桌面发版主交付改为 `dist/司南_<版本>_安装包.exe`（Inno Setup 6 向导式安装）：
  - 欢迎/完成页品牌大图（橙金渐变 + 磁勺 logo），右上角品牌小图；
  - 可自选安装目录（默认 `Program Files\司南`）；
  - 默认勾选桌面快捷方式与开始菜单项（开始菜单含卸载入口）；
  - 安装完成可直接勾选运行司南；卸载保留 `%LOCALAPPDATA%\Sinan` 现场数据。
- 新增 `desktop/installer/`：`sinan.iss`、简体中文语言文件、品牌图生成脚本
  `make_assets.py`（164×314 欢迎大图 + 55×55 小图）。
- `tools/build_release.py` 自动定位 ISCC.exe（环境变量 `ISCC` → 注册表安装位置 →
  常见路径 → PATH）并编译安装包；绿色版 `司南_<版本>_win-x64.zip` 同时保留。

### 版本号收拢（双端）

- 新增仓库根 `version.props` 作为唯一真源：
  `DesktopVersion` / `MobileVersion` / `MobileBuildNumber`。
- 桌面 `desktop/src/Directory.Build.props` 直接 Import，`<Version>$(DesktopVersion)</Version>`；
  手机 `pubspec.yaml` 的 `version:` 与 `lib/app_info.dart` 改为 `tools/sync_version.py`
  生成（发版脚本启动时自动同步并校验），README / 双端 AGENTS 的版本口径同步更新。

### 一键发版脚本（新增）

- `tools/build_release.py`：双端统一发版入口，一条命令完成
  **同步版本 → 测试 → 打包 → 签名/版本校验 → 中文命名 → SHA-256 汇总**。
  - `python tools/build_release.py` 打双端；`--desktop-only` / `--mobile-only` 只打单端；
    `--skip-tests` 跳过测试只打包。
  - 版本号只读 `version.props`，脚本内不写死，避免两端/多处漂移。
  - 手机端先用 `aapt dump badging` 核对 versionName/versionCode，再用
    `apksigner verify --verbose` 核对 v2+v3 签名与证书指纹，任何一项不符直接失败。
    `aapt`/`apksigner` 在 Windows 下读不了中文路径，脚本先校验 Flutter 的 ASCII 原包，
    复制成中文名后再用 SHA-256 确认是同一份。
  - Java 自动定位：优先 `JAVA_HOME`，其次注册表里的 Android Studio JBR（本机即此路径），
    不再要求发版前手动设环境变量。
  - 桌面测试指向 `desktop/tests/Sinan.Tests/Sinan.Tests.csproj`：测试项目不在
    `Sinan.sln` 里，跑 sln 只会构建、不会执行用例。
- `desktop/publish.ps1` 改为兼容入口（内部调用统一脚本），旧调用方式仍然可用。

### 修复

- 账号菜单空行：裸 `Border` 当分隔线会被 WPF MenuBase 套成一个默认菜单项容器，
  变成约 40px 的空白行；改用 `Separator` + `MenuItem.GlassSeparator`（1px 细线）。
- 总览「问题分布」环形图气泡被裁：气泡原先挂在 ScrollContentPresenter 自带的
  AdornerLayer 上，被 ScrollViewer 视口裁切（左侧扇区气泡贴页面边距时切掉一半）；
  改为沿视觉树上溯到窗口级 AdornerDecorator 的层，气泡完整显示。
- 演示数据注入不再受库中已有数据限制（桌面 + 手机）：只追加/恢复 seed 批次，
  不改动现场数据（已有 Excel 导入/现场新建问题不影响注入）；桌面注入后自动切到
  P7391、手机注入后自动选中演示项目，避免停在别的项目里误以为没注入。设置页文案同步。

### 发布物统一中文命名

- 所有产物落在仓库根 `dist/`，文件名用软件中文名 + 版本号：
  - `司南_0.1.0_安装包.exe`（向导式安装，58.0MB，主交付）
  - `司南_0.1.0_win-x64.zip`（绿色版，80.7MB，解压即用、免装 .NET）
  - `司南_0.1.0.apk`（universal，微信/U 盘分享首选）
  - `司南_0.1.0_arm64-v8a.apk`（现场首选）
  - `司南_0.1.0_armeabi-v7a.apk`（32 位老机型兜底）
  - `SHA256SUMS.txt`（上述文件校验值）
- `.gitignore` 增加根 `/dist/`；`desktop/dist/` 只作为脚本的中间输出目录。

### 验证

- 桌面 xUnit **251 条全过**（新增"已有现场数据时仍可恢复演示数据"）；手机
  `flutter test` **53 条全过**（新增同一口径的数据层回归）。
- 桌面安装包：静默安装到临时目录后 `Sinan.exe` 就位、桌面/开始菜单快捷方式目标正确；
  静默卸载后目录与快捷方式全部清理；欢迎页品牌图与中文文案目检通过；产物 58.0MB。
- 桌面 `Sinan.exe` 文件版本 `0.1.0.0`，界面版本 `v0.1.0`；绿色版 80.7MB。
- APK：versionName `0.1.0`、versionCode `17`（split 包 2017 / 1017 为 Flutter 的
  ABI 偏移），v2+v3 签名通过，证书 SHA-256 `c6c50f7f…`（与 v0.0.13 起的正式证书一致）；
  universal 32.7MB / arm64 12.5MB / armv7 11.9MB。

### 文档

- README / 双端 AGENTS / mobile README 的版本口径改为 `version.props` 唯一真源，
  打包说明同步到安装包 + 绿色版。

## v0.0.15（2026-11-29）release 正式签名 · 记住密码/自动登录 · 演示数据热更 · 账号系统重构/环形图交互/头像裁剪/联机提醒（桌面 v0.0.15 / 手机 v0.0.13）

- 版本号回到默认规则只升 patch：桌面 v0.0.14 → v0.0.15，手机 v0.0.12 → v0.0.13
  （撤回此前误升的 v0.1.0 与其 tag，用户要求版本仍停在 0.0.x）。

### Android release 签名（手机）

- `mobile/android/app/build.gradle.kts` 不再用 debug 证书签 release：改读本机
  `mobile/android/key.properties`（已 gitignore）指向的正式证书，RSA 4096 / 100 年，
  v2+v3 签名方案；缺 key.properties 时产出未签名包（不可安装），**不再静默回落 debug**。
- 本机新增 `keystore/sinan-release.jks`（公开仓库不入库）；证书 SHA-256 指纹
  `c6c50f7f…`，后续版本必须用同一份证书才能覆盖升级。
- 旧 debug 签名包（v0.0.12 及更早）与新包签名不同，升级前需先卸载；
  `aapt dump badging` 核对 versionName=0.0.13 / versionCode=14。
- 安装失败 -9477 的结论：那是手机的 Google FRP（恢复出厂保护）拦截，不是 APK / 签名
  问题；README 已写明处理步骤（开谷歌基础服务 + 登录重置前那个 Google 账号）。

### 登录体验（双端）

- 桌面：登录页工号默认回填上次登录值（去掉"记住工号"开关）；新增「记住密码」
  （Windows DPAPI CurrentUser 加密存 ui.json，不落明文，换机器/换 Windows 账户自动
  回落手输）；取消勾选、密码错误、改密成功三条路径即时清除已存密文。
- 手机：新增**自动登录**——登录一次长期保持，冷启动直接进主壳；只存用户 id +
  `sha256(userId:passwordHash)` 指纹，不存密码；退出登录、改密、账号停用即失效。
  首屏改品牌过渡页（磁勺 + 名称），不再先闪登录页；登录页工号默认回填上次账号。
- 测试：手机 auth_test +2 条（自动恢复/退出失效、改密指纹失效）。

### 演示数据热更（双端）

- 设置页「注入 / 关闭演示数据」点击后立即刷新全部页面，开启与关闭都不重启。
- 桌面：关闭走 `IssueRepository.Delete` 软删除（写 change_log，已配对手机下次同步收到
  删除）；`SeedBootstrapper` 幂等化（项目/机台/阶段 INSERT OR IGNORE，问题 UPSERT
  恢复 deleted_at），关闭后可再次开启。
- 手机：`LocalDb` schema v5 → v6 增 `issues.source_batch_id`，种子标 `seed`；
  新增 `clearDemoData()` 物理删除本机演示批次（含阶段/评论/附件记录/待传/冲突），
  `AppState` 注入后重载项目并 refresh。测试：demo_data_test +2 条（数据层闭环、状态层热更）。
- 手机 e2e `smoke.login` 冷启动断言同步放宽：有会话进主壳、无会话停登录页，两种都合法。

- 本次提交包含 0.0.11 → 0.0.15 全部变更，逐轮明细见下方各条目：
  - 账号系统重构：注册（双端）/修改密码/昵称头像/dev 开发者后门/顶栏账号菜单/退出并入账号；
  - 问题分布环形图：悬停浮起 + 中心与图例联动 + 入场扫入；
  - 演示数据手动化：种子拆两层，设置页"注入演示数据"按钮；
  - 环形图气泡飞窗修复（Popup→Adorner）与环绕式布局；
  - 头像裁剪（QQ/微信式圆形裁剪，双端）+ 头像圈裁半修复；
  - 顶栏手机图标每日联机提醒气泡；
  - 自包含傻瓜式分发（desktop/publish.ps1，免装 .NET）；
  - 登录错误三分开：账号不存在 / 密码错误 / 已停用（双端）；
  - README 截图全面刷新（桌面 16 张 + 手机 10 张）。
- 发布物：桌面 `desktop/dist/Sinan-desktop-win-x64.zip`（自包含，免装 .NET，v0.0.15）；
  手机 universal `app-release.apk`（32.6MB，分享首选）+ split 包
  `app-arm64-v8a-release.apk`（12.5MB）/ `app-armeabi-v7a-release.apk`（11.9MB），
  均为正式证书签名。

## 开发期（2026-11-29）登录错误区分 + 双端 release 包 + README 截图刷新（桌面 v0.0.14 / 手机 v0.0.12）

### 登录错误区分（双端）

- 登录失败不再统一提示"工号或密码不正确"：**账号不存在 / 密码错误 / 账号已停用**
  三分开（用户要求，封闭调试组无防枚举需求，现场排障不用猜）。
- 桌面 `UserRepository.AuthenticateDetailed` 返回错误码，登录窗就地翻译：
  "账号不存在：请核对工号；还没有账号可点下方「注册新账号」。" /
  "密码错误，请重新输入（区分大小写）。" / "该账号已停用，请联系管理员。"
  判定顺序：查无工号 → account_not_found；密码错 → password_wrong（最常见错误优先报）；
  密码对但停用 → user_disabled（停用名单不通过"试密码"暴露）。原 `Authenticate`
  语义保持（统一 null），配对/设备鉴权等调用方不受影响。
- 手机端同口径：`authenticateDetailed` + `LoginAttempt`，`AppState.login` 改返回
  错误文案（null=成功，与 register 同约定）；账号不存在时提示先在「同步」页连桌面端
  拉取账号。测试：桌面 +6 用例、手机 auth_test +1 用例（三种错误码全覆盖）。

### release 包与截图

- 桌面 `publish.ps1` 自包含包 v0.0.14（`dist/Sinan-desktop-win-x64.zip`，78MB）；
  手机 `--split-per-abi` release 包 v0.0.12+12（arm64 12.5MB / armv7 11.9MB），
  aapt 反查 versionName 确认。
- README 截图全面刷新：桌面 16 张（ui_smoke v0.0.14 明暗全集）+
  手机 10 张（模拟器装 release 包重截，含设置页 v0.0.12 版本号与暗色待办）。

## 开发期（2026-11-29）联机每日提醒 + 环形图气泡环绕 + 自包含发布（桌面 v0.0.13）

### 手机联机每日提醒（桌面）

- 顶栏手机图标每日首次打开主界面时弹出提醒气泡（挂按钮下方、箭头指向图标，
  Adorner 承载避免 Popup 重定位飞窗）：说明同步服务真实状态 + "扫码联机"按钮；
  点按钮、点图标或关掉气泡都记为当天已提醒（`ui.json` 的 `pairReminderDate`），
  同一工作日内不再打扰；`--seed-demo`（冒烟/演示）不弹。

### 环形图气泡改环绕式（桌面）

- 气泡不再跟随鼠标（会盖住扇区），改为**锚定悬停段外侧中角**：左半段气泡向左展开、
  右半段向右、上/下同理（象限展开由段中角方向向量决定），气泡矩形不与环体重叠；
- 位置按宿主窗口边界钳制（可超出控件范围但不出窗口）；切段时气泡沿环平滑滑动
  （指数趋近 ≈150ms，与扇区浮起同一节奏）；图例联动同样按段锚定。

### 傻瓜式分发（自包含发布）

- 同事拿 Debug 编译产物运行报 "You must install or update .NET"——目标机器没有
  .NET Desktop Runtime。新增 `desktop/publish.ps1`：`dotnet publish -r win-x64
  --self-contained` 把运行时打进 `dist/Sinan/`（约 178MB）并压缩为
  `dist/Sinan-desktop-win-x64.zip`（约 78MB）；接收方**解压双击 Sinan.exe 即用，
  无需安装任何 .NET**。`desktop/dist/` 已入 .gitignore。
- 验证：发布产物启动冒烟通过（登录窗正常、登录进主界面正常）。

## 开发期（2026-11-29）气泡定位修复 + 登录窗排版 + 头像裁剪（桌面 v0.0.12 / 手机 v0.0.11）

### 缺陷修复（桌面）

- 环形图悬停气泡随机飞到屏幕左上角：根因是 Popup 为独立 HWND，宿主窗口移动/DPI
  变化/关闭重开的间隙里重定位失败，会把 RelativePoint 的相对偏移当屏幕绝对坐标用。
  气泡改由 Adorner 承载（挂在 AdornerLayer，与控件同窗口同坐标系，跟随鼠标只改一次
  Arrange），不再有窗口级重定位路径；同时删掉 Popup 时代的补位计时器。
- 注册卡/编辑资料的头像圈只露一半：根因是 `Btn.Base` 固定 Height=30 且胶囊边框裁剪
  内容，56/84px 的头像圈被裁成 30px。两处显式覆盖 Height（56/84）。
- 登录窗底部"没有账号？注册新账号 / 手机端配对"由 Btn.Ghost 胶囊（带边框底色、
  与说明文字挤在一起）改为 `Btn.Link` 文字链接样式（主色 + 悬停下划线，无底框），
  切换文案拆为"说明文字 + 链接"两段渲染，与设计稿 p1 一致。

### 头像裁剪（双端，QQ/微信式）

- 新增裁剪交互：选图后先裁剪再落盘。桌面 `CropAvatarDialog`（拖动平移 + 滚轮/滑条
  缩放，圆形遮罩外压暗，缩放以圆心为锚，图片强制覆盖裁剪圆）；手机 `AvatarCropScreen`
  （单指拖动/双指捏合 + 滑条兜底，CustomPainter 圆形遮罩）。确认后按显示坐标反算
  原图圆内接正方形，输出 256×256 PNG，调用方直接落 avatars/ / 上传，删除旧的
  ImageResize 直压管线。
- 注册与"编辑资料"两个入口都接入裁剪；手机端选图源从 512px 提到 1024px 保证
  裁剪余量；输出统一为 PNG（此前手机上传 JPEG）。

## 开发期（2026-11-29）账号系统重构 + 环形图交互 + 演示数据手动化（桌面 v0.0.11 / 手机 v0.0.10）

### 账号系统（双端）

- 顶栏删除独立"退出"按钮：点击账号胶囊弹出玻璃态菜单（头像+昵称+角色头部、
  编辑资料、修改密码、退出登录）；退出不再二次确认，退出后可换任意工号登录（= 切换账号）。
- 登录窗单卡双模式：登录 ⇄ 注册（工号/昵称/密码/确认 + 可选头像），注册直写本地主库、
  成功自动登录；删除"演示账号 engineer / 123456"常驻提示与底部演示文案。
- 手机端登录改为查本地 users 副本（PBKDF2 校验，与桌面同格式互验），
  删除硬编码白名单；注册走 `/api/auth/register` 直达桌面主库（未配对时明确提示）。
- 新增角色 `developer`（开发者）：`dev / dev123` 后门账号替代 `engineer`——
  最高权限（含管理员全部能力）、不对用户展示（人员列表过滤）、注册保留名单拦截；
  老库升级幂等停用 engineer 保留历史（红线：人员停用不删除）。
- 修改密码闭环：桌面弹窗（旧密码校验+PBKDF2 重哈希）+ 手机设置页（在线改密）；
  契约新增 `POST /api/auth/change-password`，pull users 全量下发哈希供离线校验。
- 昵称与头像（schema v3：users.avatar + comments.author_name）：桌面"编辑资料"弹窗
  （头像压成 PNG 长边 256px 落 `avatars/`）+ 手机设置页 bottom sheet；
  头像走 `POST/GET /api/avatars`，手机端按文件名增量下载缓存；
  内置账号默认昵称"管理员"/"开发者"、头像为空（显示首字占位圆）。
- 同步契约 protocol 1 → 2；`comments.author_name` 让现场评论作者原文优先于 join 兜底
  （设备未绑定在册用户时不再丢作者名）。

### 演示数据手动化（mock 收拢）

- 种子拆两层：账号种子随启动幂等写入（保证可登录）；业务种子（57 条种子问题 +
  演示附件占位）改为「系统设置 → 数据与备份 → 注入演示数据」手动触发（手机端在设置页），
  空库时拒绝重复注入。新装库台账为空，登录窗/总览页提供空态指引。
- `--seed-demo` 启动参数复用同一条注入链路（UI 冒烟与现场演示用）。

### 问题分布环形图（桌面总览）

- 自绘 DonutChart 升级：悬停扇区沿中角浮起 + 提亮 + 其余段压暗（聚焦），
  CompositionTarget.Rendering 指数平滑过渡；180° 入场扫入动画（QuadraticEase）。
- 悬停气泡（Popup 玻璃态）：色点 + 项目名 + "N 台 · M 条" + 占比大字，跟随鼠标、
  边缘翻转；全部走主题令牌，明暗自适应。
- 联动：悬停扇区时中心数字切到该分项目数值与名称；图例行与扇区双向联动
  （MouseEnter 浮起对应扇区）。
- 设计稿同步：projects 页环形图改 SVG 分段（conic-gradient 无法分段 hover），
  新增"悬停演示"状态与 `dlg-password` / `dlg-profile` 弹窗、登录注册态（桌面+手机）。

### 契约与文档

- `shared/api/sync-api.md`：新增 register / change-password / update-name / avatars
  端点与 pull users 快照说明；`shared/db/schema.sql` 升 v3（users.avatar、
  comments.author_name），桌面 `SchemaVersion=3` 补幂等迁移、手机 local_db v5。
- 测试：桌面 244 条（新增注册/改密/停用/同步下发等 30 余条）、手机 47 条
  （新增 auth_test：PBKDF2 固定向量互验、登录查库、注册落库、头像缓存）全绿；
  ui_smoke 默认凭据 dev/dev123，e2e 同步更新设置页断言。

# 变更记录

## 开发期（2026-11-29）同步全链路专项测试 + 品牌图标统一（桌面 v0.0.10 / 手机 v0.0.9）

### 问题
- **服务端**：非 JSON Content-Type 的请求体（第三方探测工具常见）触发
  `InvalidOperationException` 冒成 HTTP 500、无错误码；配对与上行两个入口都中招。
- **服务端**：`conflict` 结果写进幂等回执。手机端响应在网络中丢失后按同一
  `clientOpId` 重发时，服务端把上次的冲突值打包成 `duplicate` 返回，手机端按
  已应用结算——冲突被静默吞掉，违反"冲突必须人工选择，禁止静默覆盖"红线。
- **服务端**：桌面详情页添加评论不写 `change_log`（只递增了 version）。
  手机端永远拉不到这次变更、版本号落后一条，之后对同一问题的每次修改
  都带着旧 `baseVersion` 上行，全部误报冲突；桌面评论也因此从不下行到手机。
- **服务端**：`Pair` 配对码的占用发生在建设备之后，两个请求并发提交同一码
  （现场两台手机扫同一张二维码）都会读到 `used=0`，配出两台设备。
- **服务端**：附件幂等只按 `attachmentId` 判重，同一 ID 换一个 `issueId`
  重传会拿到第一条的归属记录，照片被算到别的问题头上。
- **服务端**：`CreatePairCode` 注释与 `PairingSession` 都声称"生成新码会清掉
  旧的未使用码"，实现只清已用/过期——绕过 UI 会话的调用（测试、未来入口）
  会让旧码在 10 分钟内仍是可配对入口。
- **手机端**：下行型冲突（op=`pull`）"保留手机"用冲突行里的空 payload
  (`{}`) 重发 `issue/upsert`，服务端必然 rejected；这条垃圾操作永远留在
  队列里反复失败。
- **手机端**：下行型冲突"保留桌面"的 `settleOutboxFor` 把评论操作一起结算——
  评论是追加型、不带 `baseVersion`，推到桌面永不冲突，结算它等于把现场评论
  静默丢掉（本地还显示着，桌面却永远收不到）。
- **手机端**：`hasPendingFor` 把照片与评论也算进"有待传操作"：照片上传失败
  或评论待传时桌面来了新快照，就会误报下行型冲突——现场被迫处理一个并不
  存在的冲突。口径收窄为只认会撞乐观锁的阶段 / 状态 / 新建。
- **手机端**：`addConflict` 按 `(entity, entity_id)` 顶替旧行，下行型冲突会
  把同一问题还没处理的**上行型**冲突行顶掉，"保留手机"要重发的 payload 丢失，
  那次本机修改再也没有上传机会；现在只顶替同 `op` 的同类冲突。
- **手机端**：上行前不校验 outbox payload 可解析，库损坏时以空 payload 上行
  会把桌面阶段字段静默清成默认值；现在解析失败的操作跳过并计入失败提示。
- **手机端**：详情页"本机新建 · 待同步"与留痕"本机待同步"角标写死，
  同步完成后仍显示待同步，界面撒谎。
- **手机端**：顶栏与设置页品牌位是文字"司"字印章，与启动画面的磁勺图标不一致；
  Android 12+ 启动画面图标沿用各密度位图 PNG（最大 432px），420dpi 模拟器上
  系统放大到 200dp+ 后明显模糊。
- **测试工具**：Android 12+ 上 Flutter 输入框的浮动标签落在 EditText 的
  `hint` 属性（text/content-desc 为空），UI 回归脚本匹配不到"桌面端地址 /
  配对码"，在 API 36+ 模拟器上 `sync.status` 误报。

### 桌面端
- `SyncServer.ReadJsonAsync`：非 `application/json` 的 Content-Type 直接按
  400 `bad_request` 处理，不再 500。
- `SyncRepository.ApplyOperations`：`conflict` / `rejected` 不再写幂等回执，
  同 `clientOpId` 重发重新评估；`shared/api/sync-api.md` 第 5 节同步更新
  "回执语义"（duplicate 只覆盖已 applied 的操作）。
- `IssueRepository.AddComment`：事务提交后补写 `change_log`（含 comments 的
  完整快照）——手机端不再误报冲突，桌面评论开始下行到手机；同时接受可选
  `createdAt` 参数，`SyncRepository.ApplyComment` 把手机端现场时间透传落库，
  手机端按 (author, body, created_at) 指纹去重下行评论，同一条不显示两遍。
- `SyncRepository.Pair`：配对码改为 `UPDATE ... WHERE used=0` 原子占用，
  并发同码只有一台能配对成功（先占用后建设备）。
- `SyncRepository.SaveAttachment`：幂等判重补归属校验，同 `attachmentId`
  换 `issueId` 上传按 `bad_request` 拒绝，同归属重传仍幂等。
- `SyncRepository.CreatePairCode`：生成新码即作废之前全部配对码，
  与注释 / `PairingSession` 声称的"同一时刻只有一个可用码"语义对齐。
- 新增回归：`HTTP层_非JSON请求体_错误Content_Type_返回400不500`、
  `HTTP层_冲突与拒绝不写回执_重发重新评估`（含 applied 重发仍 duplicate 的反证）、
  `配对码_生成新码作废全部旧码`、`桌面添加评论_写change_log并递增版本`、
  `手机评论_带baseVersion落后也照常落库_现场时间透传`、
  `附件_同ID换问题上传_按归属不一致拒绝`。
- 版本 `0.0.9 → 0.0.10`（根 README 徽章同步）。

### 手机端
- `AppState.resolveConflict` 区分两类冲突：
  - **下行型**：保留手机 = `bumpOutboxBaseVersions` 把该问题全部待传操作的
    `base_version` 提升为桌面最新版本（协议第 5 节口径），不再新增空 payload
    垃圾操作；保留桌面 = 服务器快照覆盖本机 + `settleOutboxFor` 结算本机未传
    业务操作（照片保留在队列），冲突条目收敛。
  - **上行型**：保留手机仍走新 opId 重发真实 payload。
- `settleOutboxFor` / `bumpOutboxBaseVersions` 排除评论操作：追加型评论不参与
  乐观锁，保留桌面后现场评论照常上传，不再静默丢失。
- `hasPendingFor` 口径收窄为阶段 upsert / 状态 / 新建——评论与照片不再触发
  假的下行型冲突（照片上传失败也不再迫使现场处理不存在的冲突）。
- `addConflict` 只顶替同 `op` 的冲突行，下行型不再顶掉未处理的上行型冲突。
- `syncNow` 上行前校验 outbox payload 可解析：损坏操作跳过并计入失败提示，
  绝不以空 payload 污染桌面数据。
- **评论下行**：`applyServerIssue` 处理桌面快照的 `comments` 数组，按
  (author, body, created_at) 指纹去重合并；本机离线写的未传评论不被快照清掉。
  `addComment` 的 outbox payload 带上本地时间，桌面沿用现场时间落库。
- 版本基准提取抽成纯函数 `Rules.serverVersionsOf`（快照字段缺失/类型不对/
  非正数一律 0，由调用方跳过，绝不静默覆盖），`rules_test.dart` 补 3 条单测。
- 详情页溯源角标按 outbox 实时判定：`hasPendingFor` / 新增 `hasPendingComment`；
  State 订阅 `AppState`，同步完成后"待同步"自动变"已同步"，不再写死。
- 品牌图标统一：新增 `widgets/brand_mark.dart`（`BrandMark` +
  `LadleMarkPainter`，矢量复刻 `docs/branding/logo-2-ladle.svg`，圆环半径
  42→36 以适配自适应图标 66% 安全区），顶栏、设置页、登录页三处共用，
  与启动画面完全同源；顶栏圆形容器 `SinanSurface(color: BrandMark.plate)`。
- 启动图标矢量化：新增 `drawable/ic_launcher_foreground.xml`（vector，
  viewport 128 与 SVG 同坐标），自适应图标前景改指 drawable；删除 5 个密度的
  `ic_launcher_foreground.png` 位图（API 24/25 仍用预渲染 `ic_launcher.png` 兜底）。
  splash 与桌面图标在任意 DPI 下都清晰。
- **DB 层测试基建**：`LocalDb` 增加纯 Dart 测试注入点（`testDirectory` /
  `resetForTest`），dev_dependencies 引入 `sqflite_common_ffi` 用真 SQLite
  回归同步队列；新增 `test/sync_queue_test.dart` 7 条——保留桌面结算口径、
  hasPendingFor 口径、冲突行不互顶、bump 排除评论照片、评论下行指纹去重、
  快照覆盖不清未传评论。
- 测试工具 `tools/mobile_e2e/e2e/ui.py`：文本匹配纳入 `hint` 属性，
  `sync.status` 在 Android 16+ 模拟器恢复全绿。
- 版本 `0.0.8+8 → 0.0.9+9`（`pubspec.yaml` 与 `lib/app_info.dart` 两处一致）。

### 验证
- 桌面端 `dotnet build` 0 warning 0 error、`dotnet test` 220 条全过（累计新增 6 条）；
  `tools/ui_smoke --launch --restart --write-test`：6 页明暗双主题截图、
  新建→详情→阶段推进→手抄问题号删除全链路 PASS、圆角自检 warn=0；
  深挖复核轮 `tools/ui_smoke --launch` 全页导航 + 3 弹窗 + 暗色主题全绿。
- 手机端 `flutter analyze` 0 issue、`flutter test` 39 条全过（新增 10 条）、
  `flutter build apk` 成功；`tools/mobile_e2e/run.py` 13 PASS / 0 FAIL。
- **同步协议级 mock 测试**（Python 直连真实桌面端 5180）：46 项断言全过——
  ping/配对（错码/过期码/复用/非法 body/第 9 台 device_limit/停用即失效）/
  鉴权/create 幂等与 rejected 重发/stage 乐观锁与冲突重放/status no-op/
  comment/游标分页 hasMore/快照字段/附件上传幂等与 sha256 校验与 8MB 上限与下载。
  深挖复核轮再补 13 项：**并发同码配对恰好成功一台**、同码重放拒绝、
  附件同 ID 换问题 400、手机评论 created_at 透传指纹一致、评论 op 重放
  duplicate、conflict 重放重新评估不吞、游标超前空增量、limit=1 分页。
- **模拟器真机联调**（Android 17，`10.0.2.2:5180`）：22 项断言全过——配对、
  36 条种子下行、手机新建上行（主库重编三位序号）、push 型冲突"保留桌面 /
  保留手机"两条路径均收敛（主库最终值逐条核对）、相册照片上传落盘、
  杀桌面端离线新建 → 重启后 outbox 补传成功。
  深挖复核轮（桌面 v0.0.10 新 APK）：**评论双向同步闭环**——桌面 UI 真实
  添加评论（UIA 走 AddCommentCommand）→ 手机同步后详情页显示桌面评论；
  手机发评论 → "上行 1 条 · 下行 1 条" → 角标"评论待传"翻"评论已同步"；
  桌面主库 2 条评论、手机时间原样透传、指纹 0 重复；**push 型冲突真机回归**
  ——桌面直改版本制造乐观锁差 → 手机同步出现冲突卡片 → 精确点"保留手机"
  → 重发 applied → 桌面终值=手机值（owner/stage version 逐项核对）。
- 启动图标目检：launcher 图标与 splash（米色底 + 磁勺）边缘锐利、圆环清晰；
  登录页 / 顶栏 / 设置页三处品牌位与 splash 同源。
- 数据脱敏：本轮联调全部使用 P7391 虚构数据与 ASCII 测试文案，
  `tools/desensitize_scan.py` 0 命中（两轮复核均 0 命中）。



### 问题
- 手机端多张卡片在圆角处出现"凸起的小包"：`GlassCard` 把 `boxShadow` 与半透明渐变
  画在同一个 `BoxDecoration`，阴影紧贴圆角形成深色弧带；外层圆角与内层
  `ClipRRect(radius - 1)` 不同心，亮边被衬成月牙形亮斑。
- 机台取景框、切换总项目面板、同步冲突/队列条目、设置页主题按钮等
  仍各自手写圆角容器，阴影与裁剪各写一套，修一处不能覆盖其他页面。

### 手机端
- 新增 `widgets/surface.dart`：
  - `SinanShadow` 四档：`none` / `card` / `floating` / `glow`；浅色阴影 `#8A5A2B`
    alpha 0.05、blur 8、offset (0,2)，深色 black alpha 0.18、blur 10，
    页面不再手写 `BoxShadow`。
  - `SinanSurface`：用 `Container(clipBehavior: Clip.antiAlias)` 一次画背景/渐变/边框/
    阴影，并按同一个 `radius` 裁子元素；`margin` 放最外层，避免水波纹与阴影外扩。
  - `topHighlight` 只在直边段（左右各让出 `radius`）绘制，避开圆角，消除月牙形亮斑。
- `GlassCard` / `SinanChip` / `ThinBar` / `SectionTitle` 色条 / `DemoBadge` 全部改为组合
  `SinanSurface`；`shell_screen` 品牌方块与中间 `+` 按钮改用 `SinanSurface(glow)`，
  底栏全宽阴影保留。
- 页面级手写容器迁移：机台取景框、切换总项目面板、同步冲突卡片、同步队列条目、
  设置页主题按钮；登录卡片与各页卡片由 `GlassCard` 自动受益。
- 版本 `0.0.7+7 → 0.0.8+8`。

### 文档
- README 重新截图：桌面 16 张（新增手机扫码配对弹窗）、手机 10 张
  （新增扫码选机台、设置、待办暗色），替换全部旧图；`docs/images/` 与
  `docs/images/mobile/` 同步。
- `tools/ui_smoke` 修正登录截图时机：等控件树就绪后再截，避免拿到未渲染的黑帧。

### 验证
- 手机端 `flutter analyze` 0 issue、`flutter test` 29 条全过、
  `flutter build apk --debug` 成功；模拟器（1080×2400）逐页目检登录/待办/项目/
  台账/详情/新建/同步/机台扫码/设置，明暗两套圆角均无亮弧、无深色弧带。
- 桌面端 `dotnet build` 0 warning 0 error、`dotnet test` 214 条全过；
  `tools/ui_smoke` 圆角自检 108 行 0 警告，16 张截图重新生成。
- 真机（Xiaomi 2201122C）仍受 MIUI 输入注入限制，拍照/扫码/大写登录待人工点按确认。

## 开发期（2026-11-27）扫码配对 + 机台扫码 + 拍照与启动修复（桌面 v0.0.9 / 手机 v0.0.7）

### 问题
- 双端配对靠手输桌面端 IP + 6 位码，现场容易输错，换网络后更难。
- 手机端点拍照没反应：`image_picker` 抛出的 `PlatformException` 被上层吞掉，
  Android 清单又缺 `CAMERA` 与 `IMAGE_CAPTURE` 包可见性声明。
- 手机冷启动先闪一块纯黑（`launch_background` 用 `?android:colorBackground`，
  夜间模式解析为黑色，与浅色登录页不一致）。
- 「扫码选机台」顶部只是"待接入"占位，点击无反应。
- 登录页账号框没有浮动标签，与密码框不一致。

### 共享契约
- `shared/api/sync-api.md` 4.1 新增配对二维码载荷：
  `sinan://pair?v=1&url=<URL 编码的桌面端地址>&code=<6 位码>`；不承载 token，
  手输地址 + 码保留为兜底。

### 桌面端
- 新增 `QRCoder 1.9.0`（`PngByteQRCode`，纯托管 PNG，不依赖 GDI+）。
- 新增 `PairQrPayload` / `PairQrCode` / `PairingSession`：配对码只有一份未使用会话，
  设置页与顶栏弹窗共用，避免两处各自生成导致先显示的码立即失效。
- 顶栏新增手机图标（Segoe MDL2 `E8EA`，`PairPhoneButton`），点击直接弹出配对二维码；
  同步服务未运行时给出可读说明，不弹空窗。
- 「系统设置 → 移动端配对」卡片右侧改为白底二维码 + 6 位码 + 剩余有效期；
  未生成时显示占位态。二维码过期不自动续期，提示"重新生成"，
  防止手机已扫但未确认时换码失效。
- 登录工号不区分大小写（`WHERE employee_no=$no COLLATE NOCASE`），密码仍逐字一致；
  错误提示同步改为"密码区分大小写"。
- 版本 `0.0.8 → 0.0.9`。

### 手机端
- 新增 `mobile_scanner 7.5.0`；新增 `PairQrPayload.parse` 与 `PairScanScreen`：
  只扫 QR，非司南码不退出、底部给可读提示；相机权限被拒/启动失败有整屏说明与重试。
- 「同步中心」未配对态新增「扫描二维码配对」主按钮，扫到后自动填入地址与码，
  复用同一条 `AppState.pair` 链路（ping → `/api/pair` → 立即同步），手输入口保留。
- 新增机台扫码：`Rules.extractMachineCode` 从条码/二维码原文提取
  `{项目号}+3 位序号`（支持 Code128/39/93、QR、DataMatrix 等），
  `MachineScanScreen` 扫到后直接带回新建页；「扫码选机台」顶部取景框改为可点击，
  文案从"待真机接入"改为"点击打开相机扫码"。
- 拍照异常不再静默：`AttachmentStore.pickTemp` 把 `PlatformException` /
  `MissingPluginException` 翻成可执行的中文提示（权限被拒 / 无可用相机），
  新建页与详情页都接住并显示。
- `AndroidManifest.xml` 增加 `CAMERA`（`required=false`）与 `<queries>` 的
  `IMAGE_CAPTURE` / `GET_CONTENT` / `PICK_IMAGES`，修复 Android 11+ 包可见性导致的
  "点了没反应"。
- 启动底色固定品牌浅色 `#FBF6EE`（与 Flutter 首帧背景一致）；新增
  `values-v31` / `values-night-v31` 的 `windowSplashScreenBackground`，
  Android 12+ 不再按系统深色取纯黑。
- 登录页账号框补 `labelText: '账号'`，与密码框统一浮动标签：空框时提示在框内，
  聚焦/有值后上浮到边框缺口；读屏语义由 `labelText` 提供，去掉重复的 `Semantics`。
- 启动模式从 Flutter 模板的 `singleTop + taskAffinity=""` 改为 `singleTask` + 默认亲和性：
  空亲和性会在 Launcher / 通知重入时新建任务，最近任务出现多张司南卡片
  （每张一套 Flutter 页面栈）；`singleTask` 保证全局只有一个 MainActivity 实例，
  重入走 `onNewIntent` 并复用原任务。
- 登录工号不区分大小写（`toLowerCase()`），密码仍逐字一致。
- 版本 `0.0.6+6 → 0.0.7+7`（`pubspec.yaml` 与 `lib/app_info.dart` 同步）。

### 验证
- 桌面端 `dotnet build` 0 error / 0 warning；`dotnet test` 214 条全过
  （新增工号大小写 4 条）；实机截图目检顶栏二维码弹窗与设置页二维码卡片
  （白底、码值、倒计时正常）。
- 手机端 `flutter analyze` 0 issue；`flutter test` 29 条全过
  （新增二维码载荷 5 条、机台号提取 2 条）；`flutter build apk --debug` 成功；
  `aapt dump badging` 反查 `versionName=0.0.7`、`versionCode=7`、`CAMERA` 权限生效；
  merged manifest 确认 `launchMode=singleTask` 且无 `taskAffinity`。
- 真机（Xiaomi 2201122C）：启动截图已为品牌浅色、不再黑屏；
  登录页账号浮动标签与机台扫码入口已安装待人工点按确认（MIUI 拦截 adb 输入注入，
  无法自动点击拍照/扫码按钮）。

## 开发期（2026-11-27）手机端包体积优化（手机 v0.0.6）

### 问题
- 现场反馈 App 安装包太大：`app-debug.apk` 达 184MB，通用 release 包也有 53.8MB。
  拆包后确认体积几乎全在 `lib/`：三套 ABI（arm64 / armv7 / x86_64）各带一份
  `libflutter.so` + `libapp.so`，且 Flutter 默认以未压缩方式存 `.so`。
- 业务代码和资源不是大头：`classes.dex` 0.9MB、`res` 0.3MB、种子 JSON 35KB，
  Material / Cupertino 图标字体已被 tree-shake 到不足 9KB。

### 手机端
- `android/app/build.gradle.kts` 增加 `packaging.jniLibs.useLegacyPackaging = true`：
  APK 内 `.so` 压缩存储，安装时由系统解压；运行时行为不变，APK 传输体积约减半。
- 增加 `androidResources.localeFilters = ["zh", "en"]`：裁掉 AndroidX / image_picker
  自带的几十种语言字符串资源，只保留中文与英文兜底。
- 移除未使用的 `cupertino_icons` 依赖；`main.dart` 不再注册
  `GlobalCupertinoLocalizations`（现场端只用 Material 组件，MaterialApp 仍自动带
  `DefaultCupertinoLocalizations` 兜底），避免 Cupertino 全量语言表进入 `libapp.so`。
- 版本 `0.0.5+5 → 0.0.6+6`：`pubspec.yaml` 与 `lib/app_info.dart` 同步。

### 构建口径（现场发布）
```powershell
flutter build apk --release --split-per-abi --target-platform android-arm,android-arm64
```

### 验证
- `flutter analyze` 0 issue；`flutter test` 22 条全过。
- 体积对比（同一台机器、同一 Flutter 3.50）：
  - 优化前 debug：184MB；优化后 debug：85.7MB（`.so` 压缩生效）；
  - 优化前通用 release：53.8MB；优化后通用 release：24.6MB（-54%）；
  - 优化后 arm64 分包：8.8MB（-84%）；armv7 分包：8.5MB。
- `aapt dump badging` 反查 arm64 包：`versionName=0.0.6`、`sdkVersion 24`、
  `targetSdkVersion 36`、`INTERNET`、`native-code: arm64-v8a` 均正确；
  split 包的 `versionCode=2006` 是 Flutter 按 ABI 自动加的偏移（2000 + 6），属正常。
- `zipalign -c -P 16 -v 4` 通过（16KB 页对齐）。
- 本机无 Android 设备在线，未做真机安装回归；仅完成构建与静态校验。

## 开发期（2026-11-27）手机端去掉启动加载页（手机 v0.0.5）

### 问题
- 冷启动先出现全屏「司南图标 + 转圈 + 正在读取本机数据…」。本地 SQLite 通常几百毫秒
  就绪，这一页既拖慢首屏又没有信息量，用户要求删掉。

### 手机端
- `main.dart` 删除 `_BootScreen`，首帧直接进登录页；数据库/种子仍在后台 `state.init()` 里加载，
  读完 `notifyListeners()` 自动刷新（登录页「已同步 N 条」会跟着更新）。
- 登录不依赖初始化：`AppState.login` 本来就是内存校验，不查库；极端情况下先登录会短暂
  显示空列表，初始化完成即刷新。
- 读库失败保留 `_LoadErrorScreen`（可读原因 + 重试），不做静默空页面。
- 删除 `AppState._loading` / `loading` getter——唯一使用者是被删掉的启动页。
- 登录页品牌图标换成系统启动图标（`logo-2-ladle` 司南磁勺：橙色地盘 + 白色磁勺 +
  半透明圆环）的圆形矢量版，与 Android 12 启动画面那一枚一致；账号输入框删除
  「账号」浮动标签，保留人形图标与读屏语义，输入区更干净。
- 版本 `0.0.4+4 → 0.0.5+5`：`pubspec.yaml` 与 `lib/app_info.dart` 同步；`aapt` 反查
  `versionName=0.0.5`、`versionCode=5`、`minSdk 24`、`targetSdk 36`、`INTERNET` 生效。

### E2E 工具（`tools/mobile_e2e/`）
- `ensure_shell` 增加前台包名检测：设备停在桌面/其它应用时主动 `am start` 拉起司南，
  不再盲目按 back；修复覆盖安装后首次运行的「项目准备失败」噪声。
- `--install` 后先启动应用再跑用例，避免包替换触发的进程重启与第一次点击竞争。
- `goto_tab` 已在目标页（且无弹层）时直接复用，减少重复点击与 dump。

### 验证
- `flutter analyze` 0 issue；`flutter test` 22 条全过；`flutter build apk --debug` 成功。
- 模拟器覆盖安装后冷启动截图：直接显示登录页，无「正在读取本机数据」。
- E2E `--cold --module smoke` PASS 2；全量 15 条 PASS 15 / FAIL 0，用时 155.6s
  （优化前 207.6s）。

## 开发期（2026-11-27）手机端 UI 回归脚本（版本不变：桌面 v0.0.8 / 手机 v0.0.4）

### 问题
- 手机端每次人工回归都要「adb 点击 + 截图 + 看图判断」，一轮十几分钟且容易漏步。
  需要一套可复用的真机 UI 用例脚本，改完哪个模块几十秒内就能跑对应回归。

### 新增工具（`tools/mobile_e2e/`，不改业务代码）
- 零侵入方案：Python 标准库 + adb + `uiautomator dump`，不引 `flutter drive`/`integration_test`，
  不需要每次重编译安装；Flutter 文本在 `content-desc`，脚本按文本/正则定位控件。
- `e2e/adb.py`：adb 自动发现、设备选择、shell/exec-out、截图、安装、启停应用。
- `e2e/ui.py`：无障碍树解析（`UiNode`/`UiTree`/`UiSession`）、文本/正则/类型查找、
  轮询等待、点击可点击祖先、ASCII 输入、清空输入、软键盘收起、底栏 tab 点击。
- `e2e/runner.py`：`@case` 用例注册、`Context` 高层动作（登录、切页、切项目、台账重置、
  断言、跳过）、失败留截图 + UI 树、JSON 报告；dump 结果缓存复用（单次 dump 约 2.2 秒，
  复用后冒烟从 54 秒降到 18 秒）。
- `run.py`：`--list / --module / --case / --tag / --cold / --mutating / --install / --device /
  --json / -v`；退出码 0 通过、1 失败、2 环境错误。
- 15 条只读用例：`smoke.*`（登录、四页）、`todo.summary`、`projects.overview /
  consistency / subproject / switch / empty`、`ledger.search / filter / detail`、
  `sync.status`、`settings.open`、`nav.refresh`、`issue.form`（只开表单后取消，不落库）。
- 数字一律从界面实时解析并互相对账（项目页问题/倒挂 = 台账 chip = 筛出条数），不写死演示值；
  空项目自动临时切到有数据的项目，跑完恢复用户原项目。

### 文档与卫生
- 新增 `tools/mobile_e2e/README.md`（环境、用例表、参数、新增用例、常见问题）。
- `mobile/AGENTS.md` 第 7 节补 UI 回归命令，第 8 节交付清单加「改过界面要跑对应模块」。
- `.gitignore` 追加 `tools/mobile_e2e/artifacts/`、`__pycache__/`、`*.pyc`。

### 验证
- 模拟器 `emulator-5554`（1080×2400）全量 15 条：PASS 15 / FAIL 0 / SKIP 0，用时 205.6s。
- `--cold --module smoke`：冷启动停在登录页 → 自动登录 → 四页可达，PASS 2，用时 32.5s。
- 单用例 `--case ledger.filter`：PASS，10.5s。
- 本轮只新增测试工具与文档，未改 Dart/C# 业务代码，两端版本号不变。

## 开发期（2026-11-26）多总项目与切换（桌面 v0.0.8 / 手机 v0.0.4）

### 问题
- 数据库本来就按多项目设计（`projects` 表、`issues.project_id`），但全链路默认取第一条：
  桌面端各页面各查一遍 `GetMain()`，手机端查询不带项目条件。用户要求总项目能新增多个、
  两端都能来回切换，并明确切换入口放在总览头卡"进行中"标签右侧。

### 桌面端
- 新增项目上下文 `Sinan.App/Services/ProjectContext.cs`：当前项目唯一真源，选择持久化到
  `app_meta.current_project_id`，重启回到上次项目；切换后所有页面统一重建。
- `ProjectRepository` 新增 `ListProjects / Get / ListSummaries / CreateProject / CountMachines /
  WriteProjectChange`；`GetOverview / GetDashboard / GetReport / GetSubprojectDetail /
  LastImportDisplay` 支持 `projectId`；机台归组按项目号动态推导。
- 新建总项目自动创建 `01/02/03` 三个分项目，项目号按 `P + 4 位` 校验并拦截重复；
  建议号取已有 `P####` 最大值 +1。
- 总览头卡"进行中"右侧新增「切换项目 ⇄」胶囊按钮：弹窗列表点行即切换，底部提供"新建总项目"。
- 全部 ViewModel 按当前项目过滤：总览、工作台、台账、报表、分项目、详情、新建、数据交换、设置。
  台账问题号统一用 `项目号-三位序号`（`DisplayCode`），面包屑与标题同步跟随。
- Excel 导入预览/写库、导出范围与版式、同步上行项目归属均按当前项目；上行优先级
  `payload.project_id` → 机台号前缀推导 → 主项目兜底。
- `TextUtil` / `SubprojectRules` 泛化：支持任意 `P####` 项目号，保留 P7391 单参兼容入口与
  `P73913118 → 待确认` 旧口径。
- 新增弹窗：`ProjectSwitchDialog`（切换）、`ProjectCreateDialog`（新建）；离屏渲染回归补两个场景。
- 手机新建问题的 `seq_no` 改为**按总项目独立编号**：P7392 的第一条从 `001` 开始，
  不再继承 P7391 的 `040`；切换弹窗列表行补 `AccessibleName`（项目号 + 名称 + 规模 + 当前），
  读屏与自动化可逐行定位。

### 手机端
- `LocalDb` 升 `v4`：新增 `projects` / `subprojects` 表与 `issues.project_id`；升级旧库统一归演示项目；
  首启种子写入 `PRJ-P7391` + `SUB-P7391-01/02/03`（与桌面 id 一致，避免同步重复建档）。
- 新增 `models/project.dart`、`data/project_repository.dart`：项目列表、切换用实时规模、下行 upsert。
- `Rules` 泛化项目号/机台号/归组：`resolveSubproject/isMachineCode/machineSeq` 支持按项目号校验，
  保留 P7391 默认参数兼容既有测试；新增 `projectCodeOfMachine`。
- `IssueRepository` 的 `all/stats/machines/recentAttachments` 全部按 `projectId` 过滤；
  新建问题写 `project_id` 并入 outbox payload；下行 issue 按 `projectId/projectCode` 归属，
  老 change_log 缺项目字段时按机台前缀回推。
- `AppState` 增加项目列表、当前项目、`switchProject`；当前选择存 `sync_meta.current_project_id`。
  同步下行同时处理 `project` / `subproject`，同步完成后重载项目字典。
- 项目页 hero 顶栏新增「切换」入口（底部弹层，点行即切），切换后重载本项目现场照片与分项目数据；
  待办、设置、登录、机台选择、新建问题文案全部改绑当前项目号。
- 手机端不新建总项目：桌面端是主库，新项目创建后经同步下发。

### 验证
- 桌面 `dotnet build desktop/Sinan.sln -c Debug`：0 error / 0 warning；`dotnet test` 210 条全过
  （新增 2 条：多项目下手机新建问题按项目独立编号、连续新建总项目并自动建 01/02/03）。
- 手机 `flutter analyze` 0 issue；`flutter test` 22 条全过；`flutter build apk --debug` 生成。
- 版本：桌面 `0.0.8`、手机 `0.0.4+4`（两端各自独立，只升 patch）。

## 开发期（2026-11-26）局域网同步打通（桌面 v0.0.7 / 手机 v0.0.3）

### 问题
- MVP 唯一整块缺失是联机：桌面端没有监听服务，手机端 outbox 只在本机累积，
  设置页与同步中心都只能显示"未启用"。用户要求补齐项目剩余部分。

### 契约与共享层（`shared/`）
- `shared/api/sync-api.md`：新增同步协议唯一真源（协议版本 `1`）——
  `GET /api/ping`、`POST /api/pair`、`POST /api/sync/push`、`GET /api/sync/pull`、
  `POST/GET /api/attachments/...`；上行结果 `applied / conflict / rejected / duplicate`。
- `shared/db/schema.sql`：`devices` 增加 `platform`、`user_id`；新增
  `sync_receipts(device_id, client_op_id, result_json, created_at)` 做上行幂等。
- 桌面 `Database.SchemaVersion` 升 `2`，启动时按 `PRAGMA table_info` 幂等补列；
  全新库直接按最新 DDL 建表。

### 桌面端
- `Sinan.Data/Sync/SyncModels.cs`：配对码、设备、上行操作/结果、增量变更 DTO。
- `Sinan.Data/Sync/SyncRepository.cs`：配对码生成与一次性消费、令牌 SHA-256 鉴权、
  设备上限 8 台、上行落库（新建 / 阶段 / 状态 / 评论）、回执幂等、按 `change_log.seq`
  增量拉取、附件落盘（`attachmentId` 幂等 + 可选 sha256 校验）。
  - 手机新建问题保留手机 `local-*` ID 作主键，`seq_no` 由桌面按当前最大数字序号 +1 重编三位；
  - 阶段/状态用 `baseVersion` 判乐观锁，落后返回 `conflict` + 桌面当前值；
  - 手机 `saveStage` 顺带的同状态操作直接 `applied`（no-op），不误报冲突。
- `Sinan.App/Services/SyncServer.cs`：内嵌 **Kestrel**（.NET 共享框架，非第三方包）监听
  `5180`，不用 HttpListener/HTTP.sys，非管理员也能绑定局域网 IP；启动失败只记日志，
  设置页如实显示原因。
- 组合根装配 `SyncRepository` + `SyncServer`，退出时释放；登录页「手机端配对」改为显示
  真实监听地址与服务状态；数据交换页删除未绑定的过时同步状态属性（不再出现“当前未监听”）。
- 手机端登录页底部读真实配对配置：已配对显示桌面端地址，未配对如实显示“离线”，
  不再写死“未配对”。
- 系统设置「移动端配对」卡改为真实可用：服务状态、监听地址、6 位一次性码（10 分钟倒计时）、
  已配对设备列表（在线按最近 2 分钟同步请求判定）、移除设备。
- 新增 `SyncRepositoryTests` 8 条：配对码一次性、手机新建重编序号、同 `clientOpId` 幂等、
  阶段/状态冲突、增量游标、附件幂等与 sha 校验、移除设备令牌失效。

### 手机端
- `LocalDb` 升 `v3`：`outbox` 增加 `base_version`；新增 `sync_meta`（地址/设备/令牌/游标/
  上次同步）与 `conflicts`（冲突原文 + 桌面当前值）。
- 新增 `data/sync_client.dart`：地址归一化、ping 校验协议、配对、上行、下行、照片上传，
  全部 8 秒超时；错误转可读 `SyncException`。
- `AppState` 增加同步编排：配对 → 上行（业务操作 → 照片）→ 按游标下行 → 结算队列；
  冲突写 `conflicts` 表；「保留手机」用桌面版本号重发，「保留桌面」用桌面快照覆盖本机。
- 同步中心重写为真实页面：地址/配对码输入、连接状态、立即同步、待传队列、冲突二选一、
  上次同步时间；不写假进度、不伪造"已同步"。
- **版本号语义修正**：手机本地写操作不再递增 `version`——它是主库版本号，
  本地递增会让上行 `baseVersion` 比桌面大，误报冲突。
- `saveStage` 不再顺带入队 `issue/status`：问题状态由主库按同一套 `StageRules` 推导，
  避免两端推导时序不同造成状态来回覆盖。

### 仓库卫生
- 修复根 `.gitignore` 的 `data/` 规则误伤：改为 `/data/`、`/source/` 锚定根目录。
  原规则会匹配任意层级的 `data` 目录，导致 `mobile/lib/data/`（本地库 / 仓储 / 同步客户端）
  与 `desktop/tests/Sinan.Tests/Data/`（4 个数据层测试）整目录被忽略、从未入库；
  别人 clone 后手机端无法构建、桌面测试缺文件。

### 验证
- `dotnet build desktop/Sinan.sln -c Debug`：0 error / 0 warning。
- `dotnet test`：208 条全过（新增 8 条同步数据层用例 + 1 条 HTTP 层集成用例）。
  HTTP 用例真实起 Kestrel、走 ping / 401 / 配对 / 上行幂等 / 下行游标 / 附件上传下载。
- 实机启动桌面端 + 本机 HTTP 脚本走完整链路：ping、配对、配对码单次有效、
  新建上行、幂等重发、下行快照、阶段上行、同状态 no-op、旧版本冲突并带回桌面值、
  照片上传与幂等、坏令牌 401，全部通过。
- 手机端 `flutter analyze` 0 issue、`flutter test` 22 条全过、`flutter build apk --debug` 生成。
- 已知边界：外网访问、桌面端向下推送附件、扫码仍未做；冲突必须人工处理，不静默覆盖。

## 开发期（2026-11-26）数据交换页复刻 + 系统设置页修复（桌面 v0.0.6 / 手机 v0.0.2）

### 问题
- 用户并排目检后指出：登录页关闭按钮停在左右分栏中缝（根 `Grid` 分 52*/48* 两列，
  按钮未设列，默认落进第 0 列的品牌区右缘），未贴整窗右上角。
- 数据交换页（导入 / 导出）与设计稿 p3、p4 差距明显：卡头全部用了「底色 + 下边线」的
  band 风格（设计稿 `.card-h` 是透明底、无分隔线）；步骤条圆点 22px、连接线固定 26px、
  当前步无 3px 光晕；导出范围 / 输出格式的选项没有 `.rd` radio 圆点；导出页左列三张卡
  过高，选项卡被裁；右侧迷你表列宽固定，宽卡右侧留大片空白。

### 改动（`Views/LoginWindow.xaml`、`Views/ExchangePage.xaml`、`Themes/Sinan.Controls.xaml`、
`ViewModels/ExchangeViewModel.cs`）
- 登录页：关闭按钮补 `Grid.ColumnSpan="2"`，保持右上角 `Margin="0,8,10,0"`，不再压在中缝。
- 数据交换顶部：去掉「模式切换 + 最近导入 + 打开数据目录」整张卡片外壳，改为无卡横条——
  设计稿 app-main 的第一块内容就是步骤条，这里保持同样的视觉层级。
- 卡头统一改回设计稿 `.card-h`：透明底、无分隔线、图标 20×20 + 标题 12.5px 700；
  卡底条（`.card-f`）保留 CardWell 通栏，圆角按同心半径 13 → 19（外层 20 − 边框 1）。
- 步骤条按 `.steps` 重写：圆点 20px、当前步外套 26px `PrimaryDim` 光晕、当前步文字加粗变
  `Brush.Fg`、连接线用 `*` 列真正铺满（`margin 0 10px`），外层卡片 `padding 12px 16px`。
- 校验结果空状态重做：42×42 圆角图标框 + 「还没有校验结果」+ 一句说明，替换原来的一行小字；
  有预览时的「N 条提示 / N 条阻断」改绑 `Preview.WarningCount / ErrorCount`，不再写死「0 条」。
- 源文件卡：未选文件时只在卡内保留一个主按钮（原来卡头与空状态各一个，重复且违反
  「一屏一个主操作」）；已选文件后卡头显示「更换文件」。
- 导出范围 / 输出格式：ListBox 项模板补 `.rd` radio 圆环（14px，选中内点 6px 主色）；
  范围「有现场照片的问题」加「演示」徽标、版式「客户原表版式」加「推荐」徽标
  （`ScopeOption.Badge` / `LayoutOption.Badge`，空串不显示）。
- `Sinan.Controls.xaml` 新增 `Switch` 开关样式（设计稿 `.sw`：32×18 轨道 + 13px 圆点，
  选中 `PrimaryDim` 底 + `Primary` 边、圆点右移；禁用但保持开启时只压 0.8 透明度），
  替换选项区原来的「固定」chip；「覆盖原始 xls 文件」仍是禁用开关 + 「不支持」，
  不伪造未实现的能力。
- 导出页左列紧凑化（选项 padding 7,5、行距 4/8、卡头 margin 14,10,14,6），
  1440×900 下选项卡 5 行与说明文字完整可见；仍保留整列滚动（设计稿同样是 `overflow:auto`）。
- 右侧迷你表「存在问题 / 解决措施」改 `1.1* / 1*` + `MinWidth 150/140`，多余宽度由这两列
  吃掉，表格铺满预览卡；规则说明（回写 / 照片）移出滚动区、常驻卡底上方。
- 导入页两列比例按设计稿 `grid-import` 调为 1 : 1.25。

### 验证
- `dotnet build desktop/Sinan.sln -c Debug` 0 error / 0 warning；`dotnet test` 199 条全过。
- ui_smoke 全页截图（明/暗 19 张）：导入 / 导出页逐张目检，1440×900 下步骤条、卡头、
  选项圆点、迷你表对齐正常；四角 6× 放大复查步骤条卡角、列映射卡底条、预览卡底条，
  无破角/露白。
- 圆角自检 `[圆角自检·页面切换]` 全部「通过」，无新增 WARN。
- 功能缺口如实保留：导出范围 4 项（设计稿 5 项）、输出格式 3 项（设计稿 4 项）、
  选项 5 行（设计稿 6 行）、列映射「手动调整」/ 校验「导出校验报告」未实现，
  均未用假控件补齐。

### 系统设置页修复（同日追补，`Views/SettingsPage.xaml`、`Views/SettingsPage.xaml.cs`、
`App.xaml`、`Themes/Sinan.Light.xaml`）
- 问题：①卡片头是透明底 + 无分隔线，与设计稿 `.card.fold .f-h` 的浅底 + 1px 底线不符；
  ②表单标签左对齐、与值之间空一大截；③数据源路径是一行裸文本，设计稿是胶囊只读框；
  ④左侧目录选中项没有 `.setnav a.on` 的 2px 主色左竖条、字号偏大 0.5px；
  ⑤「危险操作」3px 红条写 `CornerRadius="19,0,0,19"` 被 WPF 钳成椭圆（KxRadiusAudit WARN）；
  ⑥左侧目录不随内容滚动联动，用户滚到「提醒与逾期」时目录还亮着「数据与备份」；
  ⑦按 Alt 出现 WPF 系统焦点虚线框，整块右侧内容区被套一圈（ScrollViewer 获得键盘焦点）。
- 改动：
  - 卡头统一 `Set.CardHead`（`Brush.PanelSoft` 底 + `Brush.SepLine` 1px 底线 + 19px 上圆角），
    图标 20×20 `PrimaryDim` 底、标题 12.5px 700，与设计稿 `.f-h` 同档；
  - 行标签 `Set.Label` 统一 86px、右对齐、11px muted；数据源 5 行路径改为
    `views:KxCapsuleBorder` 胶囊（26 高、`Brush.Input` 底、1px 边、`Padding 9,0`），
    路径单行省略 + ToolTip 全路径；行距压到 6，5 行路径在 1440×900 内不撑高卡片；
  - 左目录项字号 11，条目模板 `BorderThickness` 常驻 `2,0,0,0`（默认透明、选中换
    `Brush.Primary`），只换画刷不改布局，等价设计稿 `inset 2px 0 0 var(--primary)`；
    补 `AutomationProperties.Name="{Binding Label}"`，6 项不再同名；
  - 「当前账号」与「在册人员」合并为「人员与角色」一张卡，「外观」并入「关于与许可」卡底，
    目录 6 项与右侧卡片一一对应，不再出现设计稿没有的独立「外观」卡；
  - 「危险操作」红条改 3px 直角 `Border` + 外层 `views:KxRoundedClip.Radius="19"` 裁剪：
    红条跟着卡片圆角收口，不再被 WPF 分别钳成椭圆，KxRadiusAudit 设置页 WARN 清零；
  - 目录 ↔ 滚动双向联动：点击定位改用 `StackPanel`（滚动内容）坐标系
    （`TransformToAncestor(ContentScroll)` 拿到的是内容坐标，加当前 offset 会滚过头），
    并设 300ms 抑制窗口，避免点到「关于与许可」滚到底后目录立刻跳回「危险操作」；
    手动滚动时反查最后一张卡顶 ≤ offset+16 的卡片回写高亮，滚到顶/底直接给首尾项；
  - `App.xaml` 用 `Style x:Key="{x:Static SystemParameters.FocusVisualStyleKey}"` +
    空 `ControlTemplate` 覆盖全局系统焦点视觉，按 Alt 不再出现虚线框；按钮/列表项原有
    `FocusVisualStyle="{x:Null}"` 保持不动，键盘焦点仍由 hover / selected / 主色描边反馈。
  - `Sinan.Light.xaml`：`Brush.PanelSoft` 由 `#94FFFAAF`（偏黄绿，色值笔误）按设计稿
    `rgba(255,250,242,.58)` 改为 `#94FFFAF2`，卡头浅底恢复暖白。
- 验证：`dotnet build` 0 error / 0 warning；`dotnet test` 199 条全过；ui_smoke 明/暗
  各一轮截图逐张目检，设置页卡头、右对齐标签、路径胶囊、目录竖条与设计稿一致；
  圆角自检 `[圆角自检·首屏渲染/页面切换]` 全部「通过」，无 WARN；路径胶囊两端、
  目录竖条、危险操作红条按 5× 放大目检无破角/露白。
- 说明：设置页比一屏长，点击靠下的「移动端配对 / 关于与许可」时页面只能滚到底
  （实测最大 offset 677 < 卡片内容坐标 872），这是页面长度决定的正常行为，不额外留白。

### 版本
- 桌面端：`0.0.5 → 0.0.6`（`desktop/src/Directory.Build.props`）；手机端保持 `0.0.2`。

## 开发期（2026-11-26）全站字号与模块比例对齐设计稿 + 四层柔光背景（桌面 v0.0.5 / 手机 v0.0.2）

### 问题
- 用户并排目检设计稿与实机后反馈两点：①背景渐变与设计稿不一致——设计稿左上暖橙、
  右上淡青、底部暖橙收口，实机光斑方向相反且半径只有 420–620px；②整屏字号与模块
  比例偏小，与设计稿并排看明显"缩水"，且不只是总览页。
- 逐页量测后确认差异不是"整体统一偏小"：总览页 hero 标题 18（设计稿 19–20）、
  分项目卡数字 15（设计稿 16）、标签 9.5（设计稿 10.5）偏小；但工作台 KPI 数字 30
  （设计稿 22）、四阶段数字 30（设计稿 25）反而偏大，台账行高 41、详情阶段行高 50
  也比设计稿 32 / 40 更松。因此按"逐元素校准"处理，不做全局等比放大。

### 改动
- `Themes/Sinan.Light.xaml` / `Sinan.Dark.xaml`：背景柔光重写为设计稿 `extra.css`
  598–605 行的四层——左上 1100×700 琥珀 26%（暗 24%）、右上 900×640 深青 16%（20%）、
  底部 1000×720 暖橙 18%（14%）、整窗 135° 线性薄染（明 8%/5.5%，暗 9%/9%）；
  新增 `Brush.MeshTint`，径向画刷改用相对比例 Center/Radius，铺满即等价 CSS。
- `MainWindow.xaml` / `LoginWindow.xaml`：光斑从"主体区三个 Ellipse 手摆位置"改为
  跨全窗四个 `Rectangle` 依次叠放，顺序与 CSS 一致（tint → A → B → C），顶栏/底栏
  半透明透光；登录页同步铺四层，品牌区渐变对齐 `.login-brand`。
- 全局字号 Token（明暗同值）：H1 19→20、H2 12.5→13.5、Body 13.5→14、Small 11.5→12、
  Tiny 10.5→11；14 个页面/弹窗内写死的 FontSize 统一上调一档（KPI 大数字单独控制）。
- `OverviewPage.xaml`：hero 卡 padding 16,14、seal 44→52、标题 18→20、KPI 数字 19→20；
  分项目卡 padding 15,13、数字 15→17、标签 9.5→10.5；图表区高 424→440、左右比例
  2.95→2.9、donut 160→170；卡片间距 12→14。
- `DashboardPage.xaml`：焦点卡与 4 张 KPI 卡按设计稿放大（图标 38→42、KPI 数字 22→24），
  四阶段内卡数字 25→27、责任人条形行距与进度条加粗；数据待处理行高 30→32，
  整页在 1440×900 内刚好一屏（底部不再压到 Dock）。
- `IssueListPage.xaml`：筛选卡 padding 14,10、搜索/下拉/按钮高 30、chips 行距 6；
  行单元格 padding 8,2、标题 12.5，行高约 41→40。
- `IssueDetailPage.xaml`：摘要卡 padding 16,13、seal 50、标题行高 23、chips 行距 7；
  阶段行 padding 0,6、阶段备注卡 12,8，行高约 50→45。
- `Sinan.Controls.xaml`：表头高 36→32；Card 玻璃渐变沿用暖白 + 亮边三层，不加 Effect。

### 验证
- `dotnet build` 0 error / 0 warning；`dotnet test` 199 条全过。
- ui_smoke 全页截图（明/暗 19 张）：总览、工作台、台账、交换、报表、设置、详情、
  分项目、两个弹窗逐张目检；1440×900 与 1280×800 各看一次，详情页卡底主操作常驻可见。
- 圆角自检 `[圆角自检·…]` 全部"通过"，无 WARN。

### 版本
- 桌面端 `0.0.4 → 0.0.5`（`desktop/src/Directory.Build.props`）；手机端保持 `0.0.2`。

## 开发期（2026-11-26）详情页卡底操作被底部 Dock 遮挡修复（桌面 v0.0.4 / 手机 v0.0.2）

### 问题
- 问题详情页把整页（摘要卡 + 主体）放在一个 `ScrollViewer` 里，1440×900 下内容比可视区
  高约 50px；卡底「编辑主信息 / 填写阶段 / 删除」只露出一半、紧贴底部悬浮 Dock，
  看起来像被导航条压住。1280×800 与编辑态展开时更明显。

### 改动（`IssueDetailPage.xaml`，对齐设计稿 p2 的固定一屏结构）
- 根 `ScrollViewer + StackPanel` 改为 `Grid` 固定行：摘要卡 Auto、编辑区 Auto、
  就地提示 Auto、主体 `*`。
- 左卡按设计稿改为「卡头 Auto / 内容区 `*`（内部 `ScrollViewer`）/ 卡底操作 Auto」，
  「填写阶段」等操作常驻可见，阶段行 / 备注 / 规则在卡内滚动。
- 右栏倒挂 / 机台 / 留痕改为内部滚动（三行 Auto），小窗口与编辑态展开时不溢出。
- 删除右栏底部冗余的「数据来源」卡：源行/批次已在「修改留痕」的创建记录与摘要卡
  副标题中显示，重复展示会把右栏撑出滚动条。

### 验证
- `dotnet build` 0 error / 0 warning；`dotnet test` 199 条全过；脱敏扫描 PASS；
- ui_smoke 明/暗全页截图无回归；详情页在 1440×900、1280×800、明/暗主题、编辑态展开下
  逐张目检：卡底三个操作始终完整可见，左卡与右栏各自内滚，底部 Dock 不再遮挡；
- 圆角自检通过（历史遗留的「3px 进度条圆角」WARN 与本轮无关）。

### 版本
- 桌面端 `0.0.3 → 0.0.4`（`desktop/src/Directory.Build.props`）；手机端保持 `0.0.2`。

## 开发期（2026-11-25）桌面端文本清晰度整改（桌面 v0.0.3 / 手机 v0.0.2）

### 根因
- WPF 分层窗口（`AllowsTransparency=True`，`WS_EX_LAYERED`）会强制关闭 ClearType，
  整个窗口的文字退化为灰度抗锯齿；100% DPI 下 9~11.5px 中文明显发虚
  （登录页数据文件路径、演示账号、数据目录最典型，其他页面同样受影响）。
- 第二层根因：`DropShadowEffect` 会把"元素 + 整棵子树"先渲染到离屏位图再合成，
  位图面同样不支持 ClearType。实测同一登录卡片：有 Effect 时文字亚像素色偏指标 1.32，
  摘掉后 5.84（与卡片外持平）。两层叠加导致卡片内文字比卡片外更糊。

### 改动
- 主窗 / 登录窗 / 6 个业务弹窗：override `UseLayeredWindow => false`，关掉分层窗口，
  改走 `SetWindowRgn` 物理圆角（半径取 `Fn.ShellRadius=18`）恢复 ClearType；
  非分层窗口设主题底色，最大化时清除 Region、还原重挂、跨屏 DPI 变化重算。
- `Kaleidoscope.UI`：`ChromeBorderlessWindow` 新增 `UseLayeredWindow` 虚属性与非分层分支；
  `ChromeDialogWindow` 非分层分支补 `DpiChanged` 重算 Region、非分层时不再给骨架卡片挂
  `Fx.WinShadow`（投影本就被 Region 裁掉，挂 Effect 只会把弹窗文字位图化）。
- **全局摘除含文字容器的 Effect**：`Card` 样式、`Btn.Primary`（hover 改为
  `Brush.PrimaryGradHover` 提亮）、`Nav.Item` 选中态、ComboBox 下拉 Popup、底部导航胶囊；
  登录页品牌印章（纯图形、无文字）保留 `Fx.PrimaryGlow`。柔影由页面底层柔光斑承担。
- 明/暗主题补 `Brush.PrimaryGradHover`；`Brush.CardWell` 改完全不透明
  （明 #80FCF7EF→#FCF7EF，暗 #0AFFFFFF→#2E2218），表格/表单文字恢复 ClearType。
- 全局：窗口根加 `UseLayoutRounding=True` + `TextOptions.TextFormattingMode=Display`；
  明主题 `Brush.Muted` #7D6E5E→#6B5C4B、`Brush.Faint` #A89A88→#8F806C。
- 登录页：数据文件路径 10→10.5、演示账号 9.5→10.5、数据目录/首次登录提示 10→10.5、
  底部说明 10.5→11、品牌副标题/说明 11→11.5，数字标签 10.5→11。

### 验证
- `dotnet build desktop/Sinan.sln -c Debug` 0 error；
- `dotnet test desktop/tests/Sinan.Tests/Sinan.Tests.csproj -c Debug` 199 条全过；
- `tools/ui_smoke` 明/暗 20+ 张截图逐页目检：登录、总览、工作台、台账、数据交换、
  报表、设置、详情、分项目、新建/导出弹窗；四角 3x 放大目检，圆角自检通过；
- 像素级抽检：登录卡文字亚像素色偏 1.32→5.84、台账表格 0.62→5.40、暗色表格 5.54，
  与顶栏无 Effect 区域（11.51）同一量级，确认 ClearType 已恢复；
- 实机验证最大化/还原、1280×800 最小尺寸、弹窗开合，Region 圆角与布局均正常。

### 版本
- 桌面端 `0.0.2 → 0.0.3`（`desktop/src/Directory.Build.props`）；手机端保持 `0.0.2`。

## 开发期（2026-11-25）双端界面按设计稿逐页对齐（桌面 v0.0.2 / 手机 v0.0.2）

对照 `docs/ui_design_mockups.html`（单方案 C 晨光现场 · 精致玻璃态）逐页核对并重构，
统计数字全部实时查询，未实现的能力一律标注"未启用 / 待接入"，不放假开关与假同步状态。

### 桌面端（WPF）
- 全局壳层：玻璃态背景、侧栏与顶部胶囊、卡片圆角/间距/字号按 `docs/_build/extra.css` 统一。
- 项目总览：新增自绘 `DonutChart` 问题分布、分项目卡片、阶段填写率、照片分布；
  新增 `PaletteBrushConverter` 把 Token 颜色交给 XAML 绑定；数字来自 `ProjectRepository` 实时查询。
- 工作台：今日待办与风险清单按设计稿重排，KPI、阶段进度、负责人视图同步调整。
- 问题台账：筛选条、列宽、风险标签、行高按设计稿；详情入口与双击行为保留。
- 问题详情：改为只读摘要 + 四阶段只读行 + 「填写阶段」弹窗，四阶段仍单独建表，
  保存继续走乐观锁与审计，不在页面里另写状态推导。
- 分项目：设备表改 `ListBox` 自绘，机台分组、问题行与展开态对齐设计稿。
- 数据交换：保持「一个入口、两种模式」；导出范围 4 种、版式 3 种；
  设计稿里的「照片包 ZIP / 覆盖原文件」如实标注**不支持**。
- 统计报表 / 系统设置：左侧固定目录 + 右侧卡片纵向排列，滚动定位；
  危险操作卡说明 MVP 不提供一键清空。
- 登录页：补「演示账号：engineer / 123456 · admin / 123456」提示条（单行不换行）。

### 手机端（Flutter）
- 登录：文案改「工号登录」，补「未配对 · 数据先存本机」+ 离线 chip、
  「离线可用范围」卡（缓存条数实时取 `state.issues.length`）、版本页脚。
- 待办：第二行 KPI 改「今日已记录」（按 outbox 今日写入实时算）；
  待办卡补阶段日期、「距计划日已过 N 天」与「去处理 ›」；
  最近同步卡如实显示未同步，点「查看 ›」切到同步 tab。
- 台账：筛选 chips 带实时计数（全部 / 倒挂 / 文本 / 有照片 / 逾期）+ 分项目第二行；
  卡片改为「倒挂 / 逾期 + 机台 + 状态」+ 标题 + 措施摘要 + 设计/装配阶段摘要。
- 详情：四阶段压成四行只读列表，点行进「推进阶段」bottom sheet
  （阶段分段 + 阶段结果 + 责任人/计划 + 实际完成 + 备注）；
  倒挂用一句话说明「设计晚于装配 N 天」；现场记录显示「真实 / 总数 张」并标注含演示；
  底部固定「扫码 + 推进阶段」，扫码未接入时明确提示可用台账搜索或机台列表。
- 新建：机台卡已选态「已选择 / 重新选 ›」；字段顺序改为存在问题 / 解决措施 /
  责任阶段+责任人 / 计划完成+状态 / 现场照片；照片 tile 显示真实文件名、大小与「已压缩」；
  提示条使用真实待传条数（`pendingOutbox + 1`）。
- 机台：标题「扫码选机台」；列表从「最近机台」改为「全部机台」，
  每台补真实最近更新日期（`MAX(updated_at)`）；扫码位明确「相机扫码待真机接入」。
- 同步：按设计稿重组为上行队列 / 下行缓存 / 同步规则 / 提醒 / 上次同步 / 移动端配对；
  队列逐条显示真实 outbox（机台 + 问题 + 操作 + 时间），不伪造已连接、上传进度或上次同步时间。
- 项目 / 分项目：总览 KPI、分项目卡片、阶段填写率、机台分组与问题行按设计稿。
- 删除未被引用的 `overview_screen.dart`（项目 tab 实际使用 `ProjectListScreen`）；
  `Rules` 新增 `hasTextPlan()`、`invertedDays()`，`StageCodes` 新增 `shortLabel()`。

### 版本
- 桌面端 `0.0.1 → 0.0.2`（`desktop/src/Directory.Build.props`）。
- 手机端 `0.0.1+1 → 0.0.2+2`（`pubspec.yaml` + `lib/app_info.dart` 两处一致）。

### 验证
- `dotnet build desktop/Sinan.sln -c Debug`：0 error。
- `dotnet test desktop/tests/Sinan.Tests/Sinan.Tests.csproj -c Debug`：199 条全过。
  `UiRenderTests` 的页面独有文案 marker 跟随新界面更新（旧「优先处理清单」
  「四阶段完成率」已不存在，改为「数据体检」「计划时间分布」等），避免测试假红。
- `tools/ui_smoke`：登录页 + 全部页面明/暗截图生成，页面切换圆角自检均「通过」；
  修复导出弹窗截图（数据交换是「一个入口、两种模式」，须先切导出模式再点导出）。
- `flutter analyze`：0 issue；`flutter test`：22 条全过；`flutter build apk --debug` 成功。
- Android 模拟器（1080×2400）明/暗主题逐页目检：登录 / 待办 / 项目 / 分项目 / 台账 /
  详情 / 推进阶段弹窗 / 新建 / 机台 / 同步 / 设置。
- README 配图全部按新界面重截：桌面 15 张（`docs/images/`）、手机 7 张
  （`docs/images/mobile/`）；手机登录图原先误截成启动闪屏，已改为真实登录页。
- `check_readme.py . --ends desktop,mobile`：NG=0 WARN=0（桌面 15 图 / 手机 7 图）。
- `python tools/desensitize_scan.py`：通过（仅 P7391 虚构种子与角色化假名）。
- 临时脚本与截图已清理。

## 开发期（2026-11-25）README 多端化：桌面端 / 手机端分节 + 手机实机截图

### 文档结构
- README 新增「两端一览」：桌面端 / 手机端各自面向谁、技术栈、当前状态。
- 「界面速览」拆为 `### 桌面端` 与 `### 手机端`；手机端用 7 张 Android
  模拟器实拍图（1080×2400，`<img width="200">`），桌面端同时补齐登录 / 设置 /
  深色台账三张原孤儿图。
- 「核心能力」拆为「系统级能力（两端共用）/ 桌面端 / 手机端」，避免读者误以为
  两端都支持 Excel 导入导出、或两端都支持拍照。
- 目录树补 `desktop/AGENTS.md`、`mobile/AGENTS.md` 与 `docs/images/mobile/`；
  技术基线、构建小节、当前进度、文档导航的端名统一为「手机端」。

### 截图
- 新增 `docs/images/mobile/`：登录 / 待办 / 项目 / 台账 / 同步 / 详情 / 新建
  共 7 张；用 AVD `Medium_Phone_API_37.0` 无头模拟器 + `adb install` +
  `screencap` 实拍，演示账号登录，全部为虚构演示数据。

### 工具与流程
- 同步升级 `readme` skill 到 V1.3.0：多端识别、多端骨架、移动端截图决策树、
  `check_readme.py --ends` 分端核验、`img_inventory.py` 排除移动端资源目录。

### 验证
- `check_readme.py . --ends desktop,mobile`：NG=0 WARN=0（桌面 15 图 / 手机 7 图）。
- `img_inventory.py . --skip-dir _build --skip-dir branding`：RESULT: OK。
- `python tools/desensitize_scan.py`：PASS。

## 开发期（2026-11-25）版本号规则：两端独立，默认只升 patch

- 根 `AGENTS.md`：版本号政策改为桌面端与手机端**各自独立**；每次迭代默认只升 patch
  （`0.0.1 → 0.0.2 → 0.0.3`），`0.0.9` 之后是 `0.0.10`，不自动进位成 `0.1.0`；
  只有用户明确要求才升 minor/major；只改哪端就只升哪端；根 README 徽章跟随桌面端。
- `desktop/AGENTS.md`：新增 1.1 节，明确唯一来源是
  `desktop/src/Directory.Build.props` 的 `<Version>`，界面经 `AppInfo` 读取。
- `mobile/AGENTS.md`：第 3 节补升级节奏与两处同改要求（`pubspec.yaml` + `app_info.dart`，
  `+N` 与 patch 同步递增）；交付清单的版本核对改为"与 `pubspec.yaml` 一致"，不写死 `0.0.1`。

## 开发期（2026-11-25）AGENTS.md 按端拆分：根总纲 + desktop + mobile

### 文档结构
- 根 `AGENTS.md` 收缩为总纲（约 200 行）：项目定位、事实来源、双端架构与同步边界、
  目录结构、数据模型红线、业务口径、跨端铁律、共享契约变更流程、通用交付清单、
  待确认、根级导航、数据脱敏。
- 新增 `desktop/AGENTS.md`：桌面技术栈、MVVM、Kaleidoscope 复用、WPF 界面 / 玻璃态 /
  圆角 / 白底、弹窗规范、Excel 无损与导出、Windows 运行时数据、桌面构建与验证、文件导航。
- 新增 `mobile/AGENTS.md`：Flutter 技术栈、Android/iOS 版本兼容口径（minSdk 24 /
  targetSdk 36 / iOS 15.0 / v0.0.1）、页面与交互、离线数据与 outbox、手机端构建与验证、
  文件导航。
- 根文件写明阅读路由：只改桌面读「根 + desktop」；只改手机读「根 + mobile」；
  改 `shared/` 两份都读。端内细节不再回流根文件。

### 引用同步
- 桌面代码 / 测试 / XAML 中 20 余处旧章节引用（如「AGENTS.md 第 7 节」）更新为
  `desktop/AGENTS.md 第 2 节` 或 `根 AGENTS.md 第 5/6 节`，避免拆分后指错位置。
- 修正 `Sinan.Controls.xaml` 里指向不存在「自绘控件清单」的旧引用，改为
  `desktop/AGENTS.md 第 3 节（控件复用）`。

### 验证
- `dotnet build desktop/Sinan.sln -c Debug`：0 error（30 条既有的 ImageSharp 漏洞警告）。
- `python tools/desensitize_scan.py`：PASS。

## 开发期（2026-11-25）手机端版本兼容口径锁定 + 版本号回到 v0.0.1

### Android
- `android/app/build.gradle.kts` 显式锁定 `compileSdk = 36` / `targetSdk = 36` /
  `minSdk = 24`（Android 7.0+），不再沿用 `flutter.minSdkVersion` 等默认值：
  Flutter 升级改默认值时，不会悄悄抬高最低版本把现场旧机踢出安装范围。
- `AndroidManifest.xml`（main）补 `INTERNET` 权限（原先只在 debug/profile 里，release 包没有）
  与 `usesCleartextTraffic="true"`（Android 9+ 默认禁明文，而同步服务是 `http://<IP>:5180`）。
- Android 没有 `maxSdk`：`<uses-sdk android:maxSdkVersion>` 已废弃且 Play 不认，
  装机上限由设备系统版本决定，App 只声明下限与适配目标。

### iOS
- 保持 `IPHONEOS_DEPLOYMENT_TARGET = 15.0`（Flutter 3.50 模板默认，iPhone 6s 及以后）。
- `Info.plist` 补 `NSCameraUsageDescription` / `NSPhotoLibraryUsageDescription`，
  拍照/选图不再被系统直接杀进程；补 `NSLocalNetworkUsageDescription` +
  `NSAllowsLocalNetworking`，放行局域网同步而不放开公网明文。
- 桌面显示名由 `Sinan Mobile` 改为「司南」，与 Android `android:label` 一致。

### 版本
- 手机端版本 `0.1.0+1` → `0.0.1+1`，与桌面端 v0.0.1 对齐；`lib/app_info.dart` 同步为 `0.0.1`。
  统一三段式语义化版本，不再出现 `0.01` 这类两段写法（Android/iOS 会按 0.1.0 解释）。
- `mobile/README.md` 增加「版本兼容」表：Android API 24–36、iOS 15.0+ 的取值与含义。

## 开发期（2026-11-25）桌面端 UI 冒烟扩展到弹窗与暗色 + README 实机截图刷新

### 后台静默冒烟（`tools/ui_smoke`）

- 从"6 页浅色截图"扩展到完整一轮：
  - **详情页**：切台账 → 台账默认选中首行 → 点「打开选中问题」（不构造 ViewModel 走捷径，
    走真实用户路径）→ 截图 → 返回；
  - **分项目页**：总览点 `P7391-01` 卡片 → 截图 → 返回；
  - **弹窗**：新建问题 / 开始导出，独立 HWND 用 `EnumWindows` 按进程 + 标题定位
    （模态弹窗期间 UIA 桌面根可能取不到子窗），截完 `WindowPattern.Close`；
  - **暗色轮**：点顶栏主题开关 → 重走 6 页 + 详情 + 分项目 → 切回浅色。
    不重建控件树，因为测的就是"用户点开关"这条真实换肤路径。
- 修两处跨进程竞态：登录窗句柄出现早于控件树可枚举（`EmployeeNoBox` 偶发找不到）、
  登录按钮 `Name`/`IsEnabled` 延迟填充（误判"密码没输进去"）。改成轮询到
  "有文字且可用"再点，超时 6–8 秒。
- 新增 `--write-test` 端到端写入验证：新建 → 落库 → 详情页 → 推进阶段 → 删除二次确认 → 软删除。
  配 `--data-dir` 指向临时库（`SINAN_DATA_DIR`），**不碰用户主库**。实测：
  - 序号 41 自动递补，详情页显示"第 41 项 / P7391-01 / 来源 手工新建"；
  - 阶段弹窗里改计划日不写变更原因 → 保存被拦、弹窗不关、错误提示就地展开；
    补原因后保存成功，摘要 `阶段 0/4 → 1/4`、状态自动推导 `待分派 → 设计中`、
    修改留痕 4 条（状态 / 阶段状态 / 计划日含原因 / 责任人）；
  - 删除确认：未输入问题号时按钮禁用、输入 `P7391-041` 后启用、删除后详情页标题消失。
- 端到端断言避开了两个假绿陷阱：不能用页面里任意「已完成」（四个阶段卡片的下拉选项
  里本来就有这个词），改为断言摘要「阶段 1/4」；保存后先确认弹窗真的关闭，
  否则后续断言会全部打在还开着的弹窗上。
- 圆角自检 67 行全 `通过`、0 WARN。

### 可访问性补充（无行为改动）

- 补 `AutomationId`：`NewIssueButton` / `RefreshButton` / `ThemeToggleButton` /
  `BackButton` / `OpenSelectedIssueButton` / `IssueTable` / `NewIssueSaveButton` /
  `NewIssueCancelButton`。图标按钮原本只有 ToolTip，读屏与自动化都只能按动态字符定位，
  这属于真实缺陷。
- 修 `StageDialog` 阶段结果列表项的无障碍名：`ListBoxItem` 原来没有
  `AutomationProperties.Name`，UIA 报的是类型名 `Sinan.App.ViewModels.StageStateOption`，
  四个选项对读屏全叫同一个名字（违反 AGENTS 9.1 第 6 条）。现在绑定 `Label`（未开始 /
  进行中 / 已完成 / 不适用）。这是端到端验证实际撞出来的，不是靠看代码发现。
- 测试工程关闭 xUnit 跨集合并行（`AssemblyInfo.cs`）：`TempDb.Dispose` 必须
  `SqliteConnection.ClearAllPools()` 才能删 WAL 文件，而这是进程级操作——
  并行时 A 组清池会把 B 组正在用的连接一起关掉，表现为随机 1 条失败且无法复现。
  串行后 3 轮连跑 199/199 全过，总时长仍约 10 秒。

### 文档与截图

- `docs/images` 13 张实机截图全部按新图标（司南磁勺）重出，另补详情页与分项目页暗色两张；
  登录页 56×56 完整徽标、顶栏 26×26 勺体均已在 4–6 倍放大下目检。
- README 同步：现场端页面清单由 6 页更正为全部页面、规则回归 14 → 22 条、
  桌面端 199 条自动化与 UI 冒烟从"待补"移到已完成、已知限制改为
  「相机扫码待真机接入」「附件上传随同步服务」「手机端登录态不持久化」。

## 开发期（2026-11-25）现场端（Flutter/Android）功能闭环 + 实机验证

### 页面与交互

- 五槽底栏（待办 / 项目 / ＋ / 台账 / 同步）落地，系统设置从顶栏账号菜单进入。
- 待办页：我的阶段任务、计划倒挂、本机待传、本机新建四张 KPI；补设计稿
  `m-home` 的分项目快捷 chips（`P7391 总览` 切项目 tab，分项目直达设备问题页）；
  离线角标按设计稿用 warn 色「离线缓存」。
- 项目页：hero 只统计**正式分项目**（`待确认` 是未归组桶，单独虚线卡片 `P7391-??`），
  分项目卡补倒挂徽标、压紧卡片高度（修 `BOTTOM OVERFLOWED` 2.3px）。
- 分项目页：机台卡倒挂徽标不再重复渲染（设计稿只在机台号后出现一次）。
- 新建问题：责任阶段初始 `in_progress`，其余阶段 `not_started`——修掉
  「状态=装配中但四阶段全未开始」的自相矛盾；「保存并继续」按文案语义
  保留机台、清空描述/措施/责任人/日期/照片，停留本页。
- 详情页：照片指标优先取真实附件数，无附件且种子有演示张数时才标「（演示）」，
  0 张不再标演示；缩略图角标改拍摄时间，不再显示 `scaled_xxx` 内部文件名。
- 设置页：「演示数据」改为「本机数据」（新建后会混入真实记录），文案区分
  36 条虚构种子与本机新建记录；版本号统一读 `lib/app_info.dart`，与 `pubspec.yaml` 一致。
- 玻璃卡顶缘高光改为两端淡出的渐变，暗色 alpha 由 0.5 压到 0.22——
  原实心白线在深底上像一根刺眼横杠，与"玻璃"相反。

### 数据与规则

- `attachments` 表（schema v2 + 迁移）、`AttachmentStore`（长边 1600px、质量 82）、
  新建问题进 `outbox`、同步页逐条展示待传队列并在新建后立即刷新。
- `Rules` 补 `isMachineCode`、`attachmentRelativePath`、`myStageTasks`、
  `attentionOrder`、`initialStageState`；`SubprojectSummary` 增 `inverted` 汇总。
- 相机扫码不引入 `mobile_scanner`：当前用「手输机台号 + 最近机台（31 台）」，
  界面明确写「相机扫码待真机接入」，不伪造扫码成功。
- 登录页不再预填密码：debug 包也必须真登录，任何人拿到安装包点一下就进系统不允许。

### 图标与构建

- Android 启动器图标换成与桌面端同一枚磁勺：五档 `ic_launcher.png` +
  自适应图标前景层（透明底，仅白勺与米色地盘环）+ 橙色背景 `#C5540A`。
- 修 Flutter 增量构建被 daemon 锁拖到 28 分钟的问题：查明是 `gradlew --stop`
  后全量重编 + `kotlin.incremental=false`，正常增量构建回到 12–35 秒。

### 验证

- `flutter analyze` 0 issue、`flutter test` 22 条全绿、
  `flutter build apk --debug --target-platform android-x64` 成功。
- 模拟器（Medium_Phone_API_37.0）实机走通：登录 → 待办 → chips 跳分项目 →
  新建问题（保存并继续）→ 台账搜索 `L001` → 详情阶段行 → 同步页队列 →
  项目页统计 → 设置页明暗切换 → 启动器图标。
- 落库核对：新问题 `L001` 归组 `P7391-01`、`assembly=in_progress` 其余三阶段
  `not_started`、`outbox` 一条 `create`、本机共 37 条。

## 开发期（2026-11-24，并入 v0.0.1 首发）应用图标三面换标 + 199 条自动化回归 + 后台静默 UI 冒烟

### 图标

- **应用图标定为 `logo-2-ladle`（司南磁勺）**，三面同时换标：
  1. exe 内嵌（`Assets/app.ico`，16–256 多帧）；
  2. 运行窗口 `Window.Icon`（`MainWindow` / `LoginWindow`）；
  3. 界面品牌位（顶栏 26×26 只画勺体，登录页 56×56 用完整版地盘环 + 磁勺，
     两者均为 `Viewbox + Canvas` 矢量绘制，颜色取主题 Token `#D97706→#F59E0B` + 青 `#0F766E`）。
- 删除 `logo-1-compass` 转换产物，保留 6 款 SVG 候选源；品牌位已 6 倍放大目检。

### 测试工程（新增 `desktop/tests/Sinan.Tests`）

- **199 条 xUnit 回归全绿**（逻辑 198 + UI 渲染 1），每个用例独立临时库，
  真实执行 `shared/db/schema.sql` + 36 条种子，不使用内存 SQLite。
- 覆盖：仓储 CRUD / 乐观锁 / 软删除 / 统计口径 / 状态推导 / 日期解析 /
  Excel 三种版式导出与往返 / 脏数据保留 / 导入冲突 / 权限与停用人员。
- 修复 3 个真实 bug：
  - `IssueRepository.LoadIssues` 先拼 SQL 后加参数，导致按状态/关键字/分项目筛选
    全部失效（始终返回全量）；
  - `RawDateParser` 不支持 `2026年3月8日` 的"月"分隔符；
  - Excel 多轮测试断言修正（`P7391399` 归属、NPOI 流重写、`only_new` 语义）。
- **新增 UI 离屏渲染测试** `Ui/UiRenderTests.cs`：单 STA 线程构造真实控件树，
  6 个主页面 × 明/暗双主题 + 登录窗 + 6 个业务弹窗全部出图，断言颜色数、
  页面独有文案与圆角自检；不创建可见窗口、不抢焦点。
  暗色渲染必须在切主题后重建窗口树——被摘出的游离元素收不到
  `Application.Resources` 字典替换通知，会截到"深底 + 浅卡片"假象。

### 后台静默 UI 冒烟（新增 `tools/ui_smoke`）

- 后台静默登录（UIA 设工号 + `AttachThreadInput` 设焦点 + `PostMessage` 输密码 +
  UIA Invoke 按钮），全程不调用 `SetForegroundWindow`，启动后还原原前台窗口。
- `PrintWindow(PW_RENDERFULLCONTENT)` 截图，窗口被遮挡也能截；登录 + 6 页导航 +
  圆角自检一条命令跑完，输出 `00-login` / `00-main` / `01~06` 七张截图。
- 导航改为每轮重抓 UIA 元素、按底栏 Tab 的 `AutomationId` 精确匹配，
  修复"点名称误命中顶栏快捷按钮"导致页面不切换的 bug；"项目总览"首屏不再误报字节相同。

### 界面与运行时修正

- **主题字典改程序集限定 pack URI**：`ThemeManager.Apply` 原先用相对 URI，
  在测试宿主/其它壳里会去错误程序集找 `Sinan.Light.xaml` 而报"找不到资源"。
- **窗口图标改 pack URI**：`Icon="/Sinan;component/Assets/app.ico"`，
  避免非产品进程解析不到相对资源。
- **版本号统一读程序集**：新增 `Services/AppInfo.cs`，登录页、主壳状态条、
  系统设置三处不再硬编码 `v0.0.1`，升 `<Version>` 后界面自动跟随。
- **问题台账搜索框补水印**：设计稿 p2 的「搜索问题 / 机台号 / 责任人…」灰字提示，
  WPF `TextBox` 无 placeholder，用叠层 `TextBlock`（仅空值时显示、不参与命中测试）实现，
  并补 `AutomationProperties.Name`；"打开选中问题"按钮本就按 `HasSelection` 禁用，核对无误。
- 移动端复查：`flutter analyze` 0 issue、`flutter test` 14 条全过（与桌面端测试互不影响）。

### 测试隔离修正

- UI 测试会把 `SINAN_DATA_DIR` 指向临时库，并**不泵 Dispatcher**：
  WPF 的 `Application` 构造函数把 `OnStartup` 排进队列，一旦泵消息就会执行组合根
  （重建真实库、`Show` 登录窗），首次实现时已实测触发并险些污染用户库。

## v0.0.1（2026-11-24）首个可运行版本：桌面端 9 页 + 6 弹窗落地，README 重写并修正 3 处失实宣称

### 文档

- **README 按门户标准重写**：改为徽章 + 一句话定位 + 实机截图图墙 + 核心能力 + 架构 mermaid
  + 目录树 + 技术基线 + 构建运行 + 进度 + 脱敏 + 文档导航的完整结构。
  所有数字均从工程文件与数据库抄取（15 张表、36 条问题 / 31 台机台 / 144 条阶段 /
  12 条演示附件 / 3 个分项目 / 2 个账号、NPOI 2.7.3、Dart 3.14、Flutter 规则回归 14 条）。
- **新增 `docs/images/` 13 张实机截图**（1440×900，含明/暗双主题）：
  登录、项目总览、工作台、问题台账、问题详情、统计报表、数据交换、分项目设备预览、
  系统设置，以及明暗对照的总览/台账、新建问题与开始导出两个弹窗。
  截图全部由真实程序链路驱动，演示数据来自种子库，非 P 图、非设计稿渲染。

### 修正 README 中 3 处与代码不符的宣称（不伪造纪律）

- **「局域网同步服务骨架（配对码 + Bearer + 增量 + 附件接口）」→ 标为未实现**。
  代码里不存在 `SyncServer.cs`、`HttpListener`、`Bearer` 任何痕迹；`LoginViewModel.ShowPairing`
  与 `ExchangeViewModel` 均如实提示"配对服务尚未启用"，`SyncPortDisplay` 写的是
  "规划端口 5180 · 仅局域网 · 当前未监听"。README 原先把规划写成了已完成。
- **「`desktop/tests/` xUnit」→ 标为待补**。该目录实际为空，无任何测试代码；
  Flutter 侧的 `mobile/test/rules_test.dart` 确有 14 条，未受影响。
- **「`shared/api/` 局域网同步契约」→ 从目录树移除**。该目录实际为空（git 不追踪空目录），
  不能当作存在的交付物列出。
- **「桌面端 11 个业务弹窗全部落地」→ 改为 6 个**。设计稿 11 个弹窗中桌面占 8 个，其中
  6 个是独立 `*Dialog.xaml`；`dlg-bind`（手机配对）因同步服务未实现，改为弹 Alert 如实说明，
  `dlg-subproject`（分项目）改为独立页面 `SubprojectPage.xaml`——形态不同但功能到位，
  不能笼统算作"11 个弹窗全部落地"。

### 版本口径统一

- 程序版本统一为 **v0.0.1**：`Directory.Build.props` 的 `<Version>` 从 `0.1.0` 改为 `0.0.1`，
  同时修正界面里两处写死的 `v1.0.0`（`ShellViewModel.VersionText`、`SettingsViewModel.SchemaVersion`）。
  原先是工程文件 `0.1.0` 与界面 `v1.0.0` 两套值，发布版必须唯一。

### 依赖安全：4 个已知漏洞修掉 3 个

发布前跑 `dotnet list package --vulnerable --include-transitive` 发现 4 个传递依赖漏洞
（此前增量构建跳过审计所以没暴露），在 `Sinan.Data.csproj` 显式提升修复：

| 包 | 原版本 | 漏洞 | 处置 |
| --- | --- | --- | --- |
| `SQLitePCLRaw.lib.e_sqlite3` | 2.1.11 | 高危 GHSA-2m69-gcr7-jv3q | 升 2.1.14，已修复 |
| `System.Security.Cryptography.Pkcs` | 8.0.1 | 高危 GHSA-846f-f764-76mx | 升 10.0.15，已修复 |
| `System.Security.Cryptography.Xml` | 8.0.2 | 高危 GHSA-37gx-xxp4-5rgx | 升 10.0.15，已修复 |
| `SixLabors.ImageSharp` | 2.1.10 | 中危 GHSA-rxmq-m78w-7wmc | **未修复，见下** |

**ImageSharp 为什么留着**：漏洞覆盖 2.x 全系列（试过 2.1.13 仍命中），只有 3.x 以上才修；
而 NPOI 2.7.3 依赖 2.x 的 API，直接升 3.x 编译不过。升 NPOI 到 2.8.1 可彻底解决
（已改用 SkiaSharp），但 2.8.x 构建时要求 `<AcceptNPOIOSMFLicense>true</AcceptNPOIOSMFLicense>`
——OSMF 商业许可，需评估后再定。已核实 Sinan 的导入/导出代码**不调用 ImageSharp 任何 API**，
风险只在 NPOI 内部处理图片的路径，本项目不走该路径。

构建剩余警告全部是这一条 `NU1902` 审计提示（同一漏洞在多个 TFM/工程上重复计数），
**0 错误、0 代码警告**。

## 开发期（2026-11-24，并入 v0.0.1 首发）桌面端功能补全与界面口径整改

### 桌面端

- Excel 导入兼容三种表头布局（阶段组在上 / 阶段组在下 / 扁平表头），
  自动跳过表头下的“××原文”说明行，不再把说明行当数据。
- 修复导出 ZIP 缺 `manifest.csv`：README 的写入流未先释放，导致创建条目时异常。
- 种子 `due` 与 `raw_due` 40 处不一致，全部按原文重算；
  `P7391-010` 责任人原文 `许工/许工` 修正为 `许工`（同一阶段同一人只算一个任务）。
- 阶段保存后状态不再回退到“待分派”：前一阶段已完成或已跳过时必须前进。
- 详情页保存阶段后标题不再被改成“问题台账”。
- 写操作后壳层徽标、台账缓存、总览/工作台/报表缓存同步刷新，搜索与筛选保持。
- 干净首启验收：36 条问题 / 31 台机台 / 144 条阶段 / 12 条演示附件记录 /
  2 个账号 / 3 个分项目；`due_raw` 与 `due_date` 0 处不一致。
- Excel 往返：导出 36 条再导入，预览“可写入 0 行 / 无变化 36 / 冲突 0”。
- 报表责任人负载条按相对最高任务数换算（6 项 100% / 5 项 83% / 4 项 67%）；
  1440×900 下页面正常滚动，不是内容截断。复核：负载为程工 6 项、
  吴工/周工/蒋工/陈工各 5 项、其余 7 人各 4 项，与数据库逐条一致。
- 圆角口径整改（对齐设计稿 C）：胶囊不再写 `CornerRadius="99"`——WPF 会把横/纵半径
  分别钳到宽/2、高/2，宽按钮端头变椭圆"尖角"；统一改用 `Kaleidoscope.UI` 的
  `CapsuleRadiusConverter` 绑 `ActualHeight/2`。覆盖按钮、文本框、密码框、下拉框、
  Chip、导航项、细进度条、用户胶囊、底部 Dock 容器、状态徽标共 13 处；品牌印章 7、
  头像 11（50%）按设计稿保留。主题里删除 `Radius.Btn/Input/Chip` 三个失效键，
  只留卡片 20 / 内卡 16，并注明胶囊的生成方式。
- 修深色主题表格白块：`ListView` 默认模板的 `ScrollViewer` 用系统白底，列宽不足时右侧露白；
  `GridView` 自动补的尾部填充列头又退回 Aero2 白底模板，表头右端再露一块。
  `Grid.Table` 模板固定 `ScrollViewer.Background=Transparent`，并补无 key 的隐式
  `GridViewColumnHeader` 样式（`BasedOn=Grid.Header`）兜住填充列头。
- 复选框按设计稿 `.chk i` 对齐：16×16 → 14×14，圆角 5 → 4，勾线坐标重排。
- 滚动条统一细轨（6px，悬停 8px）：`Scroll.Thin` 原来是带 key 的孤儿样式、页面无人引用，
  实际全走 Aero 系统模板——白底轨道 + 直角箭头，深色下整条发亮。改为无 key 的隐式样式，
  Thumb 圆角按实际宽度取半（6→3、悬停 8→4，端头始终正圆），并补回 `Track` 的
  `PageUp/PageDown` 透明 RepeatButton，点轨道翻页不丢。
- 胶囊实现从“转换器 + 长 Binding”改为库内 **`KxCapsuleBorder`**（Kaleidoscope.UI V2.4.1
  新增，一行标签，构造即绑半高）：模板 8 处 + 主窗 3 处 + 总览 2 处全部替换；竖向滚动条
  Thumb 用 `Axis="Width"`。语义不变（按钮/输入框/Chip/导航项/进度条），但新页面照抄模板
  即可，不必再记长绑定。
- 接入 **`KxRadiusAudit` 圆角自检**（Debug 构建）：主窗首屏渲染、每次页面切换（ContextIdle
  布局完成后）自动扫可视树，`CornerRadius > min(宽,高)/2` 的 Border 写日志 WARN。已用
  临时 124×30 / 99 的 Border 反向验证能抓到，删除后复测 0 命中。
- 修设置页主题文案不跟随：设置页 VM 被壳层 `_cache` 缓存复用，原来只在“本页按钮”
  里刷新“当前主题/切换到…”，从顶栏 ☀/☾ 切主题时文案停留在旧值。改为 `ShellViewModel`
  作为 `ThemeManager.Changed` 唯一订阅者，转发给缓存的 `SettingsViewModel.RefreshTheme()`
  （VM 自己不订阅静态事件，避免反复重建累积泄漏）。实机双路径验证文案与顶栏图标一致。
- 补齐设计稿缺失页 **「分项目 · 设备问题预览」**（设计稿 `data-page="project"`）：
  左侧设备清单（机台号 / 问题数与倒挂 / 照片 / 装配责任人），右侧选中设备的问题点
  卡片与照片条（演示占位）。数据来自既有的 `ProjectRepository.GetSubprojectDetail`，
  问题明细一次全表快照按机台分组，切设备零查询。总览页「查看问题 →」不再直接跳台账，
  先到这一页看清机台盘面；空状态、待确认归属、无照片分项目都有对应文案与中性色。
  - 补 `StageRules.InvertedDays`（倒挂天数纯函数，界面徽标与统计共用口径）。
  - 补 `Issue.HasPhoto/PhotoText/InvertedText/DesignPlanLine`、`MachineSummary.HasPhoto/
    HasInverted/AssemblyOwnersDisplay`：空串字段（责任人/日期原文）统一在模型里转破折号，
    XAML 的 `TargetNullValue` 拦不住空串。
  - 左侧设备表与总览卡片按钮补 `AutomationProperties.Name/AutomationId`：
    原来十行同名、四个按钮同名，读屏与自动化都定位不到具体设备。
- 补齐设计稿详情页三个弹窗（`dlg-stage` / `dlg-del` / `dlg-photo`）：
  - **更新阶段**：一个窗口填完当前这一段（阶段切换 + 阶段结果四选一 + 实际完成日 +
    责任人 + 调整计划日 + 变更原因 + 阶段备注）。三条纪律落到界面：改计划日则变更原因必填、
    倒挂红条按"保存后的计划"实时算（用 `StageRules.IsPlanInverted` 同口径）且只告警不阻断、
    选"不适用"自动把计划写成 `/`。保存走与阶段卡同一个 `SaveStage`，乐观锁 version 一致；
    `StageDraft` 新增 `ChangeReason`，仓储把它拼进"计划"那条审计的 new 值，留痕能直接读出"为什么改"。
  - **删除问题**：必须手抄问题号才能确认（逐字比对，不匹配则按钮置灰），并把"影响几条留痕 /
    几张照片"如实列出；删除走既有软删除，删完回台账而不是停在已作废的详情页。
    界面明确写"附件原文件保留"，不给做不到的勾选框（AGENTS 第 10 节第 11 条）。
  - **查看现场照片**：左大图 / 右元数据 / 底部上一张下一张；图片按需从磁盘读（`DecodePixelWidth=1600`
    与手机端压缩口径一致），演示附件或未同步时显示占位说明而不弹错误框。详情页附件区新增缩略图条。
  - 三个弹窗统一走 `IDialogService`（新增 `EditStage` / `ConfirmDeleteIssue` / `ViewPhotos`），
    ViewModel 不 new Window；请求/结果用 DTO（`Services/DialogRequests.cs`）穿过接口。
- 数据交换页重构为设计稿的**导入四步向导 + 导出三选一**：
  - 导入：选择文件 → 列映射 → 校验预览 → 确认导入，当前步高亮、已完成的步可点回看；
    解析成功自动进第 3 步，写入成功进第 4 步。列映射页展示探测到的表头行与布局
    （`ImportPreview.HeaderRow/HeaderLayout`，由导入解析器填入）。
  - 导出：范围四选一（全部 / 仅倒挂 / 仅逾期 / 有照片）+ 版式三选一
    （客户原表版式 / 标准明细表 / **统计汇总**）+ 选项。后端 `ExportRequest` 新增
    `Layout` 与 `Scope`，并新增 `WriteSummarySheet`：总览、责任人负载、阶段填写率、
    倒挂清单四段，口径全部复用 `StageRules`。
  - **开始导出按钮固定在右栏底部**：1440×900 下三张卡会把内容顶出可视区，按钮留在滚动区里
    就得先滚到底才能点（自动化也判成 offscreen）。滚动区只放"看"的内容，主操作常驻可见。
  - 修同一分钟内多次导出互相覆盖：文件名撞名时追加 `_2` / `_3`，不再静默覆盖上一份。
  - 导出列表项补 `AccessibleName`（原来三项都叫 `LayoutOption`，读屏与自动化分不清）。
- 库同步修两个缺陷（Sinan 反哺，Kaleidoscope.UI V2.4.2）：
  - `TitleBar` 副标题原先硬编码 72% 白色，只在深色渐变标题条上看得见；Sinan 的浅米色标题条上
    几乎不可读。改为优先取宿主键 `Brush.Shell.TitleSubFg`，取不到回落原白色（老宿主零改动）。
  - `KxRadiusAudit` 不再检查 `KxCapsuleBorder`：它构造即绑半高，单字徽标（18×20，半径 10）
    必然"横向半径 > 宽/2"，但 WPF 钳到 9 画出来正是胶囊该有的样子。不排除的话每块单字徽标
    都报一条 WARN，把真问题淹掉（本轮实测 6 处全是这类误报）。

### 现场端（Flutter）

- 原地替换原 Kotlin + Compose 计划：`mobile/` 改为 Flutter 3.50 / Dart 3.14 工程，
  业务代码全部 Dart；`android/` 只保留模板 `MainActivity` 作为宿主壳。
- 主题 Token `SinanPalette` 明/暗双套，页面只引用 Token，不写死色值。
- sqflite 离线库（问题 / 阶段 / 评论 / outbox），首启种入与桌面端同一份 36 条虚构种子。
- 页面：登录、项目总览、问题台账（搜索/筛选）、问题详情（四阶段编辑、状态覆盖、
  评论、照片占位）、数据交换（待同步数、配对占位）、系统设置（主题/账号/数据）。
- 规则与桌面端同口径：日期原文解析、阶段推导状态、计划倒挂、逾期天数、机台归组。
- `flutter analyze` 0 issue；`test/rules_test.dart` 14 条全过。
- Android 应用名改为“司南”；Gradle 使用腾讯云镜像、Maven 使用阿里云镜像。
- `flutter build apk --debug` 成功：`mobile/build/app/outputs/flutter-apk/app-debug.apk`
  （约 180 MB，压缩前 226 MB；debug 含 arm64-v8a / armeabi-v7a / x86_64 三个 ABI）。
  Gradle 9.5 发行版与 Android 依赖均从国内镜像下载；Kotlin 增量缓存在插件编译时无法关闭，
  已在 `android/gradle.properties` 关闭 `kotlin.incremental`。
- 启动失败兜底：本机数据库初始化异常时显示“本机数据读取失败 + 原因 + 重试”，
  不再永远停在启动页。

### 文档

- `AGENTS.md` 技术栈与目录结构改为 Flutter / Dart，明确 `mobile/android/` 只是宿主壳。
- `AGENTS.md` 新增 8.1「圆角与裁剪（WPF 落地口径）」与 8.2「表格的系统默认白底」：
  99 变椭圆的根因、同心半径=外层−间距、`KxRoundedClip` 会裁掉卡片柔影、放大四角目检、
  GridView 填充列头的系统白底等实测结论，供后续页面改造直接对照。
- `AGENTS.md` 8.1 第 1 条改为“用库内 `KxCapsuleBorder` + Debug 期 `KxRadiusAudit` 自检”：
  根因不再靠纪律记，而是固化成控件与可执行审计（Kaleidoscope.UI V2.4.1）。
- Kaleidoscope 库同步反哺：新增 `KxCapsuleBorder` / `KxRadiusAudit`、补 `UiConverters.CapsuleRadius`
  单例；库 README「控件复用索引」加胶囊场景行与自检说明，库 AGENTS 铁律 7 补胶囊纪律。
- Kaleidoscope.UI V2.4.2（Sinan 第二轮反哺）：`TitleBar` 副标题改走键 `Brush.Shell.TitleSubFg`
  （原先硬编码白色，浅色标题条上不可读）；`KxRadiusAudit` 排除 `KxCapsuleBorder`
  （单字徽标必然触发误报）。司南明/暗两套主题各补该键。
- `AGENTS.md` 第 14 节文件导航补 `SubprojectPage.xaml`。
- `README.md` 进度、目录、构建说明同步更新。
- 补齐设计稿最后两个弹窗，桌面端弹窗族 11/11 完成：
  - **确认导入 / 冲突处置**（`dlg-import-conflict`）：顶部五格真实计数（将写入 / 按 ID 更新 /
    倒挂提示 / 文本计划 / 机台号异常）+ 冲突行**逐条**选"用原表覆盖 / 保留系统值" + 写入范围三选一。
    冲突行显示库内真实问题号（`P7391-013`）与"系统 / 原表"逐阶段差异，不再让用户盲选。
    逐条决策写回 `ImportRowPreview.TakeExcelOnConflict`，`Apply` 按"人选的 > 策略"优先级处置。
    "仅新增"下明确提示逐条勾选本次不生效（原来勾完发现全被跳过，像坏了）。
  - **开始导出**（`dlg-export`）：文件名可改、保存目录、工作表清单、"将包含"逐条按真实数据生成
    （没照片就不写照片那条）、导出后打开文件夹可选。文件名经 `SanitizeFileName` 剥路径与非法字符，
    只允许落在 `archive\exports`。
  - 导入解析补 `InvertedRowCount` / `TextPlanRowCount` / `MachineWarningCount` 与
    `ExistingIssueId`；`ImportPreview.ConflictRows` 供弹窗取数，口径全复用 `StageRules`。
- 本轮又修 3 个真实缺陷：
  ① 冲突列表用原表序号拼问题号（显示 `P7391-001`），与库内真实 ID（`P7391-006`）不符，
     用户拿去台账搜不到 → 改用 `ExistingIssueId`；
  ② 冲突摘要逐字段追加，出现"方案确定计划 12.2 / 方案确定责任人 朱工 等 8 项"这种同阶段拆开
     还被截断的读法 → 改为按阶段归并成"方案确定（朱工 12.2）"；
  ③ 写入范围用自绘 `RadioButton` 模板，UIA 拿不到可见性（读屏与自动化都点不到）
     → 改用 `ListBox + SelectionItemPattern`，与导出页"范围/版式"同一套交互。

### 待办

- 双端同步联调（配对码 + Bearer + 冲突人工选择）。
- 现场端拍照与附件上传。
- iOS 构建需 macOS。
