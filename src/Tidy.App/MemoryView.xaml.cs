using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using static Toolula.Tidy.App.Ui;

namespace Toolula.Tidy.App;

public partial class MemoryView : UserControl, IPage
{
    readonly MainVm vm;

    public MemoryView(MainVm vm)
    {
        this.vm = vm;
        InitializeComponent();
        DataContext = vm;
        Header.Glyph = "";
        Header.Title = L("内存");
        var desc = Build.Bound(nameof(MemoryVm.PressureDesc), 13, "Tidy.Text2");
        desc.TextWrapping = TextWrapping.Wrap;
        Header.Desc = "";
        Header.Bar = desc;
        var right = new StackPanel();
        var big = Build.Bound(nameof(MemoryVm.PressureTitle), 30, null, FontWeights.Bold);
        big.HorizontalAlignment = HorizontalAlignment.Right;
        right.Children.Add(big);
        var sub = Build.Text(L("内存压力"), 12, "Tidy.Text2");
        sub.HorizontalAlignment = HorizontalAlignment.Right;
        right.Children.Add(sub);
        Header.Right = right;
        vm.Memory.PropertyChanged += OnMemChanged;
        Unloaded += (_, _) => vm.Memory.PropertyChanged -= OnMemChanged;
        Loaded += (_, _) => { vm.Memory.PropertyChanged -= OnMemChanged; vm.Memory.PropertyChanged += OnMemChanged; DrawSpark(); };
    }

    public void OnShown()
    {
        _ = vm.Memory.RefreshGroups();
        UpdateFloatButton();
    }

    void UpdateFloatButton() =>
        FloatButton.Content = ((App)Application.Current).FloatShown ? L("隐藏悬浮窗") : L("显示悬浮窗");

    async void Free_Click(object sender, RoutedEventArgs e)
    {
        FreeButton.IsEnabled = false;
        try
        {
            // 悬浮窗开着就经过它, 让环也播放动画
            var r = ((App)Application.Current).Float is { } f ? await f.Free() : await vm.FreeMemory();
            if (r != null) vm.Show(MainVm.FreedText(r));
        }
        finally
        {
            FreeButton.IsEnabled = true;
            _ = vm.Memory.RefreshGroups();
        }
    }

    void Float_Click(object sender, RoutedEventArgs e)
    {
        var app = (App)Application.Current;
        app.SetFloat(!app.FloatShown);
        UpdateFloatButton();
    }

    void OnMemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is "" or null) DrawSpark();
    }

    /// <summary>最近 2 分钟的内存使用率折线</summary>
    void DrawSpark()
    {
        Spark.Children.Clear();
        double w = SparkHost.ActualWidth, h = SparkHost.ActualHeight;
        var data = vm.Memory.LoadHistory;
        if (w < 10 || data.Count < 2) return;
        var line = new Polyline { StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round };
        line.SetResourceReference(Shape.StrokeProperty, "Tidy.Accent");
        for (int i = 0; i < data.Count; i++)
        {
            double x = w * i / 59.0;
            double y = h - 6 - (h - 12) * Math.Clamp(data[i] / 100.0, 0, 1);
            line.Points.Add(new Point(x, y));
        }
        Spark.Children.Add(line);
    }

    void Refresh_Click(object sender, RoutedEventArgs e) => _ = vm.Memory.RefreshGroups();

    void Quit_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is ProcessGroup g) _ = vm.Memory.Quit(g, false);
    }

    void Force_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is ProcessGroup g) _ = vm.Memory.Quit(g, true);
    }
}
