# AGENTS.md — 司南 · Windows 桌面端

> 本文件只放 **Windows 桌面端（`desktop/`）** 的规则。项目定位、双端架构、数据模型红线、
> 业务口径、脱敏与编码铁律、版本号、待确认事项见根目录 `../AGENTS.md`，这里不重复。
>
> **只在改动 `desktop/` 时读本文件；改手机端请看 `../mobile/AGENTS.md`。**

## 1. 技术栈与目录

| 层 | 选型 | 约束 |
|---|---|---|
| 运行时 | **.NET 10 + WPF**（`net10.0-windows`） | 本机只装了 .NET 10 SDK，不要降到 net8 以外的框架 |
| 架构 | **MVVM**：View / ViewModel / Service / Repository | 不引重型框架；自写 `ObservableObject`/`RelayCommand` 或最小 Toolkit |
| 数据库 | **SQLite**（Microsoft.Data.Sqlite，WAL） | 单文件；`shared/db/schema.sql` 是唯一 DDL 真源 |
| Excel | **NPOI** | 必须同时支持 `.xls`（BIFF8）与 `.xlsx`；不要用只写 xlsx 的库 |
| JSON | System.Text.Json | 同步协议与配置统一用它 |
| 日志 | 自写滚动文件日志 | 不引 log4net；日志目录与数据库同根 |
| 主题 | 双 ResourceDictionary | 只允许引用主题键，禁止在页面里写死色值 |

```
desktop/
├─ Sinan.sln
├─ src/
│  ├─ Directory.Build.props  ← 司南工程的编译与版本约定（只作用于 src/）
│  ├─ Sinan.Core/            ← 领域模型、枚举、DTO、纯规则（无 UI / 无数据库依赖）
│  ├─ Sinan.Data/            ← SQLite 仓储、种子、Excel 通道（NPOI）
│  └─ Sinan.App/             ← WPF：App/Views/ViewModels/Services/Controls/Themes/Assets
├─ ThirdParty/               ← Windows 专用第三方依赖（git submodule）
│  ├─ Directory.Build.props  ← 令 Kaleidoscope.UI 在司南只产 net10.0-windows
│  └─ Kaleidoscope/          ← 公司级复用库（V1.6.0 起按平台分目录；UI 库 V2.11.19）
│     ├─ Kaleidoscope.UI/WPF/      ← WPF 控件库；Sinan.App 只引这个工程
│     └─ Kaleidoscope.UI/WinForms/ ← WinForms 控件库；司南不参与构建
└─ tests/Sinan.Tests/        ← xUnit：往返、统计口径、同步冲突
```

### 1.1 版本号（桌面端）

- 唯一真源：仓库根 `version.props` 的 `<DesktopVersion>`。
  `desktop/src/Directory.Build.props` 只 Import 它并写 `<Version>$(DesktopVersion)</Version>`，
  不要再写死数字；`Sinan.App` 通过程序集版本读取，界面由 `AppInfo` 显示
  `v0.1.0`，不要在 XAML/代码里另写版本字符串。
- 改版本只改 `version.props`，然后运行 `python tools/sync_version.py`（同步手机端生成物）；
  发版脚本 `tools/build_release.py` 会自动同步并复核。
- 升级节奏遵循根总纲：**默认只升 patch**（`0.0.1 → 0.0.2 → 0.0.3 → 0.0.4`），
  `0.0.9` 之后是 `0.0.10`，不自动进位；只有用户明确要求才动 minor/major
  （当前 v0.1.0，用户指定的首个正式版；之后默认只升 patch）。
- 只改桌面端时只升桌面版本，手机端版本保持不动；两端不要求同号。
- 改完 `dotnet build` 后，用程序集版本或界面 `AppInfo.VersionLabel` 核对三段版本。

## 2. MVVM 约定

- **View 只留 glue**：密码框回传、窗口拖动、关闭确认等；业务判断一律在 ViewModel。
- **ViewModel 不 `new Window`**：开窗/弹框走 `IDialogService`，导航走 `INavigationService`。
- **Repository 不出现在 View 里**：View 的 `DataContext` 只能是 ViewModel。
- **命令统一 `RelayCommand` / `AsyncRelayCommand`**，禁止在 code-behind 写 `async void` 业务。
- **线程**：数据库/Excel/HTTP 一律 `Task.Run` 或异步 API；回到 UI 线程用
  `Application.Current.Dispatcher`；禁止在 UI 线程做超过 50ms 的 IO。
- **错误**：ViewModel 捕获业务异常 → 用户可读提示 + 日志；不要弹原始堆栈。
- **可测试**：统计口径、状态推导、冲突判定放在 Core/Data，纯函数优先。

## 3. WPF 控件复用（Kaleidoscope）

- **先查再写**：新建控件/样式/转换器前，先查
  `desktop/ThirdParty/Kaleidoscope/Kaleidoscope.UI/WPF/README.md` 的「控件复用索引」；
  库内有对应物直接用，有近似物 `BasedOn` 再造。确无对应物才自绘，且必须走本主题 Token、
  不写死色值。
- **沉淀回写**：司南沉淀出的通用控件**回写到 Kaleidoscope 子模块**（在其独立仓库提交），
  司南仓库只升级子模块指针。
- **库内交互控件族（V2.5.0 起）**：
  - 顶栏/工具栏圆形图标按钮用 `ui:KxIconButton`（`Icon` 给 Geometry，`ClickMotion` 选
    None/Spin/Wobble/Flip/Nod（Nod=V2.6.4 起垂直轻点头），`ShowMotionArc` 开光弧），颜色走 `Foreground` 或显式
    `GlowBrush`/`RingBrush`/`RippleBrush`/`ArcBrush`，**不要再手写 `Btn.IconFx` 模板**；
  - 一组图标按钮装进 `ui:KxToolGroup`（`KxCapsuleBorder` 外壳 + `Spacing`），
    Background/BorderBrush 由页面给主题键；UIA 已暴露为 Group，语义点击可落到按钮；
  - 顶栏主题切换用 `ui:KxThemeSwitchButton`：只绑 `IsDarkTheme`（`Mode=TwoWay`，**不要绑 `Click`/`Command`**），
    点击瞬间（第 0 拍）翻转写回；图标 `SunMoonGlyph` 连续形变共 0.64s——深→浅=光芒外扩缩短 +
    太阳圆放大成满月并行 0.46s → 满月收出缺口成月牙 0.18s；浅→深严格倒放（月牙铺满 0.18s →
    满月缩回太阳圆 + 光芒外端向内聚拢 0.46s），全程纯描边线描无填充（V2.11.14）；
    图标位在司南顶栏显式设 `IconSize="20"`（库 V2.11.17 起 `KxThemeSwitchButton` 默认回到 14px，
    `KxIconButton` 其它按钮仍默认 20），与同组手机 / 刷新图标视觉等大；
  - **整窗换色的圆形揭示过渡收在 `ThemeManager.Apply` 一处**（V2.11.14 适配，当前 V2.11.19）：
    `KxThemeRevealTransition.TryPlayForApplication(() => ApplyCore(kind), ResolveRevealAccent, converge: dark)`
    ——切浅色从顶栏按钮向外扩散、切深色从四周向按钮圆心收缩（560ms，按钮形变在揭示后继续收尾）；
    库返回 false（启动未显示 / 最小化 / 离屏）才直接 `ApplyCore`。`MainWindow.OnClosed`、离屏渲染
    （`UiRenderTests`）与截图 harness 换肤后调 `KxThemeRevealTransition.CancelCurrent()`。
    主题偏好写回也在 `ApplyCore` 统一做（顶栏按钮 / 设置页 / 启动三条入口同一份 ui.json）；
    **V2.11.18 / V2.11.19 口径**：收缩方向按钮镜像改新旧两套 stage 按揭示权重逐像素混合、收尾驻留只用
    新主题 stage（消除浅→深收尾浅色圆盘）；换肤后库内同步 `UpdateLayout()` 再拍新快照（新图仍走 RTB）；
    旧图优先 `PrintWindow(PW_RENDERFULLCONTENT)` 直抓 + 四角按根圆角几何重建 alpha、旧/新快照复用静态
    像素缓冲（尺寸不变零分配）。**宿主结构前提**：`Window.Content` 是带底色的根 Border（圆角取
    `Clip` 的 `RectangleGeometry` 或 `Border.CornerRadius`）、内部有 Panel 作覆盖层宿主——司南
    `MainWindow`（根 `Border CornerRadius=18` + `ShellRoot` Grid）天然满足，不满足时库自动回退 RTB/原生降级；
  - 底部/侧栏导航胶囊用 `ui:KxNavButton`，选中态绑 `IsActive`（**不再用 `Tag="True"`**），
    四个颜色口 `HoverBackground`/`HoverForeground`/`ActiveBackground`/`ActiveForeground`；
  - **整条底部导航做成"一块玻璃 + 滑动选中胶囊"（Liquid Glass）用 `ui:KxLiquidGlassBar`（V2.7.0）**：
    当 `ItemsControl.ItemsPanel`，子项仍用 `KxNavButton` 但 `ActiveBackground` 必须设 `Transparent`
    （否则按钮自己的选中底色会盖住滑动胶囊），附加属性 `ui:KxLiquidGlassBar.IsActive` 与
    `IsActive` 绑同一份数据。**两条红线**：① 作为 ItemsPanel 的 Panel 不能自带额外视觉子层；
    ② 订阅 `CompositionTarget.Rendering` 必须自己制造首帧脏区、目标已重合时不订阅、收敛即退订
    （详见库 CHANGELOG V2.7.0 的两条踩坑与性能实测）；
    **V2.7.1 玻璃感三件套**（"看不出来是玻璃"的整改，缺一层都读不出玻璃）：
    ① `RingBrush` 暖棕细外圈（`Brush.GlassRing`）——白底上只有白边等于没有边；
    ② `ShadowBrush` 下沉柔影（`Brush.NavShadow`）——控件手绘 9 层递减 alpha 圆角矩形，
    **不是 Effect**，不损 ClearType；
    ③ `FrostSource` 真磨砂 —— **v0.1.11 起指向 `PageHost`（页面内容本身）**，
    不是整窗背景层 `MeshLayer`。磨砂要"透出页面文字与卡片"，指向背景层只能拍到
    留白与柔光斑，怎么调都像白板；`FrostBackdrop` 仍必传不透明页面底色 `Brush.Bg`
    （否则透明区域模糊后变深灰）；`FrostSettings` 显式传 `TintArgb="0"`
    （磨砂只模糊、不叠白雾，提亮交给 `GlassFill`）；`FrostOpacity` 设 **1.0**
    （磨砂是不透明内容快照，透过率由玻璃填充 alpha 决定）。
    填充用专用键 `Brush.NavGlass`（**v0.1.11 起 ~30% 白**；v0.1.10 的 96% 白等于
    不透明白板，背后内容只剩 4%，实测"看不出是玻璃"）。
  - **布局是覆盖式悬浮（v0.1.11 起）**：`PageHost` 占满整行，Dock 与它同处一个 Grid
    单元、靠 `VerticalAlignment=Bottom` 浮在页面上方，**不占行高**。页面滚到底时
    最后一行靠页面自己留底部安全区（整页滚动型尾部 `Margin` 84；固定高度 Grid 型
    根节点底部 64）。**新增页面必须自带这个安全区**，否则表格统计条/卡底操作
    会被玻璃永久遮住（4.4 红线）。
  - **导航项选中文字必须显式绑 `IsActive`**（v0.1.11 修）：`KxNavButton.ActiveForeground`
    的自动绑定实测不生效（两个主题下选中文字都取到 `Brush.Muted`，暗色主题
    `#B7A18C` 压在亮橙上约 2:1，糊成一片）。在内容 `StackPanel` 上用
    `Style` + `DataTrigger Binding="{Binding IsActive}"` 切 `TextElement.Foreground`
    到 `Brush.NavActiveForeground`（本地值优先级高于继承值，图标与标签一起生效）；
  - 环形图用 `ui:KxDonutChart`（段数据 `Value`/`Brush`/`PaletteKey`/`Label`/`Detail`/`PercentText`），
    气泡 5 个颜色 DP 由页面注入；中心文字仍由页面叠 TextBlock，`HoverChanged` 联动。
- **库内 V2.5.1 补充**：气泡/未读提示时给 `ui:KxIconButton` 置 `IsNudging="True"`，按钮会按
  `ClickMotion` 的节奏循环播放点击动效（点击按钮或清空气泡时置回 false 即停）。
- **库内 V2.5.3 · 背景水面**：登录页/空态页用 `ui:KxWaterRippleLayer`（`RingBrush`/`SplashBrush`
  由页面注入；控件不吃点击，父级 `MouseLeftButtonDown` 转发 `Splash(e.GetPosition(...))`）。
  常驻波是透视压扁的渐变波脊（不是同心圆描边），点击出落水浪花；不调整 `Perspective`
  以外的参数时与主题无关，明暗主题都直接用。
- **胶囊圆角用 `ui:KxCapsuleBorder`**（库 V2.4.1，替换 `<Border>` 标签即可，构造即绑半高；
  竖向窄条用 `Axis="Width"`），不要手写 `CornerRadius="99"`、也不要手抄半高 Binding。
  开发期圆角问题由 `KxRadiusAudit` 自动兜住（见 4.1 第 1 条），不靠记性。
- Windows 专用依赖一律进 `desktop/ThirdParty/`，根目录不出现只能被 Windows 使用的目录
  或构建属性文件。

## 4. 界面规范（来自设计稿 C）

- 桌面基准 `1440×900`；窗口最小 `1280×800`，内容可伸缩。
- 2026-12 主色重设计：Apple 式中性灰 + 系统蓝。亮主色 `#0071E3` / `#0A84FF`，暗主色 `#0A84FF` / `#409CFF`；
  强调靛紫 `#5E5CE6`（暗 `#7D7AFF`）；浅底 `#F5F5F7`；暗底 `#0B0B0D`。色值唯一真源仍是 `Themes/Sinan.Light/Dark.xaml`。
- 圆角三档：卡片 20（`Radius.Card`）、卡内 16（`Radius.CardInset`，同心=外半径−边距 4）、
  胶囊（设计稿 `--btnradius:99`，WPF 用库内 `KxCapsuleBorder`，一行标签自动半高）。
- 字体：`Microsoft YaHei UI`；数字用 `Consolas`。
- 一屏只保留 **1 个主操作**；顶栏可点 ≤4；侧栏 6 项；按钮 ≤10。
- 侧栏固定 6 项：项目总览 / 工作台 / 问题台账 / 数据交换 / 统计报表 / 系统设置。
- 状态色语义：绿=正常/已关闭，黄=临期/待确认，红=逾期/倒挂，青=信息/进行中。
- 所有列表必须有空状态；所有耗时操作必须有加载态；错误就地展开，不弹二级窗。
- **日期时间输入统一用 `Controls/DateTimeField`**（点击弹出"日历 + 时钟表盘"，
  `Controls/ClockFace` 自绘 24 小时 / 60 分钟两圈）：不要再拼 `DatePicker` + 时/分
  数字框，也不要在页面里各自实现弹层；值语义是本地 `DateTime?`，落库前统一走
  `AppTime.ComposeUtc`（UTC ISO、分钟精度）。
- 玻璃态只作用于页面内容区，不污染侧栏外壳；表格、`.card.inset` 保持不透明。
- 设计稿里的演示照片用占位图 + "演示"角标，不伪装成真实现场照片。

**玻璃态落地口径**：WPF 没有 CSS `backdrop-filter`，用三层近似，禁止用 `BlurEffect`
直接糊卡片内容（会把文字一起糊掉）：

1. 页面底层铺 3 个 `RadialGradientBrush` 柔光斑（系统蓝 / 靛紫 / 天蓝）；
2. 卡片用半透明渐变底 + 1px 亮边 + 顶缘内高光；
3. 外层 `DropShadowEffect` 做中性黑柔影；暗色主题换深灰半透明底 + 12% 白边。

`.card.inset`（卡套卡）与表格内部保持不透明，保证可读性。

### 4.1 圆角与裁剪

> 2026-11-24 实机整改沉淀：AIris 已踩过一遍，司南复现同一坑，以下每一条都是实测结论。

1. **胶囊不许写 `CornerRadius="99"`，也不要手抄半高 Binding**。WPF 会把横向/纵向半径**分别**
   钳到 `宽/2`、`高/2`：宽按钮上 99 变"横 99 / 纵 半高"，端头画成椭圆、收弧过急，看起来就是
   "尖的、橄榄球"。CSS 的 `border-radius:99px` 则会统一缩到 `min(宽,高)/2` 的正圆，所以设计稿
   99 不能照抄成数字。统一用库内 `KxCapsuleBorder`（替换 `<Border>` 标签即可，构造即绑
   `ActualHeight/2`；竖向窄条用 `Axis="Width"`），**不再靠"记得写对"**：Kaleidoscope.UI V2.4.1
   已把根因固化成控件，并提供 `KxRadiusAudit` 运行时自检——司南在 Debug 构建的首窗渲染与每次
   页面切换后自动扫描，命中写日志 WARN（`[圆角自检·…]`），开发期就能发现，不必等用户说"太尖"。
2. **"胶囊"是语义类别，不是某一组具体控件**。按钮、输入框、下拉框、Chip、导航项、细进度条
   都是胶囊；新增同类控件直接用 `KxCapsuleBorder`，不要再发明第三套圆角。
3. **设计稿本身多档**。`extra.css` 里 2/4/5/6/7/8/10/12/16/18/20/99 都有真实用途
   （复选框 4、品牌印章 7、头像 50%、卡片 20、内卡 16…）。照抄页面散值是对的，
   **禁止"统一成一套圆角"**；只统一语义，不统一数字。
4. **同心半径 = 外层半径 − 内外间距**。卡里的内卡用 16（20−4），别内外都写 20，否则
   视觉上"内卡比外卡还圆"。贴边破角时按父级实际半径裁，不要另给一个小圆角。
5. **`Border.CornerRadius` 不裁子元素**。它只画自己的边框和背景；子元素（图片、色块、
   表格）会照旧戳出直角。需要圆角裁子元素时，挂 `ui:KxRoundedClip`（或让子元素自身带同半径）。
6. **卡片带 `Fx.CardShadow` 时禁止挂 `KxRoundedClip`**。`KxRoundedClip` 的实现是 `Clip`，
   Clip 在 Effect 之后生效，会把 `DropShadowEffect` 的外扩柔影一起裁掉，玻璃态立刻变"贴纸"。
   正确做法：卡片本身不裁，只给**贴边的子元素**（图片、表头、底部条）单独挂裁剪。
7. **禁用 `ClipToBounds="True"` 代替圆角**：它裁的是矩形，四角还是直角，只是把溢出藏了。
8. **目检必须放大四角**。1440×900 的 1x 全页截图看不出 1–2px 的破角/漏白；用脚本把
   目标区域放大 3–6 倍逐张看，明/暗主题各一轮，重点看胶囊两端、卡片四角、表格右上角。

### 4.2 系统默认白底（表格 / 滚动条，深色主题必查）

- `ListView` 的默认模板里 `ScrollViewer` 背景取 `SystemColors.WindowBrush`（**永远是纯白**），
  列宽总和小于控件宽度时，右侧会露白；深色主题下整条发亮。
- `GridView` 还会自动补一个**尾部填充列**，它的列头是框架内部 new 的 `GridViewColumnHeader`，
  拿不到页面上给真实列设的 `HeaderContainerStyle`，会退回 Aero2 白底模板 —— 表头右侧再露一块白。
- 两条都要治：`Grid.Table` 模板里把 `ScrollViewer.Background` 固定 `Transparent`；
  并在 `Sinan.Controls.xaml` 里放一个**无 key 的隐式 `GridViewColumnHeader` 样式**
  `BasedOn="{StaticResource Grid.Header}"`，覆盖填充列头。
- 滚动条同理：`Scroll.Thin` 必须是**无 key 的隐式 `ScrollBar` 样式**。只给 `x:Key` 等于没有——
  页面里没人显式引用，全部退回 Aero 模板：白底轨道 + 直角上下箭头，深色下整条发亮。
  自绘滚动条模板时记得补 `Track.DecreaseRepeatButton/IncreaseRepeatButton`（透明 `RepeatButton`
  绑定 `ScrollBar.PageUpCommand/PageDownCommand`），否则点轨道翻页失效。

### 4.3 文本清晰度（ClearType / 分层窗口 / 小字号，2026-11-25 实机整改）

**根因**：WPF `AllowsTransparency=True`（分层窗口 `WS_EX_LAYERED`）的最终呈现面是
32bpp ARGB 位图，系统会**强制关闭 ClearType**，整窗文字退化为灰度抗锯齿。100% DPI 下
9~11.5px 中文会明显发虚（登录页数据文件路径 / 演示账号 / 数据目录是典型；换页面也一样）。

**落地口径**：司南主窗 `MainWindow`、登录窗 `LoginWindow`、全部 `ChromeDialogWindow`
弹窗一律 override `UseLayeredWindow => false`，关掉分层窗口，改走 `SetWindowRgn`
物理圆角裁剪（半径取 `Fn.ShellRadius=18`），恢复 ClearType。

- 代价一：圆角边缘是 1bit 硬裁剪（无抗锯齿），1x 下每级约 1px 阶梯；放大 3x 以上可见，
  正常观看距离可接受。
- 代价二：窗口外柔影被裁掉（弹窗 `Fx.WinShadow` 不再显示）。这是"文字清晰优先"的明确取舍，
  不要为了阴影再改回分层。
- 非分层窗口 `Background` 必须设主题底色（登录/主窗 `Brush.Bg`，弹窗基类
  `Brush.Fresh.WinBg`），否则四角/首帧会露系统白底。
- 最大化时 `ApplyRoundWindowRegion` 清除 Region（`SetWindowRgn(hwnd, IntPtr.Zero)`），
  还原时重挂；跨屏 DPI 变化走 `DpiChanged` 重算。**新窗口**沿用这套即可，不要自己写 Region 代码。

**配套文字规则**：

1. 窗口根统一 `UseLayoutRounding="True"`（布局取整，避免半像素定位）+
   `TextOptions.TextFormattingMode="Display"`（小字号按整数像素出字形）；大标题（`T.H1`）
   保留 `Ideal`，避免 19px 以上标题边缘发硬。
2. 明主题 `Brush.Muted` 已加深到 `#6B5C4B`（原 `#7D6E5E`），`Brush.Faint` 为 `#8F806C`；
   小字不要再往更浅调。暗主题 `Brush.Muted` 已有 7:1 对比度，不动。
3. **含文字的容器一律不挂 `Effect`**（2026-11-25 实测落地）：`DropShadowEffect` 会把
   "元素 + 整棵子树"先渲染到离屏位图再合成，位图面不支持 ClearType——同一个登录卡片，
   有 Effect 时文字亚像素色偏指标 1.32（灰度抗锯齿），摘掉后 5.84（与卡片外持平）。
   本项目已全部摘除：`Card` 样式、`Btn.Primary`（hover 改用 `Brush.PrimaryGradHover` 提亮）、
   `Nav.Item` 选中态、ComboBox 下拉 Popup、底部导航胶囊。登录页品牌印章（纯图形、无文字）
   保留 `Fx.PrimaryGlow`。**新增卡片/容器不要再挂 Effect**，柔影由页面底层柔光斑
   （`Brush.MeshA/B/C`）承担。
4. 可读正文 ≥ 10.5px，说明性文字 ≥ 10px；9 / 9.5px 只留给装饰性角标、缩略图序号等
   非阅读内容。登录页的路径、演示账号、数据目录已按此上调。
5. 阅读密集型内容（表格、表单、列表）放在 `Card.Inset` 上：`Brush.CardWell` 已改为
   **完全不透明**（明 `#FCF7EF` / 暗 `#2E2218`），保证表格文字走 ClearType。
   玻璃卡片（`Brush.GlassBg` 半透明）只承载标题、KPI 数字等大字号内容——实测半透明背景
   本身不阻止 ClearType（合成后背景不透明即可），但别把长段小字放进玻璃层。

### 4.4 页面高度与底部 Dock（2026-11-26 详情页整改，2026-12-10 改覆盖式）

**v0.1.11 起布局是覆盖式悬浮**：`PageHost` 占满内容区整行，Dock 与它同处一个 `Grid`
单元、靠 `VerticalAlignment=Bottom` 浮在页面上方，**不再占一行行高**。这样页面内容能
一直滚到窗口底部、从玻璃底下穿过去（磨砂才有内容可透）。

代价是 Dock 会**真的盖住**页面底部，所以每个页面必须自带底部安全区，否则滚到底时
最后一行被永久遮住：

| 页面类型 | 做法 | 留白 |
|---|---|---|
| 整页 `ScrollViewer`（Dashboard / Overview / Settings） | 滚动内容根 `StackPanel` 的 `Margin` 末位 | 84（Dock 55 + 间距 9 + 余量 20） |
| 固定高度 `Grid`（IssueList / Machines / Exchange / Report / Subproject / IssueDetail） | 根 `Grid` 的 `Margin` 末位，整体上移 | 64 |

**新增页面必须二选一加上这个安全区**，这是 4.4 现在唯一会踩的坑（历史上"详情页卡底
按钮被遮住"就是这么来的）。

**落地口径（不变）**：主操作不放进整页滚动区。

- 详情页按设计稿 p2 固定一屏：根 `Grid` 行 = 摘要卡 Auto / 编辑区 Auto / 提示 Auto /
  主体 `*`；左卡 = 卡头 Auto / 内容区 `*`（内部 `ScrollViewer`）/ 卡底操作 Auto；
  右栏三张卡各自 `Auto` 并可整列滚动。1440×900 与 1280×800、编辑态展开下卡底按钮
  均常驻可见（覆盖式改造后已重新实测通过）。
- 新增页面同理：先问"这一屏的主操作是什么"，把它固定在不滚动的行里，
  只让明细/列表滚；不要指望用户先滚到底才能点保存/推进。

## 5. 弹窗规范

1. **ViewModel 不 new Window**：一律走 `IDialogService`。新增弹窗在
   `Services/DialogRequests.cs` 加请求/结果 DTO，接口加一个方法，
   ViewModel 只认 DTO——换实现（改成内联面板）不动业务代码。
2. **弹窗根用 `ChromeDialogWindow`**（库内），标题栏/圆角/投影/主题键全部来自库，
   不在页面里重复实现。`Load(request)` 由 DialogService 在 `ShowDialog` 前调用，
   不给 ViewModel 做"半初始化"的无参构造。
3. **危险操作必须二次确认**：删除问题要手抄问题号（逐字比对，不匹配按钮置灰），
   并如实列出"影响几条留痕 / 几张照片"。
4. **"保存前必须知道"的提示不进滚动区**：倒挂红条、就地错误固定在表单下方常驻；
   放滚动区里会被后面的输入框挤出可视区，用户没滚到底就点了保存，然后什么也没发生。
5. **主操作常驻可见**：导出这类主按钮固定在面板底部，滚动区只放"看"的内容
   （1440×900 下内容会顶出可视区，按钮留在滚动区里就得先滚到底才能点）。
6. **列表项必须给 `AccessibleName`**：默认名是类型名，同类多项全同名，
   读屏与自动化都定位不到（导出范围/版式、设备表行、总览卡片按钮都踩过）。
7. **三选一优先用 `ListBox + SelectionItemPattern`，不要自绘 `RadioButton` 模板**：
   自绘 RadioButton 模板在 UIA 里 `IsOffscreen` 返回 unknown，`click`/`select` 都会
   actionability 超时——读屏用户与自动化都点不到。ListBox 的 ItemContainerStyle 一样能做
   卡片式外观，还自带选中语义（导入"写入范围"、导出"范围/版式"都是这套）。
8. **弹窗里的数字必须来自真实数据**：导入确认的五格计数、导出的"将包含"逐条，
   全部由预览/查询结果填入，不允许照抄设计稿的演示值（`36 条`、`D:\Sinan\outbox\` 都是占位）。
   条目数随数据变化时，那一块要放进 `ScrollViewer`，不要靠调高固定窗口高度硬塞。

## 6. Excel 无损与导出

### 6.1 无损验收（每次改动导入/导出必跑）

1. 问题条数导入前后一致（当前演示库 36 条）；
2. 标题、解决措施逐字一致；
3. 责任人原文一致（含 `/` 多人）；
4. 日期原文一致（`11.5` 不得变成 `2026-11-05`）；
5. `/` 与空白计数不混淆；
6. 机台号、序号逐字一致；
7. 行顺序按 `source_row` 一致；
8. 已知脏数据（`已下图`、`P73913118`）原样保留。

### 6.2 导出结构

三种版式由 `ExportRequest.Layout` 决定，**口径全部复用 `StageRules`**，
禁止在导出代码里另写一套倒挂/逾期判断：

| Layout | 内容 | 给谁看 |
|---|---|---|
| `original`（默认） | 客户原表版式：三行表头、两级列组、列宽、冻结、视觉合并 | 回给客户 |
| `standard` | 标准明细：一行一条，四阶段拆独立列 | 二次分析 |
| `summary` | 统计汇总：总览 + 责任人负载 + 阶段填写率 + 倒挂清单 | 协调会 |

导出范围由 `ExportRequest.Scope` 决定（`all` / `inverted` / `overdue` / `photos`），
只按库内已有字段过滤，不在导出时重算口径。附加页放附件清单/变更记录，不破坏原表版式。
默认 `.xlsx`，兼容 `.xls`。**同一分钟内多次导出不得互相覆盖**：撞名追加 `_2`/`_3`。

## 7. 运行时数据（Windows）

运行时数据**不放在仓库**：

- 数据库：`%LOCALAPPDATA%\Sinan\data\sinan.db`（可用环境变量 `SINAN_DATA_DIR` 覆盖）
- 附件：`%LOCALAPPDATA%\Sinan\attachments\`
- 日志：`%LOCALAPPDATA%\Sinan\logs\`
- 导入归档：`%LOCALAPPDATA%\Sinan\archive\`

界面上显示的数据路径必须取实际值，不能抄设计稿里的 `D:\Sinan\data\sinan.db`。

## 8. 构建与验证

```powershell
# 还原 + 构建
dotnet build desktop/Sinan.sln -c Debug

# 运行（开发期）
dotnet run --project desktop/src/Sinan.App/Sinan.App.csproj

# 数据层/Excel/UI 渲染回归（当前 256 条）
dotnet test desktop/tests/Sinan.Tests/Sinan.Tests.csproj -c Debug

# 后台静默 UI 冒烟（截图 + 圆角自检，不抢焦点）
dotnet run --project tools/ui_smoke/UiSmoke.csproj -c Debug -- --launch --restart

# 端到端写入验证（新建→详情→删除，独立临时库）
dotnet run --project tools/ui_smoke/UiSmoke.csproj -c Debug -- --launch --restart `
  --no-pages --write-test --data-dir "$env:TEMP\sinan-e2e"

# Kaleidoscope 控件复用审计（新建/改控件样式后跑；KX003 为司南反向显隐转换器，
# 库内只有正向 TrueToVisibility，WPF 不支持转换器串联，已人工确认保留）
python desktop/ThirdParty/Kaleidoscope/Kaleidoscope.UI/WPF/tools/kx_ui_audit.py desktop/src/Sinan.App
```

- 成功标准：`Sinan.App.exe` 生成、0 error、主窗能显示、数据库自动建表并种内置账号（演示数据由设置页手动注入）。
- **改完必须构建**；WPF 改动还要启动实机截图目检。SDK 工程新增文件漏编时删 `obj`/`bin` 整编。
- 首次启动内置账号见根 `../AGENTS.md`（`admin / 123456`、开发者后门 `dev / dev123`；`engineer` 已停用，老库升级时保留记录并置 `active=0`）。
- 登录体验：工号默认回填上次登录值（`UiPrefs.LastEmployeeNo`，不再有"记住工号"开关）；
  「记住密码」用 Windows DPAPI（`Services/PasswordVault`，CurrentUser 范围）加密存
  `ui.json`，不落明文，换机器/换 Windows 账户解不开就静默回落手动输入。
  以下三条路径必须清掉已存密文：用户取消勾选、登录报密码错误（手机端改密同步回来）、
  桌面端改密成功。
- 演示数据（`source_batch_id='seed'`）注入/关闭都走设置页按钮并即时刷新（热更）：
  注入只允许空台账；关闭复用 `IssueRepository.Delete` 软删除（写 change_log，
  已配对手机下次同步收到删除）；`SeedBootstrapper` 已幂等（UPSERT 恢复软删除行），
  可反复开关。
- 数据库 schema 变更：改 `shared/db/schema.sql` + 升 `schema_version` + 写迁移；
  同步改桌面仓储与手机 `sqflite`（见根第 8 节）。
- 同步服务默认端口 `5180`，仅监听局域网；Windows 防火墙首次放行需用户确认。

## 9. 交付清单（桌面端）

在根目录通用清单之外，逐条确认：

- [ ] `dotnet build desktop/Sinan.sln -c Debug` 0 error；
- [ ] 实际启动程序，主流程点一遍（登录 → 总览 → 台账 → 详情 → 新建/推进）；
- [ ] 关键页面截图目检（含明/暗主题各一次）；Debug 日志里 `[圆角自检·…]` 为"通过"
      （有 WARN 就修）；
- [ ] 改了 Excel 导入/导出：跑 6.1 的 8 条断言；
- [ ] 改了界面：桌面 1440×900 与最小 1280×800 各看一次，四角放大目检；
- [ ] `dotnet test` 全过（当前 256 条）；
- [ ] 改了同步：桌面端 `SyncServer` 与 `shared/api/` 契约一致。

## 10. 常用文件导航（桌面端）

| 文件 | 作用 |
|---|---|
| `desktop/src/Sinan.App/App.xaml.cs` | 组合根：数据库初始化、服务装配、主窗启动 |
| `desktop/src/Sinan.App/ViewModels/ShellViewModel.cs` | 主壳导航、会话、主题（唯一 `ThemeManager.Changed` 订阅者） |
| `desktop/src/Sinan.App/Views/MainWindow.xaml.cs` | 窗口 glue + Debug 期圆角自检入口（`KxRadiusAudit`） |
| `desktop/src/Sinan.App/Views/SubprojectPage.xaml` | 分项目 · 设备问题预览（设计稿 p1 project） |
| `desktop/src/Sinan.App/Views/MachinesPage.xaml` | 设备清单（顶栏"31 台设备"胶囊）：按分项目归组，下钻到设备问题预览 |
| `desktop/src/Sinan.App/Services/DialogRequests.cs` | 五个业务弹窗的请求/结果 DTO（阶段/删除/照片/导入确认/导出确认） |
| `desktop/src/Sinan.App/Views/StageDialog.xaml` | 更新阶段弹窗（设计稿 dlg-stage） |
| `desktop/src/Sinan.App/Views/DeleteIssueDialog.xaml` | 删除问题二次确认（设计稿 dlg-del） |
| `desktop/src/Sinan.App/Views/PhotoViewerDialog.xaml` | 查看现场照片（设计稿 dlg-photo） |
| `desktop/src/Sinan.App/Views/ImportConfirmDialog.xaml` | 确认导入 / 冲突逐条处置（设计稿 dlg-import-conflict） |
| `desktop/src/Sinan.App/Views/ExportConfirmDialog.xaml` | 开始导出（设计稿 dlg-export） |
| `desktop/src/Sinan.App/Views/ExchangePage.xaml` | 数据交换：导入四步向导 + 导出三选一 |
| `desktop/ThirdParty/Kaleidoscope/Kaleidoscope.UI/WPF/Views/KxCapsuleBorder.cs` | 胶囊圆角控件（一行标签，自动半高） |
| `desktop/ThirdParty/Kaleidoscope/Kaleidoscope.UI/WPF/Views/KxRadiusAudit.cs` | 圆角体检器（椭圆化圆角运行时报告） |
| `desktop/src/Sinan.App/Services/ThemeManager.cs` | 明暗主题唯一换肤入口：字典替换 + `KxThemeRevealTransition` 双向揭示 + 偏好持久化 |
| `desktop/ThirdParty/Kaleidoscope/Kaleidoscope.UI/WPF/Views/KxIconButton.cs` | 圆形图标按钮（Geometry 图标 + 悬停柔光 + 点击动效/光弧，V2.5.0） |
| `desktop/ThirdParty/Kaleidoscope/Kaleidoscope.UI/WPF/Views/KxThemeSwitchButton.cs` | 主题切换按钮（太阳↔月亮 `SunMoonGlyph` 连续形变，点击瞬间换肤；库默认图标位 14px，司南实例显式 `IconSize="20"`，V2.11.17） |
| `desktop/ThirdParty/Kaleidoscope/Kaleidoscope.UI/WPF/Views/KxThemeRevealTransition.cs` | 主题切换双向圆形揭示过渡（V2.11.16 原生分层覆盖窗位图合成；V2.11.18 双按钮 stage 权重混合 + 收尾新主题终态；V2.11.19 旧图 PrintWindow 捕获 + 四角 alpha 重建 + 快照缓冲复用，拆 `.Capture.cs` / `.Bitmap.cs` / `.Native.cs` 四文件） |
| `desktop/ThirdParty/Kaleidoscope/Kaleidoscope.UI/WPF/Views/KxToolGroup.cs` | 玻璃胶囊工具组（KxCapsuleBorder 外壳 + 间距，UIA 暴露 Group，V2.5.0） |
| `desktop/ThirdParty/Kaleidoscope/Kaleidoscope.UI/WPF/Views/KxNavButton.cs` | 导航胶囊按钮（IsActive 选中态 + 四色注入，V2.5.0） |
| `desktop/ThirdParty/Kaleidoscope/Kaleidoscope.UI/WPF/Views/KxLiquidGlassBar.cs` | 液态玻璃导航条（玻璃底 + 弹簧滑动选中胶囊 + V2.7.1 真磨砂/暖棕外圈/下沉柔影） |
| `desktop/ThirdParty/Kaleidoscope/Kaleidoscope.UI/WPF/Views/KxWpfFrost.cs` | WPF 毛玻璃工具（整元素 / `TryCreateRegionBackdrop` 区域版；`backdropFill` 打底防透明黑变深灰） |
| `desktop/ThirdParty/Kaleidoscope/Kaleidoscope.UI/WPF/Views/KxDonutChart.cs` | 交互式环形图 + 环绕气泡（段色/气泡色由宿主注入，V2.5.0；V2.5.1 命中滞回） |
| `desktop/ThirdParty/Kaleidoscope/Kaleidoscope.UI/WPF/Views/KxWaterRippleLayer.cs` | 背景水面装饰层（透视波脊 + 波光反光条 + 点击落水浪花，两色注入，V2.5.3） |
| `desktop/src/Sinan.App/Services/SyncServer.cs` | 局域网同步服务（配对/增量/附件） |
| `desktop/src/Sinan.App/Services/PairingSession.cs` | 配对二维码唯一会话（设置页与顶栏弹窗共用同一未使用码） |
| `desktop/src/Sinan.App/Views/PairQrDialog.xaml` | 顶栏手机图标弹出的配对二维码（白底，含 6 位码与倒计时） |
| `desktop/tests/Sinan.Tests/Ui/UiRenderTests.cs` | 离屏渲染回归：6 页 × 明暗双主题 + 登录窗 + 6 弹窗，不建可见窗口 |
| `desktop/src/Sinan.Data/Excel/` | 导入解析、导出渲染、往返校验 |
| `tools/ui_smoke/Program.cs` | 后台静默 UI 冒烟：登录 → 逐页/弹窗截图 → 圆角自检；`--write-test` 走新建→删除全链路 |
