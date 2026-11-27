namespace Toolula.Tidy.Tests;

/// <summary>重复文件</summary>
public class DuplicatesTests : FakeHome
{
    static byte[] Content(byte seed, int n = 1_200_000)
    {
        var b = new byte[n];
        for (int i = 0; i < n; i++) b[i] = (byte)((i * 31) ^ seed);
        return b;
    }

    string Put(string rel, byte[] data, DateTime? created = null)
    {
        var p = P(rel);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        System.IO.File.WriteAllBytes(p, data);
        if (created is { } c) System.IO.File.SetCreationTimeUtc(p, c);
        return p;
    }

    [Fact]
    public void FindsIdenticalOnly()
    {
        var a = Content(1);
        Put("Documents/a.bin", a, DaysAgo(10));
        Put("Downloads/a copy.bin", a, DaysAgo(20));
        Put("Pictures/a again.bin", a, DaysAgo(5));
        var b = (byte[])a.Clone(); b[b.Length / 2] ^= 0xFF;   // 一样大, 只有中间一个字节不同
        Put("Documents/b.bin", b);
        Put("Documents/small1.txt", Content(2, 1000));      // 太小
        Put("Documents/small2.txt", Content(2, 1000));
        Put("AppData/Local/a.bin", a);                       // AppData 不看
        var groups = Duplicates.Find(1_000_000);
        var g = Assert.Single(groups);
        Assert.Equal(3, g.Files.Count);
        Assert.False(Fs.IsInside(g.Files[0].Path, Env.Downloads), "留下不在下载里的那份");
        Assert.False(g.Files[0].Selected);
        Assert.All(g.Files.Skip(1), f => Assert.True(f.Selected));
        Assert.True(g.KeepsOne);
        Assert.Equal(g.Size * 2, g.Wasted);
    }

    [Fact]
    public void FilesInProjectsNotSelected()
    {
        var a = Content(3);
        Text("Code/site/package.json", "{}");
        Put("Code/site/dist/font.ttf", a);
        Put("Code/site/public/font.ttf", a);
        var g = Assert.Single(Duplicates.Find(1_000_000));
        Assert.All(g.Files, f => Assert.True(f.InProject && !f.Selected));
    }

    [Fact]
    public void DigestPartialAndFull()
    {
        var a = Put("x/a.bin", Content(4));
        var b = Put("x/b.bin", Content(4));
        var c = Put("x/c.bin", Content(5));
        Assert.Equal(Duplicates.Digest(a, false), Duplicates.Digest(b, false));
        Assert.NotEqual(Duplicates.Digest(a, true), Duplicates.Digest(c, true));
        Assert.Null(Duplicates.Digest(P("missing.bin"), false));
    }
}

/// <summary>空间地图</summary>
public class DiskMapTests : FakeHome
{
    [Fact]
    public void TwoLevelsMatchesFileSizes()
    {
        File("Big/a/x.bin", 500_000);
        File("Big/b.bin", 200_000);
        File("Small/c.bin", 10_000);
        File(".hidden/d.bin", 300_000);
        File("top.bin", 50_000);
        var (nodes, next) = DiskMap.TwoLevels(Home);
        Assert.Equal(["Big", ".hidden", "top.bin", "Small"], nodes.Select(n => n.Name).ToList());
        Assert.Equal(700_000, nodes[0].Size);
        Assert.True(nodes[0].IsDir);
        Assert.Equal(["a", "b.bin"], next[P("Big")].Select(n => n.Name).ToList());
        Assert.Equal(DiskMap.Children(P("Big")).Select(n => n.Size), next[P("Big")].Select(n => n.Size));
    }

    [Fact]
    public void TreemapLayoutAreasBoundsAndNoOverlap()
    {
        double[] sizes = [60, 25, 10, 3, 1, 1];
        var rect = new RectD(0, 0, 400, 300);
        var rects = DiskMap.Layout(sizes, rect);
        double total = sizes.Sum();
        for (int i = 0; i < sizes.Length; i++)
        {
            Assert.Equal(sizes[i] / total * 120_000, rects[i].W * rects[i].H, 1.0);
            Assert.True(rects[i].X >= -0.5 && rects[i].Y >= -0.5 && rects[i].X + rects[i].W <= 400.5 && rects[i].Y + rects[i].H <= 300.5);
        }
        for (int i = 0; i < rects.Length; i++)
            for (int j = i + 1; j < rects.Length; j++)
            {
                double w = Math.Min(rects[i].X + rects[i].W, rects[j].X + rects[j].W) - Math.Max(rects[i].X, rects[j].X);
                double h = Math.Min(rects[i].Y + rects[i].H, rects[j].Y + rects[j].H) - Math.Max(rects[i].Y, rects[j].Y);
                Assert.True(w <= 0.5 || h <= 0.5, "不能重叠");
            }
        Assert.All(DiskMap.Layout([], rect), _ => { });
        Assert.Equal(new RectD(), DiskMap.Layout([1], new RectD(0, 0, 0, 10))[0]);
    }

    [Fact]
    public void SmallNodesMergedIntoOthers()
    {
        var nodes = new List<MapNode> { new("/a", "a", 1_000_000, true) };
        for (int i = 0; i < 50; i++) nodes.Add(new MapNode($"/s{i}", $"s{i}", 10, false));
        var shown = DiskMap.ForMap(nodes);
        Assert.Equal(2, shown.Count);
        Assert.Equal(50, shown[^1].Others);
        Assert.Equal(nodes.Sum(n => n.Size), shown.Sum(n => n.Size));
    }
}

/// <summary>卸载: 命令行解析、残留文件</summary>
public class UninstallerTests : FakeHome
{
    static InstalledApp App(string name, string publisher = "", string? location = null, string key = "HKCU64\\x") => new()
    {
        Key = key, Name = name, Publisher = publisher, InstallLocation = location, UninstallString = "x.exe",
    };

    [Fact]
    public void ParseCommands()
    {
        Assert.Equal((@"C:\Program Files\App\uninst.exe", "/S"), Uninstaller.ParseCommand("\"C:\\Program Files\\App\\uninst.exe\" /S"));
        Assert.Equal((@"C:\Program Files\App\uninst.exe", "--x"), Uninstaller.ParseCommand(@"C:\Program Files\App\uninst.exe --x"));
        Assert.Equal(("MsiExec.exe", "/I{11111111-2222-3333-4444-555555555555}"), Uninstaller.ParseCommand("MsiExec.exe /I{11111111-2222-3333-4444-555555555555}"));
        var app = new InstalledApp { Key = "k", Name = "x", UninstallString = "MsiExec.exe /I{11111111-2222-3333-4444-555555555555}" };
        Assert.Equal(("MsiExec.exe", "/X{11111111-2222-3333-4444-555555555555}"), Uninstaller.UninstallCommand(app));
        Assert.Equal(@"C:\App\app.exe", Uninstaller.IconFrom("\"C:\\App\\app.exe\",0"));
        Assert.Equal(@"C:\App\app.ico", Uninstaller.IconFrom(@"C:\App\app.ico"));
        Assert.Null(Uninstaller.IconFrom(" "));
    }

    [Fact]
    public void CleanNames()
    {
        Assert.Equal("Visual Studio Code", Uninstaller.CleanName("Visual Studio Code 1.95.0 (x64)"));
        Assert.Equal("7-Zip", Uninstaller.CleanName("7-Zip 24.08 (x64)"));
        Assert.Equal("Discord", Uninstaller.CleanPublisher("Discord Inc."));
        Assert.Equal("Notion Labs", Uninstaller.CleanPublisher("Notion Labs, Inc"));
    }

    [Fact]
    public void LeftoversByExactNameOnly()
    {
        Dir("AppData/Roaming/Dummy Notes");
        File("AppData/Roaming/Dummy Notes/db.sqlite", 40_000);
        File("AppData/Local/Dummy Notes/cache.bin", 10_000);
        File("AppData/Local/Acme/Dummy Notes/x.bin", 1_000);          // 厂商\程序名
        File("AppData/Roaming/Microsoft/Windows/Start Menu/Programs/Dummy Notes.lnk", 100);
        Dir("AppData/Local/Programs/Dummy Notes");                     // 卸载程序没删掉的安装文件夹 (空的)
        File("AppData/Roaming/Dummy/x.bin");                          // 名字不完全一样
        File("AppData/Roaming/Acme/settings.json");                   // 厂商文件夹本身不算
        File("AppData/Roaming/Shared Name/x.bin");                    // 另一个已安装的程序也叫这个
        var app = App("Dummy Notes 2.1 (x64)", "Acme Inc.", P("AppData/Local/Programs/Dummy Notes"));
        var other = App("Shared Name", key: "HKCU64\\y");
        var found = Uninstaller.Leftovers(app, [app, other]);
        var rel = found.Select(i => Env.Short(i.Paths[0]).Replace('\\', '/')).OrderBy(s => s, StringComparer.Ordinal).ToList();
        Assert.Equal([
            "~/AppData/Local/Acme/Dummy Notes",
            "~/AppData/Local/Dummy Notes",
            "~/AppData/Local/Programs/Dummy Notes",
            "~/AppData/Roaming/Dummy Notes",
            "~/AppData/Roaming/Microsoft/Windows/Start Menu/Programs/Dummy Notes.lnk",
        ], rel);
        Assert.All(found, i => Assert.True(Uninstaller.AllowedLeftover(i.Paths[0]), i.Paths[0]));
        Assert.All(found, i => Assert.True(i.Selected));
        Assert.False(Uninstaller.AllowedLeftover(P("AppData/Roaming")));
        Assert.False(Uninstaller.AllowedLeftover(P("AppData/Roaming/Microsoft")), "通用名字不能删");
        Assert.False(Uninstaller.AllowedLeftover(P("Documents/Dummy Notes")));
    }

    [Fact]
    public void RemoveLeftoversRefusesOutsideAndRecyclesInside()
    {
        File("AppData/Roaming/Bye App/x.bin", 5_000);
        var keep = File("Documents/Bye App/x.bin", 5_000);
        var items = new List<CleanItem>
        {
            new() { Id = "a", Paths = [P("AppData/Roaming/Bye App")], PathSizes = [5_000], Name = "a", Size = 5_000 },
            new() { Id = "b", Paths = [P("Documents/Bye App")], PathSizes = [5_000], Name = "b", Size = 5_000 },
        };
        var r = Uninstaller.RemoveLeftovers(items);
        Recycled.AddRange(r.Moves.Select(m => m.To));
        Assert.Equal(1, r.Done);
        Assert.Single(r.Failures);
        Assert.False(Directory.Exists(P("AppData/Roaming/Bye App")));
        Assert.True(System.IO.File.Exists(keep));
    }
}
