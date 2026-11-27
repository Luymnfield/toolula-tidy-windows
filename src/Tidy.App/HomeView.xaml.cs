using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using static Toolula.Tidy.App.Ui;

namespace Toolula.Tidy.App;

public partial class HomeView : UserControl
{
    readonly MainVm vm;

    public HomeView(MainVm vm)
    {
        this.vm = vm;
        InitializeComponent();
        DataContext = vm;
        foreach (var c in vm.CatList)
            Cards.Children.Add(Card(c.Glyph, c.Title, c.Desc, c, nameof(CategoryVm.CardText), nameof(CategoryVm.CardSub), () => vm.ShowCategory(c.Kind)));
        Cards.Children.Add(Card("", L("卸载程序"), L("运行它自带的卸载程序，再把留下的设置和数据一起清掉"), vm.Uninstall, nameof(UninstallVm.RailText), null, () => vm.Page = Section.Uninstall));
        Cards.Children.Add(Card("", L("启动项"), L("登录时自动运行的程序，关掉不用的"), vm.Startup, nameof(StartupVm.RailText), null, () => vm.Page = Section.Startup));
        Cards.Children.Add(Card("", L("重复文件"), L("内容完全一样的文件，每组留一份"), vm.Dups, nameof(DuplicatesVm.RailText), null, () => vm.Page = Section.Duplicates));
        Cards.Children.Add(Card("", L("空间地图"), L("看看空间都被谁占了，一层层点进去找"), vm, nameof(MainVm.DiskFreeText), null, () => vm.Page = Section.Space));
        foreach (var s in new[] { L("只清理你个人文件夹里的缓存和垃圾，不碰系统文件"), L("默认移到回收站，后悔了还能拿回来"),
                                  L("正在运行的程序和浏览器会自动跳过"), L("下载和大文件是你自己的文件，默认不勾选") })
        {
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var icon = Build.Glyph("", 13, "Tidy.Accent");
            icon.Margin = new Thickness(0, 1, 8, 0);
            icon.VerticalAlignment = VerticalAlignment.Top;
            DockPanel.SetDock(icon, Dock.Left);
            row.Children.Add(icon);
            row.Children.Add(Build.Text(s, 12.5, "Tidy.Text2", wrap: true));
            SafetyList.Children.Add(row);
        }
        BuildDisks();
        vm.PropertyChanged += OnVm;
        Unloaded += (_, _) => vm.PropertyChanged -= OnVm;
        Loaded += (_, _) => { vm.PropertyChanged -= OnVm; vm.PropertyChanged += OnVm; BuildDisks(); };
    }

    void OnVm(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainVm.Disks) or "" or null) BuildDisks();
    }

    /// <summary>电脑信息卡片里的硬盘: 每个盘一行, 点一下打开它的空间地图</summary>
    void BuildDisks()
    {
        DiskList.Children.Clear();
        foreach (var d in vm.Disks)
        {
            var stack = new StackPanel();
            var head = new DockPanel();
            var name = Build.Text(d.Name, 12);
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            var text = Build.Text(d.Text, 12, "Tidy.Text2");
            DockPanel.SetDock(text, Dock.Right);
            head.Children.Add(text);
            head.Children.Add(name);
            stack.Children.Add(head);
            var bar = new ProgressBar { Height = 6, Margin = new Thickness(0, 4, 0, 0), Maximum = 1, Value = d.UsedFraction, BorderThickness = new Thickness(0) };
            bar.SetResourceReference(ForegroundProperty, d.BarBrush);
            bar.SetResourceReference(BackgroundProperty, "Tidy.Track");
            stack.Children.Add(bar);
            var row = new Border { Child = stack, Padding = new Thickness(6, 3, 6, 5), Margin = new Thickness(-6, 0, -6, 3), CornerRadius = new CornerRadius(6), Background = System.Windows.Media.Brushes.Transparent };
            var b = new Button { Content = row, ToolTip = L("查看「%@」的空间地图", d.Name) };
            b.SetResourceReference(StyleProperty, "Tidy.Plain");
            AutomationPropertiesHelper.Set(b, "disk-" + d.Root, d.Name);
            var root = d.Root;
            b.Click += (_, e) => { e.Handled = true; vm.OpenSpace(root); };
            b.MouseEnter += (_, _) => row.SetResourceReference(Border.BackgroundProperty, "Tidy.Subtle");
            b.MouseLeave += (_, _) => row.Background = System.Windows.Media.Brushes.Transparent;
            DiskList.Children.Add(b);
        }
    }

    /// <summary>主页上的卡片: 图标 + 标题 + 说明 + 右边的大小 / 状态</summary>
    static Button Card(string glyph, string title, string desc, object source, string trailingPath, string? subPath, Action click)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var icon = Build.IconCircle(glyph, 42, 18);
        icon.VerticalAlignment = VerticalAlignment.Center;
        grid.Children.Add(icon);
        var texts = new StackPanel { Margin = new Thickness(14, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(Build.Text(title, 15, null, FontWeights.SemiBold));
        var d = Build.Text(desc, 12.5, "Tidy.Text2", wrap: true);
        d.MaxHeight = 52;
        texts.Children.Add(d);
        Grid.SetColumn(texts, 1);
        grid.Children.Add(texts);
        var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
        var main = Build.Text("", 14, null, FontWeights.SemiBold);
        main.HorizontalAlignment = HorizontalAlignment.Right;
        main.SetBinding(TextBlock.TextProperty, new Binding(trailingPath) { Source = source });
        right.Children.Add(main);
        if (subPath != null)
        {
            var sub = Build.Text("", 11.5, "Tidy.Text2");
            sub.HorizontalAlignment = HorizontalAlignment.Right;
            sub.SetBinding(TextBlock.TextProperty, new Binding(subPath) { Source = source });
            right.Children.Add(sub);
        }
        Grid.SetColumn(right, 2);
        grid.Children.Add(right);
        var border = new Border { Child = grid, Padding = new Thickness(16), Margin = new Thickness(8), MinHeight = 84 };
        border.SetResourceReference(StyleProperty, "Tidy.CardBox");
        var b = new Button { Content = border };
        b.SetResourceReference(StyleProperty, "Tidy.Plain");
        AutomationPropertiesHelper.Set(b, "card-" + title, title);
        b.Click += (_, _) => click();
        b.MouseEnter += (_, _) => border.SetResourceReference(Border.BackgroundProperty, "Tidy.CardHover");
        b.MouseLeave += (_, _) => border.SetResourceReference(Border.BackgroundProperty, "Tidy.Card");
        return b;
    }

    void Machine_Click(object sender, RoutedEventArgs e) => vm.Page = Section.Memory;

    void CleanAll_Click(object sender, RoutedEventArgs e) => _ = vm.RequestClean(Categories.All);

    void FullScan_Click(object sender, RoutedEventArgs e) => _ = vm.ScanFull();

    void UndoRow_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is HistoryRow r) _ = vm.Undo(r.Record.Id);
    }
}
