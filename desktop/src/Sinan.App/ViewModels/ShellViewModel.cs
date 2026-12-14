using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Media;
using Sinan.App.Mvvm;
using Sinan.App.Services;
using Sinan.Core.Utils;

namespace Sinan.App.ViewModels;

/// <summary>
/// 主壳：顶栏 + 侧栏 6 项 + 页面容器 + 底部状态条。
///
/// 导航规则（desktop/AGENTS.md 第 4 节）：
/// - 侧栏固定 6 项，一屏只保留 1 个主操作（顶栏"＋ 新建问题"）；
/// - 页面 VM 缓存复用，切走再切回保留筛选/滚动；
/// - 详情页不进缓存（每次按 issueId 重新读取，避免看到过期数据）。
///
/// 开窗（登录/退出/新建弹窗）不在 VM 里 new Window，统一发事件给 code-behind。
/// </summary>
public sealed class ShellViewModel : ObservableObject, INavigationService
{
    public const string PageOverview = "overview";
    public const string PageDashboard = "dashboard";
    public const string PageIssues = "issues";
    public const string PageExchange = "exchange";
    public const string PageReport = "report";
    public const string PageSettings = "settings";
    /// <summary>设备清单（二级页，不进侧栏）：顶栏"31 台设备"胶囊进入，按分项目归组看每台设备。</summary>
    public const string PageMachines = "machines";

    private readonly App _app;
    private readonly Dictionary<string, object> _cache = new(StringComparer.Ordinal);
    private object? _currentPage;
    private string _currentKey = PageOverview;
    private string _title = "项目总览";
    private string _subtitle = "";
    private string _projectCode = "P7391";
    private bool _canGoBack;

    /// <summary>从图标资源字典取 24×24 矢量几何（Themes/Sinan.Icons.xaml 已在 App.xaml 合并）。</summary>
    private static Geometry FindIcon(string key)
        => System.Windows.Application.Current?.TryFindResource(key) as Geometry ?? Geometry.Empty;

    public ShellViewModel(App app)
    {
        _app = app;

        var user = app.Session.User;
        RefreshUser();

        var currentProjectId = app.ProjectsContext.CurrentId;
        var issues = app.Issues.All(currentProjectId);
        _invertedCount = issues.Count(i => i.IsInverted);
        _issueTotal = issues.Count;
        _photoCount = issues.Sum(i => i.PhotoCount);
        _machineCount = issues.Select(i => i.MachineId).Distinct().Count();
        _subprojectCount = issues.Where(i => i.SubprojectId != null)
            .Select(i => i.SubprojectId).Distinct().Count();

        NavItems = new ObservableCollection<NavItem>
        {
            new(PageOverview, FindIcon("Ico.Home"), "项目总览"),
            new(PageDashboard, FindIcon("Ico.Grid"), "工作台"),
            new(PageIssues, FindIcon("Ico.List"), "问题台账") { Badge = _issueTotal },
            new(PageExchange, FindIcon("Ico.Swap"), "数据交换"),
            new(PageReport, FindIcon("Ico.Chart"), "统计报表"),
            new(PageSettings, FindIcon("Ico.Gear"), "系统设置")
        };

        _projectCode = app.ProjectsContext.Current?.Code ?? "P7391";
        DataAsOf = $"数据截至 {DateTime.Now:MM-dd HH:mm}";
        VersionText = $"{AppInfo.VersionLabel} · 离线模式 · 库 {_app.Database.Paths.DbPath}";

        NavigateCommand = new RelayCommand(p => Navigate(p as string ?? PageDashboard));
        RefreshCommand = new RelayCommand(RefreshCurrentPage);
        ToggleThemeCommand = new RelayCommand(ToggleTheme);
        SignOutCommand = new RelayCommand(() => SignOutRequested?.Invoke(this, EventArgs.Empty));
        ChangePasswordCommand = new RelayCommand(() => ChangePasswordRequested?.Invoke(this, EventArgs.Empty));
        EditProfileCommand = new RelayCommand(() => EditProfileRequested?.Invoke(this, EventArgs.Empty));
        NewIssueCommand = new RelayCommand(() => NewIssueRequested?.Invoke(this, EventArgs.Empty));
        OpenProjectSwitchCommand = new RelayCommand(OpenProjectSwitch);
        BackCommand = new RelayCommand(Back);
        ShowPairQrCommand = new RelayCommand(ShowPairQr);
        ShowMachinesCommand = new RelayCommand(NavigateToMachines);
        ShowInvertedCommand = new RelayCommand(NavigateToInverted);

        // 设置页也能切主题：主题变化后顶栏图标同步（静态事件生命周期=应用，无需退订）。
        // 设置页自己的"当前主题/切换到…"文案也在这里一并刷新——该 VM 被 _cache 缓存复用，
        // 只在 ToggleTheme 里刷自己会漏掉"顶栏切主题"这条路径。
        ThemeManager.Changed += (_, _) =>
        {
            OnPropertiesChanged(nameof(IsDarkTheme), nameof(ThemeTip));
            if (_cache.TryGetValue(PageSettings, out var cached) && cached is SettingsViewModel settings)
                settings.RefreshTheme();
        };

        Navigate(PageOverview);
    }

    public event EventHandler? SignOutRequested;
    public event EventHandler? ChangePasswordRequested;
    public event EventHandler? EditProfileRequested;
    public event EventHandler? NewIssueRequested;

    public ObservableCollection<NavItem> NavItems { get; }
    public string UserName { get; private set; } = "";
    public string UserInitial { get; private set; } = "?";
    public string RoleDisplay { get; private set; } = "";
    public bool IsAdmin { get; private set; }

    /// <summary>当前用户头像（ImageSource）；null = 未设置头像（顶栏显示首字占位圆）。</summary>
    public ImageSource? UserAvatarImage { get; private set; }
    public bool HasAvatarImage => UserAvatarImage != null;

    /// <summary>
    /// 重读会话用户刷新顶栏（昵称/头像可随时在"编辑资料"里改）。
    /// 构造时调一次；编辑资料保存成功后由 code-behind 再调。
    /// </summary>
    public void RefreshUser()
    {
        var user = _app.Session.User;
        UserName = user?.Name ?? "未登录";
        UserInitial = user?.Initial ?? "?";
        RoleDisplay = user?.RoleDisplay ?? "";
        IsAdmin = user?.IsAdmin == true;
        UserAvatarImage = user == null
            ? null
            : Services.UserAvatar.Load(user.Avatar, _app.Database.Paths.AvatarsDir);
        OnPropertiesChanged(nameof(UserName), nameof(UserInitial), nameof(RoleDisplay),
            nameof(IsAdmin), nameof(UserAvatarImage), nameof(HasAvatarImage));
    }

    /// <summary>当前总项目号；切换项目后会变，所有页面标题/顶栏都绑它。</summary>
    public string ProjectCode
    {
        get => _projectCode;
        private set
        {
            if (!SetProperty(ref _projectCode, value)) return;
            OnPropertiesChanged(nameof(ProjectSubtitle));
        }
    }

    public string ProjectSubtitle => $"{ProjectCode} · Program Overview";
    public string DataAsOf { get; private set; }
    public string VersionText { get; }
    public int IssueTotal => _issueTotal;
    public int InvertedCount => _invertedCount;
    public int PhotoCount => _photoCount;
    public int SubprojectCount => _subprojectCount;
    public int MachineCount => _machineCount;

    private int _issueTotal;
    private int _invertedCount;
    private int _photoCount;
    private int _subprojectCount;
    private int _machineCount;

    public string InvertedBadge => $"{InvertedCount} 条计划倒挂";
    public bool HasInverted => InvertedCount > 0;

    /// <summary>
    /// 当前是否深色主题。驱动顶栏 <c>KxThemeSwitchButton</c> 的双向绑定。
    /// <para>
    /// getter 直接读 ThemeManager，不缓存第二份状态；setter 由控件在动画中途写回，
    /// 这里只负责真正换主题字典（<see cref="ThemeManager.Changed"/> 会 Raise 一次，
    /// 绑定读回真值后与控件内部状态一致）。
    /// </para>
    /// <para>
    /// 外部主动改（如快捷键）时控件不会播动画，直接切到目标图标——与"立刻生效"的预期一致。
    /// </para>
    /// </summary>
    public bool IsDarkTheme
    {
        get => ThemeManager.Current == ThemeKind.Dark;
        set
        {
            ThemeKind kind = value ? ThemeKind.Dark : ThemeKind.Light;
            if (ThemeManager.Current == kind) return;
            ThemeManager.Apply(kind);
        }
    }

    public string ThemeTip => ThemeManager.Current == ThemeKind.Dark ? "切换到浅色主题" : "切换到深色主题";

    public object? CurrentPage
    {
        get => _currentPage;
        private set => SetProperty(ref _currentPage, value);
    }

    public string Title
    {
        get => _title;
        private set => SetProperty(ref _title, value);
    }

    public string Subtitle
    {
        get => _subtitle;
        private set => SetProperty(ref _subtitle, value);
    }

    public bool CanGoBack
    {
        get => _canGoBack;
        private set => SetProperty(ref _canGoBack, value);
    }

    public string CurrentKey => _currentKey;

    /// <summary>总览页专用：顶栏显示"← 工作台"（设计稿 projects 页），其他页用返回按钮。</summary>
    public bool IsOverview => _currentKey == PageOverview;

    public RelayCommand NavigateCommand { get; }
    public RelayCommand RefreshCommand { get; }
    public RelayCommand ToggleThemeCommand { get; }
    public RelayCommand SignOutCommand { get; }
    public RelayCommand ChangePasswordCommand { get; }
    public RelayCommand EditProfileCommand { get; }
    public RelayCommand NewIssueCommand { get; }
    public RelayCommand OpenProjectSwitchCommand { get; }
    public RelayCommand BackCommand { get; }

    /// <summary>顶栏手机图标：直接弹出扫码配对二维码（服务未运行时如实提示）。</summary>
    public RelayCommand ShowPairQrCommand { get; }

    /// <summary>顶栏"31 台设备"胶囊：打开设备清单（二级页）。</summary>
    public RelayCommand ShowMachinesCommand { get; }

    /// <summary>顶栏"5 条倒挂"胶囊：进台账并只保留倒挂筛选。</summary>
    public RelayCommand ShowInvertedCommand { get; }

    private readonly Stack<string> _history = new();

    public void Navigate(string pageKey)
    {
        if (!IsShellPage(pageKey)) pageKey = PageDashboard;
        if (_currentKey == pageKey && _currentPage != null && _history.Count == 0) return;

        if (_currentPage != null && _history.Count == 0) _history.Clear();
        OpenPage(pageKey, pushHistory: false);
    }

    public void NavigateToIssue(string issueId)
    {
        if (string.IsNullOrWhiteSpace(issueId)) return;
        var issue = _app.Issues.Get(issueId);
        if (issue == null)
        {
            _app.Dialogs.Alert("问题不存在", "该问题可能已被删除，请刷新台账。");
            return;
        }

        _history.Push(_currentKey);
        CanGoBack = true;
        SetActive(null);
        CurrentPage = new IssueDetailViewModel(_app, this, issue);
        // 设计稿 app-bar：标题是问题号（P7391-009），副标题是"问题详情 · 机台号"。
        Title = issue.DisplayCode;
        Subtitle = $"问题详情 · {issue.MachineCode}";
        OnPropertiesChanged(nameof(IsOverview), nameof(CanGoBack));
    }

    public void NavigateToIssues(string? subprojectCode)
    {
        if (_cache.TryGetValue(PageIssues, out var cached) && cached is IssueListViewModel list)
            list.SetSubprojectFilter(subprojectCode);
        Navigate(PageIssues);
    }

    /// <summary>
    /// 打开分项目设备问题预览页。不走 _cache：这一页强绑定某个分项目代码，
    /// 缓存会让"P7391-01 → P7391-02"复用旧 VM 显示错误数据。
    /// </summary>
    public void NavigateToSubproject(string? subprojectCode, string? machineCode = null)
    {
        SubprojectViewModel page;
        try
        {
            page = new SubprojectViewModel(_app, this, subprojectCode, machineCode);
        }
        catch (InvalidOperationException)
        {
            // 分项目代码对不上（例如种子被清空）：如实告知并留在总览页，不静默跳空页。
            _app.Dialogs.Alert("分项目不存在", $"找不到分项目「{subprojectCode}」，可能数据已变更，请刷新总览。");
            Navigate(PageOverview);
            return;
        }

        _history.Push(_currentKey);
        CanGoBack = true;
        SetActive(PageOverview);
        CurrentPage = page;
        Title = page.Code;
        // 设计稿 app-title：主标题 P7391-01，副标题"分项目预览 · 10 台设备"。
        Subtitle = $"分项目预览 · {page.MachineCount} 台设备";
        OnPropertiesChanged(nameof(IsOverview), nameof(CanGoBack));
    }

    /// <summary>
    /// 顶栏"31 台设备"胶囊：打开设备清单（二级页，不进侧栏）。
    /// 每次进入都重建 VM：设备数是实时聚合，缓存会显示导入前的旧行。
    /// 侧栏保持"项目总览"高亮——设备清单是总览的下钻，不是新的主功能页。
    /// </summary>
    public void NavigateToMachines()
    {
        _cache.Remove(PageMachines);
        OpenPage(PageMachines, pushHistory: true);
        SetActive(PageOverview);
        OnPropertiesChanged(nameof(IsOverview), nameof(CanGoBack));
    }

    /// <summary>
    /// 顶栏"5 条倒挂"胶囊：切到问题台账，并清掉其他筛选、只留"只看倒挂"。
    /// 必须先 Navigate 再设置筛选：页面首次创建时构造里已经 ApplyFilters 过一次，
    /// 直接改属性会再筛一遍，顺序反过来会先闪一下全量列表。
    /// </summary>
    public void NavigateToInverted()
    {
        Navigate(PageIssues);
        if (_cache.TryGetValue(PageIssues, out var page) && page is IssueListViewModel list)
            list.ShowInvertedOnly();
    }

    public void Back()
    {
        if (_history.Count == 0)
        {
            Navigate(PageIssues);
            return;
        }
        var key = _history.Pop();
        CanGoBack = _history.Count > 0;
        OpenPage(key, pushHistory: false);
    }

    /// <summary>数据变更（新建/推进/导入）后强制重建当前页，让统计立刻刷新。</summary>
    public void RefreshCurrentPage()
    {
        if (CurrentPage is IssueDetailViewModel)
        {
            Back();
            return;
        }
        _cache.Remove(_currentKey);
        OpenPage(_currentKey, pushHistory: false);
        OnPropertiesChanged(nameof(DataAsOf));
    }

    /// <summary>
    /// 壳层数字刷新：只在数据库写入后调用，不重建页面。
    /// 台账页标题里的"36 条 · 倒挂 5 条"也会跟着更新。
    /// </summary>
    public void NotifyDataChanged()
    {
        var issues = _app.Issues.All(_app.ProjectsContext.CurrentId);
        _issueTotal = issues.Count;
        _invertedCount = issues.Count(i => i.IsInverted);
        _photoCount = issues.Sum(i => i.PhotoCount);
        _machineCount = issues.Select(i => i.MachineId).Distinct().Count();
        _subprojectCount = issues.Where(i => i.SubprojectId != null)
            .Select(i => i.SubprojectId).Distinct().Count();

        DataAsOf = $"数据截至 {DateTime.Now:MM-dd HH:mm}";
        OnPropertiesChanged(nameof(IssueTotal), nameof(InvertedCount), nameof(PhotoCount),
            nameof(MachineCount), nameof(SubprojectCount), nameof(InvertedBadge),
            nameof(HasInverted), nameof(ProjectSubtitle), nameof(DataAsOf));

        var badge = NavItems.FirstOrDefault(i => i.Key == PageIssues);
        if (badge != null) badge.Badge = _issueTotal;

        // 台账缓存里是旧的 Issue 快照（状态、照片数、阶段文字都会过期）。
        // 写操作后必须重读库，同时保留用户当前的搜索词与筛选条件。
        if (_cache.TryGetValue(PageIssues, out var cachedList) && cachedList is IssueListViewModel list)
            list.Reload();

        // 统计类页面一次性读库，缓存直接作废，下次进入时按新数据重建。
        _cache.Remove(PageOverview);
        _cache.Remove(PageDashboard);
        _cache.Remove(PageReport);

        // 详情页也挂在"问题台账"这个入口下，但它的标题是"问题详情"。
        // 保存阶段后 Reload 会走到这里，不能把详情页标题改成台账标题。
        if (_currentKey == PageIssues && CurrentPage is IssueListViewModel)
        {
            var (title, subtitle) = Describe(PageIssues);
            Title = title;
            Subtitle = subtitle;
        }
    }

    /// <summary>
    /// 顶栏手机图标：先确认同步服务真的在跑，再打开扫码配对弹窗。
    /// 服务没起来时二维码一定是扫不通的，这里直接说清原因，不让用户对着一张废码反复试。
    /// 用户主动点了手机图标 → 记为当天已提醒（"每日首启"气泡今天不再弹）。
    /// </summary>
    private void ShowPairQr()
    {
        var prefs = UiPrefsStore.Current;
        prefs.PairReminderDate = DateTime.Today.ToString("yyyy-MM-dd");
        UiPrefsStore.Save();

        var server = _app.SyncServer;
        if (server is not { IsRunning: true })
        {
            _app.Dialogs.Alert("配对服务未运行",
                $"{server?.StatusText ?? "同步服务未装配"}\n\n请检查端口 {SyncServer.Port} 是否被占用，或重新启动司南。");
            return;
        }

        _app.Dialogs.ShowPairQr();
    }

    /// <summary>
    /// 打开"切换总项目"弹窗。用户选已有项目→就地切换；选"新建"→再开新建窗。
    /// 当前项目写在 App.ProjectsContext，切换后所有页面统一重建。
    /// </summary>
    public void OpenProjectSwitch()
    {
        var request = new ProjectSwitchRequest
        {
            Projects = _app.Projects.ListSummaries(_app.ProjectsContext.CurrentId),
            CurrentProjectId = _app.ProjectsContext.CurrentId ?? ""
        };
        var result = _app.Dialogs.PickProject(request);
        if (result == null) return;

        if (result.CreateNew)
        {
            CreateProject();
            return;
        }
        ApplyProjectSwitch(result.SelectedProjectId);
    }

    /// <summary>新建总项目：项目号 + 名称 + 客户；创建后立即切入新项目。</summary>
    private void CreateProject()
    {
        var user = _app.Session.User;
        if (user == null) return;

        // 带上已有项目号：弹窗里就地拦截重复/格式错误，不用等建库时才报错。
        var existing = _app.Projects.ListProjects();
        var result = _app.Dialogs.CreateProject(new ProjectCreateRequest
        {
            SuggestedCode = ProjectCreateDialogViewModel.NextCode(existing.Select(p => p.Code)),
            ExistingCodes = existing.Select(p => p.Code).ToList()
        });
        if (result == null) return;

        try
        {
            var project = _app.Projects.CreateProject(result.Code, result.Name, result.Customer, user);
            ApplyProjectSwitch(project.Id);
        }
        catch (Exception ex)
        {
            _app.Dialogs.Alert("新建总项目失败", ex.Message);
        }
    }

    /// <summary>
    /// 切换后必须清缓存并重建页面：总览/台账/报表都按旧 ProjectId 取了快照，
    /// 不清会显示上一个项目的数字。切换回到总览页，避免停在旧项目的分项目详情里。
    /// </summary>
    private void ApplyProjectSwitch(string projectId)
    {
        if (!_app.ProjectsContext.Switch(projectId)) return;

        ProjectCode = _app.ProjectsContext.Current?.Code ?? ProjectCode;
        _cache.Clear();
        _history.Clear();
        CanGoBack = false;
        _currentKey = "";
        OpenPage(PageOverview, pushHistory: false);
        NotifyDataChanged();
        OnPropertiesChanged(nameof(ProjectCode), nameof(ProjectSubtitle),
            nameof(IsOverview), nameof(CanGoBack));
    }

    private void OpenPage(string pageKey, bool pushHistory)
    {
        if (pushHistory)
        {
            _history.Push(_currentKey);
            CanGoBack = true;
        }

        if (!_cache.TryGetValue(pageKey, out var page))
        {
            page = CreatePage(pageKey);
            _cache[pageKey] = page;
        }

        _currentKey = pageKey;
        CurrentPage = page;
        SetActive(pageKey);

        var (title, subtitle) = Describe(pageKey);
        Title = title;
        Subtitle = subtitle;
        DataAsOf = $"数据截至 {DateTime.Now:MM-dd HH:mm}";
        OnPropertiesChanged(nameof(IsOverview), nameof(CanGoBack));
    }

    private object CreatePage(string key) => key switch
    {
        PageOverview => new OverviewViewModel(_app, this),
        PageIssues => new IssueListViewModel(_app, this),
        PageMachines => new MachinesViewModel(_app, this),
        PageExchange => new ExchangeViewModel(_app, this),
        PageReport => new ReportViewModel(_app, this),
        PageSettings => new SettingsViewModel(_app, this),
        _ => new DashboardViewModel(_app, this)
    };

    private (string Title, string Subtitle) Describe(string key) => key switch
    {
        PageOverview => ("总项目总览", $"{ProjectCode} · Program Overview"),
        PageDashboard => ("工作台总览", $"{ProjectCode} · {SubprojectCount} 个分项目"),
        PageIssues => ("问题台账", $"{ProjectCode} · {IssueTotal} 条 · 倒挂 {InvertedCount} 条"),
        PageMachines => ("设备清单", $"{ProjectCode} · {MachineCount} 台设备 · 按分项目归组"),
        PageExchange => ("数据交换", "导入 / 导出 · 原表双向通道"),
        PageReport => ("统计报表", $"Analytics · 截至 {AppTime.Today:MM-dd}"),
        PageSettings => ("系统设置", $"{ProjectCode} · 本机数据与账号"),
        _ => ("工作台总览", ProjectSubtitle)
    };

    private void SetActive(string? key)
    {
        foreach (var item in NavItems)
            item.IsActive = item.Key == key;
    }

    private void ToggleTheme()
    {
        ThemeManager.Toggle();
        OnPropertiesChanged(nameof(IsDarkTheme), nameof(ThemeTip));
    }

    private static bool IsShellPage(string key) =>
        key is PageOverview or PageDashboard or PageIssues or PageExchange or PageReport or PageSettings;
}
