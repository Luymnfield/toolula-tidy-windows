using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using static Toolula.Tidy.App.Ui;

namespace Toolula.Tidy.App;

public partial class StartupView : UserControl, IPage
{
    readonly MainVm vm;

    public StartupView(MainVm vm)
    {
        this.vm = vm;
        InitializeComponent();
        DataContext = vm;
        Header.Glyph = "";
        Header.Title = L("启动项");
        Header.Desc = L("登录时自动运行的程序。关掉不用的，登录更快，也更省内存。");
        var right = new StackPanel();
        var big = Build.Bound(nameof(StartupVm.CountText), 30, null, FontWeights.Bold);
        big.HorizontalAlignment = HorizontalAlignment.Right;
        right.Children.Add(big);
        var sub = Build.Text(L("个开启中"), 12, "Tidy.Text2");
        sub.HorizontalAlignment = HorizontalAlignment.Right;
        right.Children.Add(sub);
        Header.Right = right;

        var bar = new DockPanel();
        var refresh = new Button { Content = L("刷新"), Margin = new Thickness(10, 0, 0, 0) };
        refresh.SetResourceReference(StyleProperty, "Tidy.Button");
        refresh.Click += (_, _) => _ = vm.Startup.Load();
        DockPanel.SetDock(refresh, Dock.Right);
        var tm = new Button { Content = L("打开任务管理器…"), Margin = new Thickness(10, 0, 0, 0) };
        tm.SetResourceReference(StyleProperty, "Tidy.Button");
        tm.Click += (_, _) => Startup.OpenTaskManagerStartup();
        DockPanel.SetDock(tm, Dock.Right);
        bar.Children.Add(refresh);
        bar.Children.Add(tm);
        bar.Children.Add(Build.Text(L("关掉只是不再自动运行，不删除任何东西，随时可以再打开。"), 13, "Tidy.Text2", wrap: true));
        Header.Bar = bar;
    }

    public void OnShown() => vm.Startup.LoadIfNeeded();

    void Remove_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is StartupEntry entry) _ = vm.Startup.Remove(entry);
    }

    void Reveal_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is StartupEntry entry) ShellUtil.Reveal(entry.FilePath ?? entry.Program);
    }
}
