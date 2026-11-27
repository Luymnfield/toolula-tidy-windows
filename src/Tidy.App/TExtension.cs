using System.Windows.Markup;

namespace Toolula.Tidy.App;

/// <summary>XAML 里的界面文字: Text="{local:T 清理所选}". 换语言时整个窗口重建, 文字跟着变</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class TExtension : MarkupExtension
{
    public TExtension() { }
    public TExtension(string key) { Key = key; }

    [ConstructorArgument("key")]
    public string Key { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider) => Loc.T(Key);
}
