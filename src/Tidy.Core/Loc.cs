using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace Toolula.Tidy;

/// <summary>
/// 界面文字: 代码里写中文原文 L("清理所选"), 运行时按当前语言查翻译表 (Localization/translations.json).
/// 占位符和 Mac 版一样: %@ 按顺序, %1$@ 指定第几个.
/// </summary>
public static class Loc
{
    public static readonly (string Code, string Name)[] Supported =
    [
        ("zh-Hans", "简体中文"), ("zh-Hant", "繁體中文"), ("en", "English"), ("ja", "日本語"), ("ko", "한국어"),
        ("de", "Deutsch"), ("fr", "Français"), ("es", "Español"), ("pt", "Português"), ("ru", "Русский"),
    ];

    /// <summary>设置里「跟随系统」</summary>
    public const string System = "system";

    static readonly Dictionary<string, Dictionary<string, string>> Table = Load();

    public static string Language { get; private set; } = Resolve(System);

    /// <summary>当前语言对应的区域 (日期、数字格式)</summary>
    public static CultureInfo Culture { get; private set; } = CultureFor(Language);

    static Dictionary<string, Dictionary<string, string>> Load()
    {
        try
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Toolula.Tidy.translations.json");
            if (s == null) return [];
            return JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(s) ?? [];
        }
        catch (Exception) { return []; }
    }

    /// <summary>选择 → 实际使用的语言. 「跟随系统」时看 Windows 的显示语言</summary>
    public static string Resolve(string? choice)
    {
        if (choice != null && Supported.Any(l => l.Code == choice)) return choice;
        return FromCulture(CultureInfo.CurrentUICulture);
    }

    public static string FromCulture(CultureInfo c)
    {
        var name = c.Name;
        if (name.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
        {
            string[] trad = ["zh-TW", "zh-HK", "zh-MO", "zh-Hant"];
            return trad.Any(t => name.StartsWith(t, StringComparison.OrdinalIgnoreCase)) ? "zh-Hant" : "zh-Hans";
        }
        var two = c.TwoLetterISOLanguageName;
        return Supported.Any(l => l.Code == two) ? two : "en";
    }

    public static void SetLanguage(string? choice)
    {
        Language = Resolve(choice);
        Culture = CultureFor(Language);
    }

    static CultureInfo CultureFor(string lang)
    {
        var name = lang switch { "zh-Hans" => "zh-CN", "zh-Hant" => "zh-TW", "pt" => "pt-BR", _ => lang };
        try { return CultureInfo.GetCultureInfo(name); }
        catch (CultureNotFoundException) { return CultureInfo.InvariantCulture; }
    }

    /// <summary>翻译 + 填占位符</summary>
    public static string T(string key, params object?[] args)
    {
        var s = key;
        if (Language != "zh-Hans" && Table.TryGetValue(key, out var m) && m.TryGetValue(Language, out var v) && !string.IsNullOrEmpty(v))
            s = v;
        return args.Length == 0 ? s : Format(s, args);
    }

    /// <summary>%@ / %1$@ → 参数</summary>
    public static string Format(string s, object?[] args)
    {
        var sb = new StringBuilder(s.Length + 16);
        int next = 0;
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] != '%' || i + 1 >= s.Length) { sb.Append(s[i]); continue; }
            if (s[i + 1] == '@')
            {
                sb.Append(next < args.Length ? Convert.ToString(args[next], CultureInfo.CurrentCulture) : "");
                next++; i++;
                continue;
            }
            // %1$@
            int j = i + 1;
            while (j < s.Length && char.IsAsciiDigit(s[j])) j++;
            if (j > i + 1 && j + 1 < s.Length && s[j] == '$' && s[j + 1] == '@')
            {
                int n = int.Parse(s.AsSpan(i + 1, j - i - 1), CultureInfo.InvariantCulture) - 1;
                sb.Append(n >= 0 && n < args.Length ? Convert.ToString(args[n], CultureInfo.CurrentCulture) : "");
                i = j + 1;
                continue;
            }
            sb.Append(s[i]);
        }
        return sb.ToString();
    }
}

/// <summary>到处都要用的简写</summary>
public static class Strings
{
    public static string L(string key, params object?[] args) => Loc.T(key, args);
}
