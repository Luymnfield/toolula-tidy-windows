using System.Windows;
using System.Windows.Controls;

namespace Toolula.Tidy.App;

/// <summary>工具页面顶部: 图标 + 标题 + 说明, 右边一个大数字, 下面一行提示和按钮</summary>
public partial class PageHeader : UserControl
{
    public PageHeader() => InitializeComponent();

    public string Glyph { get => GlyphText.Text; set => GlyphText.Text = value; }
    public string Title { get => TitleText.Text; set => TitleText.Text = value; }
    public string Desc { get => DescText.Text; set => DescText.Text = value; }
    public object? Right { get => RightHost.Content; set => RightHost.Content = value; }
    public object? Bar { get => BarHost.Content; set => BarHost.Content = value; }
}
