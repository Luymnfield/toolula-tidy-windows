using System.Windows;
using System.Windows.Controls;
using static Toolula.Tidy.App.Ui;

namespace Toolula.Tidy.App;

public partial class DuplicatesView : UserControl, IPage
{
    readonly MainVm vm;
    static readonly int[] SizeOptions = [1, 10, 100];

    public DuplicatesView(MainVm vm)
    {
        this.vm = vm;
        InitializeComponent();
        DataContext = vm;
        Header.Glyph = "";
        Header.Title = L("重复文件");
        Header.Desc = L("内容完全一样的文件。每组留下一份，其余移到回收站。");
        var right = new StackPanel();
        var big = Build.Bound(nameof(DuplicatesVm.WastedText), 30, null, FontWeights.Bold);
        big.HorizontalAlignment = HorizontalAlignment.Right;
        right.Children.Add(big);
        var sub = Build.Bound(nameof(DuplicatesVm.GroupsText), 12, "Tidy.Text2");
        sub.HorizontalAlignment = HorizontalAlignment.Right;
        right.Children.Add(sub);
        Header.Right = right;

        var bar = new DockPanel();
        var scan = new Button { Margin = new Thickness(10, 0, 0, 0) };
        scan.SetResourceReference(StyleProperty, "Tidy.Button");
        scan.SetBinding(ContentProperty, new System.Windows.Data.Binding(nameof(DuplicatesVm.ScanText)));
        scan.Click += (_, _) => _ = vm.Dups.Scan();
        DockPanel.SetDock(scan, Dock.Right);
        var combo = new ComboBox { Width = 100, Margin = new Thickness(10, 0, 0, 0) };
        foreach (var mb in SizeOptions) combo.Items.Add(L("大于 %@ MB", mb));
        combo.SelectedIndex = Math.Max(0, Array.IndexOf(SizeOptions, vm.Dups.MinSizeMB));
        combo.SelectionChanged += (_, _) => { if (combo.SelectedIndex >= 0) vm.Dups.MinSizeMB = SizeOptions[combo.SelectedIndex]; };
        DockPanel.SetDock(combo, Dock.Right);
        bar.Children.Add(scan);
        bar.Children.Add(combo);
        bar.Children.Add(Build.Text(L("只找个人文件夹和其他硬盘上你自己的文件（不含 AppData、系统和程序文件夹、隐藏文件夹）。每组默认留下最早的那份，开发项目里的文件默认不勾选。"), 13, "Tidy.Text2", wrap: true));
        Header.Bar = bar;
    }

    public void OnShown() { }

    void Scan_Click(object sender, RoutedEventArgs e) => _ = vm.Dups.Scan();

    void KeepOne_Click(object sender, RoutedEventArgs e) => vm.Dups.SelectAllButOne();

    void None_Click(object sender, RoutedEventArgs e) => vm.Dups.SelectNone();

    void Clean_Click(object sender, RoutedEventArgs e) => _ = vm.Dups.Clean();

    void Reveal_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is DupFile f) ShellUtil.Reveal(f.Path);
    }
}
