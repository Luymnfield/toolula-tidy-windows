using System.Windows;
using System.Windows.Controls;
using static Toolula.Tidy.App.Ui;

namespace Toolula.Tidy.App;

public partial class UninstallView : UserControl, IPage
{
    readonly MainVm vm;
    bool filling;

    public UninstallView(MainVm vm)
    {
        this.vm = vm;
        InitializeComponent();
        DataContext = vm;
        filling = true;
        SortCombo.Items.Add(L("按名称"));
        SortCombo.Items.Add(L("按大小"));
        SortCombo.Items.Add(L("按安装日期"));
        SortCombo.SelectedIndex = (int)vm.Uninstall.Sort;
        filling = false;
    }

    public void OnShown() => vm.Uninstall.LoadIfNeeded();

    void Sort_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!filling && SortCombo.SelectedIndex >= 0) vm.Uninstall.Sort = (AppSort)SortCombo.SelectedIndex;
    }

    void Reload_Click(object sender, RoutedEventArgs e) => _ = vm.Uninstall.Load();

    void App_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is InstalledApp a) vm.Uninstall.Selected = a;
    }

    void Uninstall_Click(object sender, RoutedEventArgs e) => _ = vm.Uninstall.UninstallSelected();

    void CancelWait_Click(object sender, RoutedEventArgs e) => vm.Uninstall.CancelWait();

    void OpenLocation_Click(object sender, RoutedEventArgs e)
    {
        if (vm.Uninstall.Selected?.InstallLocation is { } p) ShellUtil.Open(p);
    }

    void RevealLeftover_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is CleanItem item) ShellUtil.Reveal(item.RevealPath);
    }

    void AppsSettings_Click(object sender, RoutedEventArgs e) => ShellUtil.Open("ms-settings:appsfeatures");
}
