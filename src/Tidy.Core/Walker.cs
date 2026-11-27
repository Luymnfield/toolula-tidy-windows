using System.IO.Enumeration;

namespace Toolula.Tidy;

public sealed class WalkOptions
{
    /// <summary>跳过隐藏文件夹 (名字以 . 开头, 或带「隐藏」「系统」属性)</summary>
    public bool SkipHidden;
    /// <summary>不进入的文件夹 (名字, 深度: 根下第一层为 1, 所在的文件夹). 会被多个线程同时调用</summary>
    public Func<string, int, string, bool>? SkipDir;
    /// <summary>大于等于这个大小的文件会回调 OnFile</summary>
    public long FileThreshold = long.MaxValue;
    /// <summary>(第几个根, 路径, 大小). 会被多个线程同时调用</summary>
    public Action<int, string, long>? OnFile;
}

/// <summary>
/// 高速目录遍历: 用 FileSystemEnumerable 直接读系统返回的目录项 (不为每个文件建对象),
/// 多个线程从一个共享的文件夹队列里取活干 (一个大文件夹也会被拆开并行).
/// 不进入链接 / 连接点; 只在云端的文件 (OneDrive 占位文件) 不算大小.
/// </summary>
public static class Walker
{
    static readonly object Gate = new();

    readonly record struct Job(int Root, string Path, int Depth);
    readonly record struct Entry(string Name, bool IsDir, long Length, FileAttributes Attr);

    public static long Size(string path) => Sizes([path])[0];

    /// <summary>每个路径的大小 (字节). 路径可以是文件或文件夹</summary>
    public static long[] Sizes(IReadOnlyList<string> paths, WalkOptions? options = null)
    {
        var o = options ?? new WalkOptions();
        // 同一时间只做一次遍历 (几个类别同时扫描时排队, 避免几十个线程抢硬盘)
        lock (Gate)
        {
            var totals = new long[paths.Count];
            var stack = new Stack<Job>();
            for (int i = 0; i < paths.Count; i++)
            {
                var p = paths[i];
                try
                {
                    if (Directory.Exists(p))
                    {
                        if ((File.GetAttributes(p) & FileAttributes.ReparsePoint) == 0) stack.Push(new Job(i, p, 0));
                    }
                    else if (File.Exists(p))
                    {
                        var fi = new FileInfo(p);
                        if ((fi.Attributes & Fs.CloudOnly) != 0) continue;
                        totals[i] = fi.Length;
                        if (fi.Length >= o.FileThreshold) o.OnFile?.Invoke(i, p, fi.Length);
                    }
                }
                catch (Exception) { }
            }
            if (stack.Count == 0) return totals;

            var cond = new object();
            int active = 0;
            int workers = Math.Clamp(Environment.ProcessorCount, 2, 8);

            void Work()
            {
                var local = new long[paths.Count];
                var found = new List<Job>();
                while (true)
                {
                    Job job;
                    lock (cond)
                    {
                        while (stack.Count == 0 && active > 0) Monitor.Wait(cond);
                        if (stack.Count == 0) { Monitor.PulseAll(cond); break; }
                        job = stack.Pop();
                        active++;
                    }
                    found.Clear();
                    long add = 0;
                    try { add = ScanDir(job, o, found); }
                    catch (Exception) { }
                    local[job.Root] += add;
                    lock (cond)
                    {
                        foreach (var f in found) stack.Push(f);
                        active--;
                        if (found.Count > 0 || (active == 0 && stack.Count == 0)) Monitor.PulseAll(cond);
                    }
                }
                lock (cond)
                {
                    for (int i = 0; i < local.Length; i++) totals[i] += local[i];
                }
            }

            var threads = Enumerable.Range(0, workers).Select(_ => new Thread(Work) { IsBackground = true }).ToList();
            threads.ForEach(t => t.Start());
            threads.ForEach(t => t.Join());
            return totals;
        }
    }

    static long ScanDir(Job job, WalkOptions o, List<Job> found)
    {
        long total = 0;
        int depth = job.Depth + 1;
        var e = new FileSystemEnumerable<Entry>(job.Path,
            (ref FileSystemEntry en) => new Entry(en.FileName.ToString(), en.IsDirectory, en.Length, en.Attributes),
            Fs.AllEntries);
        foreach (var en in e)
        {
            bool hidden = en.Name.StartsWith('.') || (en.Attr & (FileAttributes.Hidden | FileAttributes.System)) != 0;
            if (en.IsDir)
            {
                if ((en.Attr & FileAttributes.ReparsePoint) != 0) continue;   // 链接 / 连接点: 不跟进去
                if (o.SkipHidden && hidden) continue;
                if (o.SkipDir != null && o.SkipDir(en.Name, depth, job.Path)) continue;
                found.Add(new Job(job.Root, Path.Combine(job.Path, en.Name), depth));
            }
            else
            {
                if ((en.Attr & Fs.CloudOnly) != 0) continue;   // 只在云端: 不占本机空间
                total += en.Length;
                if (en.Length >= o.FileThreshold && o.OnFile != null && !(o.SkipHidden && hidden))
                    o.OnFile(job.Root, Path.Combine(job.Path, en.Name), en.Length);
            }
        }
        return total;
    }
}
