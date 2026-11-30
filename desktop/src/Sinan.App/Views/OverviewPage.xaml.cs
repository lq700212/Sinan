using System;
using System.Windows.Controls;
using System.Windows.Input;
using Kaleidoscope.UI.Views;
using Sinan.App.ViewModels;

namespace Sinan.App.Views;

/// <summary>
/// 项目总览页。业务绑定在 <see cref="OverviewViewModel"/>；
/// code-behind 只做"问题分布"环形图的三处 glue：
/// ① 悬停扇区 → 中心数字切成该分项目的数值与名称，离开还原总数；
/// ② 图例行 MouseEnter → 驱动扇区浮起（与鼠标悬停同一状态）；
/// ③ 图例行 MouseLeave → 取消联动。
/// </summary>
public partial class OverviewPage : UserControl
{
    public OverviewPage() => InitializeComponent();

    private void OnDistributionHoverChanged(object? sender, int? sourceIndex)
    {
        var vm = DataContext as OverviewViewModel;
        if (vm == null) return;

        if (sourceIndex is not int index || index < 0 || index >= vm.Distribution.Count)
        {
            DistributionCenterValue.Text = vm.IssueCount.ToString();
            DistributionCenterLabel.Text = "条问题";
            return;
        }

        var row = vm.Distribution[index];
        DistributionCenterValue.Text = row.Value.ToString();
        DistributionCenterLabel.Text = row.Label;
    }

    private void OnLegendRowEnter(object sender, MouseEventArgs e)
    {
        if (sender is Grid { Tag: DistributionRow row }) DistributionChart.SetHoverAt(row.SourceIndex);
    }

    private void OnLegendRowLeave(object sender, MouseEventArgs e) =>
        DistributionChart.ClearHover();
}
