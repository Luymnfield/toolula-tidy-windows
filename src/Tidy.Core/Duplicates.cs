using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace Toolula.Tidy;

/// <summary>一组内容完全一样的文件里的一个</summary>
public sealed class DupFile : ObservableObject
{
    public required string Path { get; init; }
    public long Size { get; init; }
    public DateTime Created { get; init; }
    /// <summary>在开发项目里 (删了可能让项目跑不起来, 默认不勾选)</summary>
    public bool InProject { get; init; }

    bool selected;
    public bool Selected { get => selected; set { if (Set(ref selected, value)) Raise(nameof(Keep)); } }
    public bool Keep => !selected;
    public string Folder => Env.Short(System.IO.Path.GetDirectoryName(Path) ?? Path);
}

public sealed class DupGroup
{
    public required string Id { get; init; }
    public required List<DupFile> Files { get; init; }
    public long Size => Files.Count > 0 ? Files[0].Size : 0;
    /// <summary>删掉多余的能腾出的空间 (留一份)</summary>
    public long Wasted => Size * Math.Max(0, Files.Count - 1);
    public long SelectedSize => Files.Where(f => f.Selected).Sum(f => f.Size);
    public bool KeepsOne => Files.Any(f => !f.Selected);
    public string Name => System.IO.Path.GetFileName(Files[0].Path);
}

/// <summary>重复文件: 先按大小分组, 再比较开头结尾, 最后比较完整内容 (SHA-256). 内容完全一样才算重复</summary>
public static class Duplicates
{
    public static List<DupGroup> Find(long minSize)
    {
        // 1. 找出够大的文件 (和「大文件」一样的范围: 不碰 AppData、隐藏文件夹; 跳过依赖包文件夹)
        var paths = new ConcurrentBag<(string Path, long Size)>();
        var o = new WalkOptions
        {
            SkipHidden = true,
            SkipDir = (name, _, _) => ProjectJunk.Names.Contains(name),
            FileThreshold = minSize,
            OnFile = (_, p, size) => paths.Add((p, size)),
        };
        Walker.Sizes(Scanner.UserDataRoots(), o);

        // 2. 按大小分组 (只在云端的文件已经被跳过, 不会触发下载)
        var sameSize = paths.GroupBy(p => p.Size).Where(g => g.Count() > 1).ToList();

        // 3. 先比开头和结尾各 64 KB, 再比完整内容. 多核一起算
        List<List<(string Path, long Size)>> Refine(IEnumerable<IEnumerable<(string Path, long Size)>> groups, bool partial)
        {
            var flat = groups.SelectMany(g => g).ToList();
            var keys = new string?[flat.Count];
            Parallel.For(0, flat.Count, new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount, 2, 8) },
                i => keys[i] = Digest(flat[i].Path, partial));
            return flat.Select((f, i) => (f, key: keys[i]))
                .Where(x => x.key != null)
                .GroupBy(x => $"{x.f.Size}:{x.key}")
                .Where(g => g.Count() > 1)
                .Select(g => g.Select(x => x.f).ToList()).ToList();
        }
        var partialGroups = Refine(sameSize, partial: true);
        var full = Refine(partialGroups, partial: false);

        var projectCache = new Dictionary<string, bool>(Fs.PathComparer);
        return full.Select(g =>
        {
            var files = g.Select(f => new DupFile
            {
                Path = f.Path,
                Size = f.Size,
                Created = SafeCreated(f.Path),
                InProject = InProject(f.Path, projectCache),
            }).ToList();
            files.Sort(KeepFirst);
            // 默认留下第一份; 开发项目里的文件 (例如 dist 和 public 里同一个字体) 是项目要用的, 都不勾选
            for (int i = 0; i < files.Count; i++) files[i].Selected = i > 0 && !files[i].InProject;
            return new DupGroup { Id = files[0].Path, Files = files };
        })
        .Where(g => g.Size > 0)
        .OrderByDescending(g => g.Wasted).ToList();
    }

    static DateTime SafeCreated(string p)
    {
        try { return File.GetCreationTime(p); } catch (Exception) { return DateTime.MinValue; }
    }

    /// <summary>默认留哪一份: 不在下载文件夹里的优先, 然后是最早创建的, 再然后是路径短的</summary>
    public static int KeepFirst(DupFile a, DupFile b)
    {
        bool ad = Fs.IsInside(a.Path, Env.Downloads), bd = Fs.IsInside(b.Path, Env.Downloads);
        if (ad != bd) return ad ? 1 : -1;
        if (a.Created != b.Created) return a.Created.CompareTo(b.Created);
        return a.Path.Length.CompareTo(b.Path.Length);
    }

    /// <summary>文件所在的某一层文件夹是开发项目 (有 .git 或项目文件)</summary>
    static readonly string[] ProjectMarkers = [".git", "package.json", "Cargo.toml", "Package.swift", "pyproject.toml", "go.mod",
                                               "pom.xml", "build.gradle", "pubspec.yaml", "Gemfile", "composer.json"];

    public static bool InProject(string path, Dictionary<string, bool>? cache = null)
    {
        var dir = Path.GetDirectoryName(path);
        var visited = new List<string>();
        bool result = false;
        while (!string.IsNullOrEmpty(dir) && (Fs.IsInside(dir, Env.UserProfile) || Safety.IsOtherDriveFile(dir)))
        {
            if (cache != null && cache.TryGetValue(dir, out var known)) { result = known; break; }
            visited.Add(dir);
            if (ProjectMarkers.Any(m => Fs.Exists(Path.Combine(dir, m))) || HasSolution(dir)) { result = true; break; }
            dir = Path.GetDirectoryName(dir);
        }
        if (cache != null) foreach (var v in visited) cache[v] = result;
        return result;
    }

    static bool HasSolution(string dir)
    {
        try { return Directory.EnumerateFiles(dir, "*.sln", Fs.AllEntries).Any() || Directory.EnumerateFiles(dir, "*.csproj", Fs.AllEntries).Any(); }
        catch (Exception) { return false; }
    }

    /// <summary>文件内容的指纹. partial: 只看开头和结尾各 64 KB</summary>
    public static string? Digest(string path, bool partial)
    {
        try
        {
            using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16, FileOptions.SequentialScan);
            using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            const int chunk = 64 * 1024;
            var buf = new byte[partial ? chunk : 1 << 20];
            if (partial)
            {
                int n = f.ReadAtLeast(buf.AsSpan(0, chunk), chunk, throwOnEndOfStream: false);
                if (n == 0) return null;
                h.AppendData(buf, 0, n);
                if (f.Length > chunk * 2L)
                {
                    f.Seek(-chunk, SeekOrigin.End);
                    n = f.ReadAtLeast(buf.AsSpan(0, chunk), chunk, throwOnEndOfStream: false);
                    h.AppendData(buf, 0, n);
                }
            }
            else
            {
                int n;
                while ((n = f.Read(buf, 0, buf.Length)) > 0) h.AppendData(buf, 0, n);
            }
            return Convert.ToHexString(h.GetHashAndReset());
        }
        catch (Exception) { return null; }
    }
}
