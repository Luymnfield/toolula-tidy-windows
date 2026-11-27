using static Toolula.Tidy.Strings;

namespace Toolula.Tidy;

/// <summary>空间地图里的一块: 一个文件或文件夹</summary>
public sealed record MapNode(string Path, string Name, long Size, bool IsDir, int Others = 0)
{
    public string SizeText => Bytes.Format(Size);
}

public readonly record struct RectD(double X, double Y, double W, double H);

public static class DiskMap
{
    /// <summary>一个文件夹里每一项的大小, 从大到小 (包括隐藏的文件和文件夹)</summary>
    public static List<MapNode> Children(string dir) => TwoLevels(dir).Nodes;

    /// <summary>一次遍历同时算出这一层和下一层: 点进子文件夹时马上就能显示, 不用再等</summary>
    public static (List<MapNode> Nodes, Dictionary<string, List<MapNode>> Next) TwoLevels(string dir)
    {
        var top = Entries(dir);
        var subs = new List<List<(string Path, bool Dir)>>();
        var paths = new List<string>();
        foreach (var (p, isDir) in top)
        {
            var inner = isDir ? Entries(p) : [];
            subs.Add(inner);
            if (isDir) paths.AddRange(inner.Select(x => x.Path)); else paths.Add(p);
        }
        var sizes = Walker.Sizes(paths);
        var nodes = new List<MapNode>();
        var next = new Dictionary<string, List<MapNode>>(Fs.PathComparer);
        int k = 0;
        for (int i = 0; i < top.Count; i++)
        {
            var (p, isDir) = top[i];
            if (isDir)
            {
                var list = new List<MapNode>();
                foreach (var (cp, cdir) in subs[i])
                {
                    if (sizes[k] > 0) list.Add(new MapNode(cp, Path.GetFileName(cp), sizes[k], cdir));
                    k++;
                }
                list.Sort((a, b) => b.Size.CompareTo(a.Size));
                next[p] = list;
                long total = list.Sum(n => n.Size);
                if (total > 0) nodes.Add(new MapNode(p, Path.GetFileName(p), total, true));
            }
            else
            {
                if (sizes[k] > 0) nodes.Add(new MapNode(p, Path.GetFileName(p), sizes[k], false));
                k++;
            }
        }
        nodes.Sort((a, b) => b.Size.CompareTo(a.Size));
        return (nodes, next);
    }

    static List<(string Path, bool Dir)> Entries(string dir) =>
        Fs.Children(dir).Select(p =>
        {
            bool isDir = Directory.Exists(p) && !Fs.IsReparsePoint(p);
            return (p, isDir);
        }).Where(e => e.isDir || File.Exists(e.p)).Select(e => (e.p, e.isDir)).ToList();

    /// <summary>地图上最多画多少块; 再小的合成一块「其他」</summary>
    public static List<MapNode> ForMap(List<MapNode> nodes, int max = 40)
    {
        long total = nodes.Sum(n => n.Size);
        var shown = new List<MapNode>();
        long rest = 0;
        int restCount = 0;
        foreach (var n in nodes)
        {
            // 小于整体 0.4% 的块太小, 看不清也点不中
            if (shown.Count < max && (n.Size >= total * 0.004 || shown.Count == 0)) shown.Add(n);
            else { rest += n.Size; restCount++; }
        }
        if (restCount == 1) shown.Add(nodes[^1]);
        else if (restCount > 1) shown.Add(new MapNode("", L("其他 %@ 项", restCount), rest, false, restCount));
        return shown;
    }

    /// <summary>方块图排版 (squarified treemap): 每块面积和大小成正比, 尽量接近正方形. sizes 要从大到小排好</summary>
    public static RectD[] Layout(IReadOnlyList<double> sizes, RectD rect)
    {
        var outRects = new RectD[sizes.Count];
        double total = sizes.Sum();
        if (total <= 0 || rect.W <= 0 || rect.H <= 0) return outRects;
        double scale = rect.W * rect.H / total;
        var area = sizes.Select(s => s * scale).ToArray();
        var r = rect;
        int i = 0;
        while (i < area.Length)
        {
            double side = Math.Min(r.W, r.H);
            double Worst(double sum, double lo, double hi)
            {
                double s2 = side * side, sum2 = sum * sum;
                return Math.Max(s2 * hi / sum2, sum2 / (s2 * Math.Max(lo, 1e-9)));
            }
            int count = 1;
            double rowSum = area[i], lo = area[i], hi = area[i];
            // 再加一块会让这一行的方块更扁时就停
            while (i + count < area.Length)
            {
                double next = area[i + count];
                double nlo = Math.Min(lo, next), nhi = Math.Max(hi, next);
                if (Worst(rowSum + next, nlo, nhi) > Worst(rowSum, lo, hi)) break;
                rowSum += next; lo = nlo; hi = nhi; count++;
            }
            double thick = side > 0 ? rowSum / side : 0;
            double offset = 0;
            for (int j = i; j < i + count; j++)
            {
                double len = thick > 0 ? area[j] / thick : 0;
                outRects[j] = r.W >= r.H
                    ? new RectD(r.X, r.Y + offset, thick, len)
                    : new RectD(r.X + offset, r.Y, len, thick);
                offset += len;
            }
            r = r.W >= r.H
                ? new RectD(r.X + thick, r.Y, Math.Max(0, r.W - thick), r.H)
                : new RectD(r.X, r.Y + thick, r.W, Math.Max(0, r.H - thick));
            i += count;
        }
        return outRects;
    }
}
