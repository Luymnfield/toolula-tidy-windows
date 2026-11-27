using System.Globalization;

namespace Toolula.Tidy;

public static class Bytes
{
    /// <summary>和 Mac 版一样用 1000 进位 (和 Windows 资源管理器的 1024 不同, 但和硬盘厂商标的一致)</summary>
    public static string Format(long b)
    {
        var c = CultureInfo.CurrentCulture;
        double d = b;
        if (d < 1e3) return $"{b} B";
        if (d < 1e6) return (d / 1e3).ToString("0", c) + " KB";
        if (d < 1e8) return (d / 1e6).ToString("0.0", c) + " MB";
        if (d < 1e9) return (d / 1e6).ToString("0", c) + " MB";
        return (d / 1e9).ToString("0.00", c) + " GB";
    }

    public static string Format(ulong b) => Format((long)Math.Min(b, long.MaxValue));
}
