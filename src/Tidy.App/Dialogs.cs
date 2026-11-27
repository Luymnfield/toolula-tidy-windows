using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static Toolula.Tidy.App.Ui;

namespace Toolula.Tidy.App;

/// <summary>确认框和「没能处理的项目」窗口 (用代码搭, 跟着主题变色)</summary>
public static class Dialogs
{
    /// <summary>冒烟测试时不弹窗, 直接用这个答案</summary>
    public static bool? AutoAnswer { get; set; }

    public static bool Confirm(string title, string message, string primary, bool destructive)
    {
        if (AutoAnswer is { } a) return a;
        var w = MakeWindow(title, 460);
        var panel = new StackPanel { Margin = new Thickness(24, 22, 24, 18) };
        panel.Children.Add(new TextBlock { Text = title, FontSize = 18, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(new TextBlock { Text = message, Margin = new Thickness(0, 10, 0, 20), TextWrapping = TextWrapping.Wrap, Foreground = ThemeManager.Brush("Tidy.Text2"), LineHeight = 20 });
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { Content = L("取消"), IsCancel = true, MinWidth = 90, Margin = new Thickness(0, 0, 10, 0) };
        cancel.SetResourceReference(FrameworkElement.StyleProperty, "Tidy.Button");
        var ok = new Button { Content = primary, IsDefault = !destructive, MinWidth = 110 };
        ok.SetResourceReference(FrameworkElement.StyleProperty, destructive ? "Tidy.DangerButton" : "Tidy.Primary");
        bool result = false;
        ok.Click += (_, _) => { result = true; w.Close(); };
        cancel.Click += (_, _) => w.Close();
        buttons.Children.Add(cancel);
        buttons.Children.Add(ok);
        panel.Children.Add(buttons);
        w.Content = panel;
        w.ShowDialog();
        return result;
    }

    public static void Failures(List<Failure> failures)
    {
        if (AutoAnswer != null || failures.Count == 0) return;
        var w = MakeWindow(L("没能处理的项目"), 640);
        w.Height = 460;
        w.SizeToContent = SizeToContent.Manual;
        var grid = new Grid { Margin = new Thickness(22, 18, 22, 16) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var head = new StackPanel();
        head.Children.Add(new TextBlock { Text = L("没能处理的项目（%@）", failures.Count), FontSize = 18, FontWeight = FontWeights.SemiBold });
        head.Children.Add(new TextBlock { Text = L("这些项目原样留着，没有被删除。"), Foreground = ThemeManager.Brush("Tidy.Text2"), Margin = new Thickness(0, 4, 0, 12) });
        grid.Children.Add(head);
        var list = new StackPanel();
        foreach (var f in failures)
        {
            var row = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            row.Children.Add(new TextBlock { Text = f.Name, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            row.Children.Add(new TextBlock { Text = f.Path, FontSize = 11.5, Foreground = ThemeManager.Brush("Tidy.Text3"), TextTrimming = TextTrimming.CharacterEllipsis });
            row.Children.Add(new TextBlock { Text = f.Reason, FontSize = 12.5, Foreground = ThemeManager.Brush("Tidy.Warn"), TextWrapping = TextWrapping.Wrap });
            list.Children.Add(row);
        }
        var scroll = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Grid.SetRow(scroll, 1);
        grid.Children.Add(scroll);
        var close = new Button { Content = L("好"), IsDefault = true, IsCancel = true, MinWidth = 90, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        close.SetResourceReference(FrameworkElement.StyleProperty, "Tidy.Primary");
        close.Click += (_, _) => w.Close();
        Grid.SetRow(close, 2);
        grid.Children.Add(close);
        w.Content = grid;
        w.ShowDialog();
    }

    static Window MakeWindow(string title, double width)
    {
        var w = new Window
        {
            Title = title,
            Width = width,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
        };
        if (Application.Current?.MainWindow is { IsLoaded: true } owner && owner != w) w.Owner = owner;
        w.SetResourceReference(Window.BackgroundProperty, "Tidy.Bg");
        w.SetResourceReference(Window.ForegroundProperty, "Tidy.Text");
        w.SetResourceReference(Window.FontFamilyProperty, "Tidy.Font");
        w.FontSize = 13;
        TextOptions.SetTextFormattingMode(w, TextFormattingMode.Display);
        return w;
    }
}
