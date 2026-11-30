using System;
using System.Collections.Generic;
using System.Linq;
using Sinan.App.Mvvm;
using Sinan.App.Services;

namespace Sinan.App.ViewModels;

/// <summary>
/// 设备清单（顶栏"31 台设备"胶囊进入的二级页）。
///
/// 【口径】设备 = 台账里出现过机台号的问题去重，与顶栏 <c>MachineCount</c>
/// （<c>issues.Select(i => i.MachineId).Distinct()</c>）完全一致；问题/倒挂/逾期/照片
/// 也从同一批 Issue 实时聚合，不另写一套统计，避免"顶栏 5 条倒挂、点进来 4 条"。
///
/// 【下钻】每行"查看问题"带机台号进入设备问题预览页（SubprojectPage），
/// 左侧设备清单直接选中该设备，右侧展示它的问题点，不用再手动找行。
///
/// 【为什么不做缓存】设备行是实时聚合结果，导入/新建后必须立刻反映；
/// ShellViewModel 每次进入本页都重建 VM。
/// </summary>
public sealed class MachinesViewModel : ObservableObject
{
    private readonly INavigationService _nav;

    public MachinesViewModel(App app, INavigationService nav)
    {
        _nav = nav;

        var issues = app.Issues.All(app.ProjectsContext.CurrentId);

        Rows = issues
            .GroupBy(i => i.MachineCode)
            .Select(g =>
            {
                var first = g.First();
                return new MachineRow
                {
                    Code = g.Key,
                    SubprojectCode = first.SubprojectCode,
                    IssueCount = g.Count(),
                    InvertedCount = g.Count(i => i.IsInverted),
                    OverdueCount = g.Count(i => i.IsOverdue),
                    PhotoCount = g.Sum(i => i.PhotoCount),
                    ClosedCount = g.Count(i => i.IsClosed)
                };
            })
            // 分项目优先、待确认垫底；同组内按机台号自然序（字符串序对定长编号即自然序）。
            .OrderBy(r => r.IsUnassigned)
            .ThenBy(r => r.SubprojectCode, StringComparer.Ordinal)
            .ThenBy(r => r.Code, StringComparer.Ordinal)
            .ToList();

        TotalIssues = issues.Count;
        InvertedCount = issues.Count(i => i.IsInverted);
        OverdueCount = issues.Count(i => i.IsOverdue);
        ProjectCode = app.ProjectsContext.Current?.Code ?? "P7391";

        OpenMachineCommand = new RelayCommand(p =>
        {
            if (p is not MachineRow row) return;
            // 待确认设备的 SubprojectCode 为 null：SubprojectPage 传 null 即"待确认"分组。
            _nav.NavigateToSubproject(row.SubprojectCode, row.Code);
        });

        GoIssuesCommand = new RelayCommand(() => _nav.Navigate(ShellViewModel.PageIssues));
    }

    public string ProjectCode { get; }
    public List<MachineRow> Rows { get; }

    public int MachineCount => Rows.Count;
    public int TotalIssues { get; }
    public int InvertedCount { get; }
    public int OverdueCount { get; }
    public bool IsEmpty => Rows.Count == 0;

    public string SummaryText =>
        $"{MachineCount} 台设备 · {TotalIssues} 条问题 · 按分项目归组，点右侧查看该设备问题点";

    public RelayCommand OpenMachineCommand { get; }
    public RelayCommand GoIssuesCommand { get; }
}

/// <summary>
/// 设备清单的一行（纯展示模型）：一台设备的汇总，字段全部来自 Issue 实时聚合。
/// </summary>
public sealed class MachineRow
{
    /// <summary>机台号（P7391106 这种）；同时作为下钻时定位设备的键。</summary>
    public string Code { get; init; } = "";

    /// <summary>所属分项目代码；待确认设备为 null。</summary>
    public string? SubprojectCode { get; init; }

    public int IssueCount { get; init; }
    public int InvertedCount { get; init; }
    public int OverdueCount { get; init; }
    public int PhotoCount { get; init; }
    public int ClosedCount { get; init; }

    public bool IsUnassigned => string.IsNullOrWhiteSpace(SubprojectCode);
    public bool HasInverted => InvertedCount > 0;
    public bool HasOverdue => OverdueCount > 0;

    /// <summary>分项目列的显示文本：待确认不能显示空白。</summary>
    public string SubprojectDisplay => IsUnassigned ? "待确认" : SubprojectCode!;

    /// <summary>倒挂/逾期列：0 显示破折号，避免一排 "0 条" 干扰视线。</summary>
    public string InvertedText => HasInverted ? $"{InvertedCount} 条" : "—";
    public string OverdueText => HasOverdue ? $"{OverdueCount} 条" : "—";

    /// <summary>设备状态：有倒挂 > 有逾期 > 全部闭环 > 进行中（与台账/总览的严重度顺序一致）。</summary>
    public string StatusText => HasInverted ? "有倒挂"
        : HasOverdue ? "有逾期"
        : ClosedCount == IssueCount ? "已闭环"
        : "进行中";

    /// <summary>状态徽标色（Chip 的 Tag）：ng=红 / warn=黄 / ok=绿 / info=青。</summary>
    public string StatusTag => HasInverted ? "ng"
        : HasOverdue ? "warn"
        : ClosedCount == IssueCount ? "ok"
        : "info";

    public string AccessibleName => $"{Code}，{SubprojectDisplay}，{IssueCount} 条问题";
}
