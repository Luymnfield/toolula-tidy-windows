using static Toolula.Tidy.Strings;

namespace Toolula.Tidy;

/// <summary>删除前的最后一道保险: 每一项在删除前都再检查一次位置</summary>
public static class Safety
{
    /// <summary>应用缓存文件夹的名字 (Chromium / Electron / 常见程序)</summary>
    public static readonly HashSet<string> CacheNames = new(Fs.PathComparer)
    {
        "Cache", "Caches", "Code Cache", "GPUCache", "ShaderCache", "GrShaderCache", "DawnCache",
        "DawnGraphiteCache", "DawnWebGPUCache", "CachedData", "cache2",
    };

    public static readonly HashSet<string> LogNames = new(Fs.PathComparer) { "logs", "log" };

    /// <summary>这一项现在能不能删 (按类别)</summary>
    public static bool Allowed(string path, CategoryKind kind)
    {
        string p;
        try { p = Fs.Norm(path); }
        catch (Exception) { return false; }
        var leaf = Path.GetFileName(p);
        switch (kind)
        {
            case CategoryKind.AppCaches:
                if (Fs.IsInside(p, Env.Temp)) return true;
                if (Scanner.KnownCaches().Any(c => Fs.SamePath(p, c.Path) || Fs.IsInside(p, c.Path))) return true;
                return CacheNames.Contains(leaf) && AppDataBases().Any(b => Fs.Depth(p, b) >= 2);
            case CategoryKind.Logs:
                if (Scanner.LogDirs().Any(d => Fs.IsInside(p, d))) return true;
                return LogNames.Contains(leaf) && new[] { Env.LocalAppData, Env.RoamingAppData }.Any(b => Fs.Depth(p, b) >= 2);
            case CategoryKind.Developer:
                if (Scanner.DevItems().Any(d => Fs.SamePath(p, d.Path) || Fs.IsInside(p, d.Path))) return true;
                // JetBrains\<产品>\caches
                return string.Equals(leaf, "caches", Fs.Cmp) && Fs.Depth(p, Path.Combine(Env.LocalAppData, "JetBrains")) == 2;
            case CategoryKind.Projects:
                return ProjectJunk.Allowed(p);
            case CategoryKind.Browser:
                return Scanner.Browsers().Any(b => Fs.IsInside(p, b.UserData)) && Scanner.BrowserCacheNames.Contains(leaf);
            case CategoryKind.Downloads:
                return Fs.IsInside(p, Env.Downloads);
            case CategoryKind.RecycleBin:
                return Fs.IsInside(p, RecycleBin.FallbackDir);
            case CategoryKind.LargeFiles:
                return IsPersonalFile(p);
            default:
                return false;
        }
    }

    /// <summary>
    /// 个人文件夹里你自己的文件 (大文件 / 重复文件 / 空间地图可以删的): 不在 AppData 里, 不是第一层的文件夹本身
    /// </summary>
    public static bool IsPersonalFile(string path)
    {
        var p = Fs.Norm(path);
        return Fs.Depth(p, Env.UserProfile) >= 2
            && !Fs.IsInside(p, Env.AppDataRoot) && !Fs.SamePath(p, Env.AppDataRoot)
            && !Fs.IsInside(p, Path.Combine(Env.UserProfile, "Toolula"))
            && !Fs.IsInside(p, RecycleBin.FallbackDir);
    }

    static IEnumerable<string> AppDataBases() => [Env.LocalAppData, Env.RoamingAppData, Env.LocalLow];

    /// <summary>是不是权限问题</summary>
    public static bool IsPermission(Exception e) => e is UnauthorizedAccessException
        || (e is IOException io && (io.HResult & 0xFFFF) is 5);

    /// <summary>把系统的错误变成一句看得懂的原因</summary>
    public static string Reason(Exception e)
    {
        switch (e)
        {
            case TidyException t: return t.Message;
            case FileNotFoundException or DirectoryNotFoundException: return L("文件已经不存在了");
            case UnauthorizedAccessException: return L("没有权限（可能需要管理员权限，或者是系统保护的文件）");
        }
        var code = e.HResult & 0xFFFF;
        if (code is 32 or 33) return L("正在被使用");
        if (code is 5) return L("没有权限（可能需要管理员权限，或者是系统保护的文件）");
        if (code is 2 or 3) return L("文件已经不存在了");
        return e.Message;
    }
}

/// <summary>带可读原因的错误</summary>
public sealed class TidyException(string message, bool needsAdmin = false) : Exception(message)
{
    public bool NeedsAdmin { get; } = needsAdmin;
}
