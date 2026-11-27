using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static Toolula.Tidy.App.Ui;

namespace Toolula.Tidy.App;

/// <summary>空间地图: 方块越大占的空间越多, 点文件夹进去看</summary>
public partial class SpaceView : UserControl, IPage
{
    readonly MainVm vm;
    readonly SpaceVm space;
    readonly StackPanel crumbs = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    readonly ComboBox roots = new() { Width = 170, Margin = new Thickness(10, 0, 0, 0) };
    List<(string Name, string Path)> rootList = [];

    static readonly Color[] Palette =
    [
        Color.FromRgb(0x3B, 0xB5, 0x7A), Color.FromRgb(0x3E, 0x8E, 0xF0), Color.FromRgb(0x8E, 0x63, 0xE8), Color.FromRgb(0xEE, 0x8A, 0x2F),
        Color.FromRgb(0xE5, 0x5B, 0x8F), Color.FromRgb(0x26, 0xAD, 0xB8), Color.FromRgb(0x5A, 0x67, 0xD8), Color.FromRgb(0xD4, 0xA0, 0x17),
        Color.FromRgb(0x4C, 0xC3, 0x9A), Color.FromRgb(0x2B, 0xA6, 0xDE),
    ];

    public SpaceView(MainVm vm)
    {
        this.vm = vm;
        space = vm.Space;
        InitializeComponent();
        DataContext = vm;
        Header.Glyph = "";
        Header.Title = L("空间地图");
        Header.Desc = L("方块越大，占的空间越多。点文件夹进去看，右键可以在资源管理器中显示。");
        var right = new StackPanel();
        var big = Build.Bound(nameof(SpaceVm.TotalText), 30, null, FontWeights.Bold);
        big.HorizontalAlignment = HorizontalAlignment.Right;
        right.Children.Add(big);
        var sub = Build.Bound(nameof(SpaceVm.FreeText), 12, "Tidy.Text2");
        sub.HorizontalAlignment = HorizontalAlignment.Right;
        right.Children.Add(sub);
        Header.Right = right;

        var bar = new DockPanel();
        var refresh = new Button { Content = L("重新计算"), Margin = new Thickness(10, 0, 0, 0) };
        refresh.SetResourceReference(StyleProperty, "Tidy.Button");
        refresh.Click += (_, _) => space.Refresh();
        DockPanel.SetDock(refresh, Dock.Right);
        DockPanel.SetDock(roots, Dock.Right);
        rootList = space.Roots();
        foreach (var (name, _) in rootList) roots.Items.Add(name);
        roots.SelectedIndex = 0;
        roots.SelectionChanged += (_, _) => { if (!syncing && roots.SelectedIndex >= 0) space.SetRoot(rootList[roots.SelectedIndex].Path); };
        bar.Children.Add(refresh);
        bar.Children.Add(roots);
        bar.Children.Add(crumbs);
        Header.Bar = bar;

        space.PropertyChanged += OnSpaceChanged;
        space.Trail.CollectionChanged += (_, _) => BuildCrumbs();
        Unloaded += (_, _) => space.PropertyChanged -= OnSpaceChanged;
        Loaded += (_, _) => { space.PropertyChanged -= OnSpaceChanged; space.PropertyChanged += OnSpaceChanged; Redraw(); BuildCrumbs(); };
    }

    public void OnShown()
    {
        space.Start();
        SyncRootBox();
        Redraw();
    }

    bool syncing;

    /// <summary>从别处 (主页的硬盘) 打开时, 下拉框跟着显示现在的起点, 不重新计算</summary>
    void SyncRootBox()
    {
        if (space.Trail.Count == 0) return;
        int i = rootList.FindIndex(r => Fs.SamePath(r.Path, space.Trail[0]));
        if (i < 0 || i == roots.SelectedIndex) return;
        syncing = true;
        roots.SelectedIndex = i;
        syncing = false;
    }

    void OnSpaceChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SpaceVm.Nodes) or "") { Redraw(); BuildList(); }
    }

    void Map_SizeChanged(object sender, SizeChangedEventArgs e) => Redraw();

    /// <summary>个人文件夹 › 文档 › …</summary>
    void BuildCrumbs()
    {
        crumbs.Children.Clear();
        for (int i = 0; i < space.Trail.Count; i++)
        {
            if (i > 0) crumbs.Children.Add(Build.Glyph("", 9, "Tidy.Text3"));
            int index = i;
            bool last = i == space.Trail.Count - 1;
            var b = new Button { Content = space.NameOf(space.Trail[i]), IsEnabled = !last, Padding = new Thickness(6, 2, 6, 2) };
            b.SetResourceReference(StyleProperty, "Tidy.SubtleButton");
            if (last) { b.FontWeight = FontWeights.SemiBold; b.SetResourceReference(ForegroundProperty, "Tidy.Text"); }
            b.Click += (_, _) => space.Back(index);
            crumbs.Children.Add(b);
        }
    }

    void Redraw()
    {
        MapCanvas.Children.Clear();
        double w = MapHost.ActualWidth, h = MapHost.ActualHeight;
        if (w < 10 || h < 10) return;
        var shown = DiskMap.ForMap(space.Nodes);
        var rects = DiskMap.Layout(shown.Select(n => (double)n.Size).ToList(), new RectD(0, 0, w, h));
        long total = Math.Max(1, space.Nodes.Sum(n => n.Size));
        for (int i = 0; i < shown.Count; i++)
        {
            var n = shown[i];
            var r = rects[i];
            if (r.W < 2 || r.H < 2) continue;
            var color = n.Others > 0 ? Color.FromRgb(0x9A, 0xA1, 0xA9) : !n.IsDir ? Color.FromRgb(0x7D, 0x85, 0x8F) : Palette[i % Palette.Length];
            var tile = new Border
            {
                Width = Math.Max(0, r.W - 3), Height = Math.Max(0, r.H - 3), CornerRadius = new CornerRadius(6),
                Background = new SolidColorBrush(Color.FromArgb(0xC8, color.R, color.G, color.B)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x30, 255, 255, 255)), BorderThickness = new Thickness(1),
                Cursor = n.IsDir && n.Others == 0 ? Cursors.Hand : Cursors.Arrow,
                ToolTip = $"{n.Name} · {n.SizeText} · {(double)n.Size / total:P1}",
            };
            AutomationPropertiesHelper.Set(tile, "map-tile-" + n.Name, n.Name);
            if (r.W > 60 && r.H > 32)
            {
                var stack = new StackPanel { Margin = new Thickness(7, 5, 5, 5) };
                stack.Children.Add(new TextBlock { Text = n.Name, Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis });
                if (r.H > 48) stack.Children.Add(new TextBlock { Text = n.SizeText, Foreground = Brushes.White, FontSize = 11, Opacity = 0.9 });
                tile.Child = stack;
            }
            tile.MouseEnter += (_, _) => tile.Opacity = 0.85;
            tile.MouseLeave += (_, _) => tile.Opacity = 1;
            tile.MouseLeftButtonUp += (_, _) => space.Open(n);
            tile.ContextMenu = Menu(n);
            Canvas.SetLeft(tile, r.X);
            Canvas.SetTop(tile, r.Y);
            MapCanvas.Children.Add(tile);
        }
    }

    void BuildList()
    {
        ListPanel.Children.Clear();
        long total = Math.Max(1, space.Nodes.Sum(n => n.Size));
        foreach (var n in space.Nodes.Take(200))
        {
            var row = new DockPanel { Margin = new Thickness(6, 4, 6, 4) };
            var icon = new Image { Width = 20, Height = 20, Source = IconCache.Get(n.Path), Margin = new Thickness(0, 0, 8, 0) };
            DockPanel.SetDock(icon, Dock.Left);
            row.Children.Add(icon);
            var size = Build.Text(n.SizeText, 12, "Tidy.Text2");
            DockPanel.SetDock(size, Dock.Right);
            row.Children.Add(size);
            var texts = new StackPanel();
            texts.Children.Add(Build.Text(n.Name, 12.5));
            var barTrack = new Border { Height = 3, CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 3, 6, 0), HorizontalAlignment = HorizontalAlignment.Left };
            barTrack.SetResourceReference(Border.BackgroundProperty, "Tidy.Accent");
            barTrack.Width = Math.Max(2, 180.0 * n.Size / total);
            texts.Children.Add(barTrack);
            row.Children.Add(texts);
            var b = new Button { Content = row, ContextMenu = Menu(n), Cursor = n.IsDir ? Cursors.Hand : Cursors.Arrow };
            b.SetResourceReference(StyleProperty, "Tidy.Plain");
            AutomationPropertiesHelper.Set(b, "map-row-" + n.Name, n.Name);
            b.Click += (_, _) => space.Open(n);
            ListPanel.Children.Add(b);
        }
    }

    ContextMenu? Menu(MapNode n)
    {
        if (n.Others > 0) return null;
        var m = new ContextMenu();
        if (n.IsDir)
        {
            var open = new MenuItem { Header = L("打开") };
            open.Click += (_, _) => space.Open(n);
            m.Items.Add(open);
        }
        var reveal = new MenuItem { Header = L("在资源管理器中显示") };
        reveal.Click += (_, _) => ShellUtil.Reveal(n.Path);
        m.Items.Add(reveal);
        if (space.CanTrash(n))
        {
            m.Items.Add(new Separator());
            var trash = new MenuItem { Header = L("移到回收站…") };
            trash.Click += (_, _) => _ = space.Trash(n);
            m.Items.Add(trash);
        }
        return m;
    }
}
