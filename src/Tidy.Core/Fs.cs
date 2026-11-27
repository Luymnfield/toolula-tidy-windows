namespace Toolula.Tidy;

/// <summary>文件系统小工具. Windows 的路径不分大小写</summary>
public static class Fs
{
    public const StringComparison Cmp = StringComparison.OrdinalIgnoreCase;
    public static readonly StringComparer PathComparer = StringComparer.OrdinalIgnoreCase;

    /// <summary>只在云端、没下载到本机的文件 (OneDrive 等): 读它会触发下载, 也不占本机空间</summary>
    public const FileAttributes CloudOnly = (FileAttributes)0x400000 | (FileAttributes)0x40000 | FileAttributes.Offline;

    /// <summary>列文件夹内容时连隐藏和系统文件也列出来, 没权限的跳过</summary>
    public static readonly EnumerationOptions AllEntries = new()
    {
        IgnoreInaccessible = true,
        AttributesToSkip = 0,
        RecurseSubdirectories = false,
        ReturnSpecialDirectories = false,
    };

    /// <summary>规范化: 去掉 . 和 .., 去掉末尾的分隔符</summary>
    public static string Norm(string path)
    {
        var full = Path.GetFullPath(path);
        var root = Path.GetPathRoot(full) ?? "";
        return full.Length > root.Length ? full.TrimEnd('\\', '/') : full;
    }

    /// <summary>path 在 root 里面 (不等于 root 本身)</summary>
    public static bool IsInside(string path, string root)
    {
        if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(root)) return false;
        var p = Norm(path);
        var r = Norm(root);
        // 盘符根目录 (E:\) 本身就以分隔符结尾
        if (r.EndsWith('\\') || r.EndsWith('/')) return p.Length > r.Length && p.StartsWith(r, Cmp);
        return p.Length > r.Length + 1 && p.StartsWith(r, Cmp) && (p[r.Length] == '\\' || p[r.Length] == '/');
    }

    public static bool SamePath(string a, string b) => string.Equals(Norm(a), Norm(b), Cmp);

    /// <summary>相对 root 的层数 (root\a = 1, root\a\b = 2); 不在里面返回 -1</summary>
    public static int Depth(string path, string root)
    {
        if (!IsInside(path, root)) return -1;
        var r = Norm(root).TrimEnd('\\', '/');
        var rel = Norm(path)[(r.Length + 1)..];
        return rel.Split('\\', '/').Length;
    }

    public static List<string> Children(string dir)
    {
        try { return Directory.EnumerateFileSystemEntries(dir, "*", AllEntries).ToList(); }
        catch (Exception) { return []; }
    }

    public static List<string> ChildDirs(string dir)
    {
        try
        {
            return Directory.EnumerateDirectories(dir, "*", AllEntries)
                .Where(d => !IsReparsePoint(d)).ToList();
        }
        catch (Exception) { return []; }
    }

    public static bool IsReparsePoint(string path)
    {
        try { return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0; }
        catch (Exception) { return false; }
    }

    public static bool IsHidden(string path)
    {
        var name = Path.GetFileName(path);
        if (name.StartsWith('.')) return true;
        try { return (File.GetAttributes(path) & (FileAttributes.Hidden | FileAttributes.System)) != 0; }
        catch (Exception) { return false; }
    }

    public static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

    /// <summary>永久删除文件或文件夹. 只读文件也删; 链接只删链接本身, 不跟进去</summary>
    public static void DeleteTree(string path)
    {
        if (File.Exists(path) && !Directory.Exists(path))
        {
            ClearReadOnly(path);
            File.Delete(path);
            return;
        }
        if (!Directory.Exists(path)) throw new DirectoryNotFoundException(path);
        if (IsReparsePoint(path)) { Directory.Delete(path, false); return; }
        foreach (var e in Directory.EnumerateFileSystemEntries(path, "*", new EnumerationOptions { AttributesToSkip = 0 }))
            DeleteTree(e);
        ClearReadOnly(path);
        Directory.Delete(path, false);
    }

    static void ClearReadOnly(string path)
    {
        try
        {
            var a = File.GetAttributes(path);
            if ((a & FileAttributes.ReadOnly) != 0) File.SetAttributes(path, a & ~FileAttributes.ReadOnly);
        }
        catch (Exception) { }
    }

    /// <summary>移动文件或文件夹 (撤销时放回原处用)</summary>
    public static void Move(string from, string to)
    {
        var parent = Path.GetDirectoryName(to);
        if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
        if (Directory.Exists(from)) Directory.Move(from, to);
        else File.Move(from, to);
    }

    /// <summary>最后修改时间 (文件夹本身和第一层内容里最新的那个)</summary>
    public static DateTime LastWriteUtc(string path)
    {
        try { return Directory.Exists(path) ? Directory.GetLastWriteTimeUtc(path) : File.GetLastWriteTimeUtc(path); }
        catch (Exception) { return DateTime.MinValue; }
    }
}
