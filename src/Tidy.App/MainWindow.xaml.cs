using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using static Toolula.Tidy.App.Ui;

namespace Toolula.Tidy.App;

public partial class MainWindow : Window
{
    readonly MainVm vm;
    readonly Dictionary<Section, Button> rail = [];
    readonly Dictionary<Section, FrameworkElement> pages = [];

    public MainWindow(MainVm vm)
    {
        this.vm = vm;
        InitializeComponent();
        DataContext = vm;
        BuildRail();
        vm.PageChanged += ShowPage;
        Closed += (_, _) => vm.PageChanged -= ShowPage;
        Closing += OnClosing;
        ShowPage();
        PreviewKeyDown += OnKey;
    }

    /// <summary>真的关掉 (换语言重建、退出). 否则悬浮窗开着时, 关主窗口只是藏起来, 悬浮窗继续工作</summary>
    public bool ForceClose { get; set; }

    void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (ForceClose || !((App)Application.Current).FloatShown) return;
        e.Cancel = true;
        Hide();
    }

    void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control && vm.ToastUndo is { } id)
        {
            _ = vm.Undo(id);
            e.Handled = true;
        }
        if (e.Key == Key.R && Keyboard.Modifiers == ModifierKeys.Control)
        {
            _ = vm.ScanFull();
            e.Handled = true;
        }
    }

    // MARK: 左侧栏

    void BuildRail()
    {
        AddRail(Section.Clean, "", L("清理"), nameof(MainVm.RailCleanText), "rail-clean");
        AddRail(Section.Uninstall, "", L("卸载"), "Uninstall.RailText", "rail-uninstall");
        AddRail(Section.Startup, "", L("启动项"), "Startup.RailText", "rail-startup");
        AddRail(Section.Duplicates, "", L("重复项"), "Dups.RailText", "rail-duplicates");
        AddRail(Section.Space, "", L("空间"), nameof(MainVm.DiskFreeText), "rail-space");
        AddRail(Section.Memory, "", L("内存"), "Memory.RailText", "rail-memory");
    }

    void AddRail(Section section, string glyph, string title, string subPath, string automationId)
    {
        var icon = new TextBlock { Text = glyph, FontSize = 19, Height = 24 };
        icon.SetResourceReference(StyleProperty, "Tidy.Glyph");
        var name = new TextBlock { Text = title, FontSize = 11.5, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(2, 2, 2, 0) };
        var sub = new TextBlock { FontSize = 9.5, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Opacity = 0.8 };
        sub.SetBinding(TextBlock.TextProperty, new Binding(subPath));
        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(icon);
        stack.Children.Add(name);
        stack.Children.Add(sub);
        var border = new Border { Width = 72, Height = 62, CornerRadius = new CornerRadius(10), Child = stack, Background = Brushes.Transparent };
        var b = new Button { Content = border, Margin = new Thickness(0, 2, 0, 2), HorizontalAlignment = HorizontalAlignment.Center, ToolTip = title };
        b.SetResourceReference(StyleProperty, "Tidy.Plain");
        AutomationPropertiesHelper.Set(b, automationId, title);
        b.Click += (_, _) => vm.Page = section;
        b.MouseEnter += (_, _) => { if (vm.Page != section) border.SetResourceReference(Border.BackgroundProperty, "Tidy.Subtle"); };
        b.MouseLeave += (_, _) => { if (vm.Page != section) border.Background = Brushes.Transparent; };
        RailButtons.Children.Add(b);
        rail[section] = b;
    }

    void UpdateRail()
    {
        foreach (var (section, b) in rail)
        {
            var border = (Border)b.Content;
            bool on = vm.Page == section;
            if (on)
            {
                border.SetResourceReference(Border.BackgroundProperty, "Tidy.AccentSoft");
                b.SetResourceReference(ForegroundProperty, "Tidy.Accent");
            }
            else
            {
                border.Background = Brushes.Transparent;
                b.SetResourceReference(ForegroundProperty, "Tidy.Text2");
            }
            foreach (var t in ((StackPanel)border.Child).Children.OfType<TextBlock>())
                t.SetResourceReference(TextBlock.ForegroundProperty, on ? "Tidy.Accent" : "Tidy.Text2");
        }
    }

    // MARK: 页面

    void ShowPage()
    {
        if (!pages.TryGetValue(vm.Page, out var page))
        {
            page = vm.Page switch
            {
                Section.Clean => new CleanView(vm),
                Section.Uninstall => new UninstallView(vm),
                Section.Startup => new StartupView(vm),
                Section.Duplicates => new DuplicatesView(vm),
                Section.Space => new SpaceView(vm),
                Section.Memory => new MemoryView(vm),
                _ => new HomeView(vm),
            };
            pages[vm.Page] = page;
        }
        PageHost.Content = page;
        if (page is IPage p) p.OnShown();
        UpdateRail();
    }

    void Logo_Click(object sender, RoutedEventArgs e) => vm.Page = Section.Home;

    void Machine_Click(object sender, RoutedEventArgs e) => vm.Page = Section.Memory;

    void Toast_Click(object sender, MouseButtonEventArgs e) => vm.HideToast();

    void ToastDetails_Click(object sender, RoutedEventArgs e) => vm.ShowFailures();

    void ToastUndo_Click(object sender, RoutedEventArgs e)
    {
        if (vm.ToastUndo is { } id) _ = vm.Undo(id);
    }

    // MARK: 设置菜单

    void Settings_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = SettingsButton, Placement = System.Windows.Controls.Primitives.PlacementMode.Right };
        var direct = new MenuItem { Header = L("清理时直接删除（不经过回收站）"), IsCheckable = true, IsChecked = vm.Settings.DeleteDirectly };
        direct.Click += (_, _) => vm.SetDeleteDirectly(direct.IsChecked);
        menu.Items.Add(direct);
        menu.Items.Add(new MenuItem { Header = L("下载和大文件永远只移到回收站"), IsEnabled = false });
        menu.Items.Add(new Separator());

        var theme = new MenuItem { Header = L("外观") };
        foreach (var (code, label) in new[] { ("system", L("跟随系统")), ("light", L("白天模式")), ("dark", L("夜间模式")) })
        {
            var item = new MenuItem { Header = label, IsCheckable = true, IsChecked = vm.Settings.Theme == code };
            item.Click += (_, _) => { vm.Settings.Theme = code; vm.SaveSettings(); ThemeManager.Apply(code); };
            theme.Items.Add(item);
        }
        menu.Items.Add(theme);
        var app = (App)Application.Current;
        var floating = new MenuItem { Header = L("显示悬浮窗"), IsCheckable = true, IsChecked = app.FloatShown };
        floating.Click += (_, _) => app.SetFloat(floating.IsChecked);
        menu.Items.Add(floating);

        // 「语言」后面总带上英文 Language, 看不懂当前语言的人也能找到
        var lang = new MenuItem { Header = Loc.Language == "en" ? "Language" : L("语言") + " · Language" };
        var sys = new MenuItem { Header = L("跟随系统"), IsCheckable = true, IsChecked = vm.Settings.Language == Loc.System };
        sys.Click += (_, _) => ((App)Application.Current).ChangeLanguage(Loc.System);
        lang.Items.Add(sys);
        lang.Items.Add(new Separator());
        foreach (var (code, name) in Loc.Supported)
        {
            var item = new MenuItem { Header = name, IsCheckable = true, IsChecked = vm.Settings.Language == code };
            item.Click += (_, _) => ((App)Application.Current).ChangeLanguage(code);
            lang.Items.Add(item);
        }
        menu.Items.Add(lang);
        menu.Items.Add(new Separator());
        var about = new MenuItem { Header = L("关于 Toolula Trim") };
        about.Click += (_, _) => vm.Show($"Toolula Trim {typeof(MainWindow).Assembly.GetName().Version?.ToString(3)} · {Environment.OSVersion.VersionString}");
        menu.Items.Add(about);
        menu.IsOpen = true;
    }
}

/// <summary>页面显示出来时要做的事 (例如第一次进入时扫描)</summary>
public interface IPage
{
    void OnShown();
}

public static class AutomationPropertiesHelper
{
    public static void Set(DependencyObject o, string id, string name)
    {
        System.Windows.Automation.AutomationProperties.SetAutomationId(o, id);
        System.Windows.Automation.AutomationProperties.SetName(o, name);
    }
}
