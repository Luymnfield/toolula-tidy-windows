namespace Toolula.Tidy.Tests;

/// <summary>高速遍历: 大小要和逐个文件加起来一模一样</summary>
public class WalkerTests : FakeHome
{
    [Fact]
    public void SizeMatchesSumOfFiles()
    {
        for (int i = 0; i < 40; i++) File($"tree/a/b{i % 4}/c/file{i}.bin", 1000 * (i + 1));
        File("tree/top.bin", 123_456);
        Assert.Equal(SumLengths(P("tree")), Walker.Size(P("tree")));
    }

    [Fact]
    public void ManyRootsAtOnce()
    {
        var roots = new List<string>();
        for (int r = 0; r < 12; r++)
        {
            for (int i = 0; i < 5; i++) File($"roots/r{r}/d{i}/f.bin", 4096 * (r + 1));
            roots.Add(P($"roots/r{r}"));
        }
        Assert.Equal(roots.Select(SumLengths).ToArray(), Walker.Sizes(roots));
    }

    [Fact]
    public void SingleFileAndMissingPath()
    {
        var f = File("single.bin", 70_000);
        Assert.Equal(70_000, Walker.Size(f));
        Assert.Equal(0, Walker.Size(P("nope")));
    }

    [Fact]
    public void SymlinkedFolderIsNotFollowed()
    {
        File("outside/big.bin", 2_000_000);
        Dir("withlink");
        try { Directory.CreateSymbolicLink(P("withlink/link"), P("outside")); }
        catch (Exception) { return; }   // Windows 上没有开发者模式时不能建链接
        Assert.True(Walker.Size(P("withlink")) < 100_000);
    }

    [Fact]
    public void SkipRulesAndLargeFileCallback()
    {
        File("scan/visible/big.bin", 3_000_000);
        File("scan/.hidden/big.bin", 3_000_000);
        File("scan/node_modules/big.bin", 3_000_000);
        File("scan/small.bin", 10);
        var found = new System.Collections.Concurrent.ConcurrentBag<string>();
        Walker.Sizes([P("scan")], new WalkOptions
        {
            SkipHidden = true,
            SkipDir = (name, _, _) => name == "node_modules",
            FileThreshold = 1_000_000,
            OnFile = (_, p, _) => found.Add(p),
        });
        Assert.Single(found);
        Assert.Contains("visible", found.First());
    }
}

/// <summary>安全规则: 什么能删、什么绝对不能删</summary>
public class SafetyTests : FakeHome
{
    bool Ok(string rel, CategoryKind k) => Safety.Allowed(P(rel), k);

    [Fact]
    public void CacheRules()
    {
        Assert.True(Ok("AppData/Local/Discord/Cache", CategoryKind.AppCaches));
        Assert.True(Ok("AppData/Roaming/Slack/Partitions/x/Code Cache", CategoryKind.AppCaches));
        Assert.False(Ok("AppData/Local/Cache", CategoryKind.AppCaches), "AppData 第一层叫 Cache 的不算某个应用的缓存");
        Assert.False(Ok("AppData/Local/Discord", CategoryKind.AppCaches), "应用文件夹本身不能删");
        Assert.False(Ok("AppData/Local/Discord/settings.json", CategoryKind.AppCaches));
        Assert.True(Ok("AppData/Local/Temp/old.tmp", CategoryKind.AppCaches));
        Assert.False(Ok("AppData/Local/Temp", CategoryKind.AppCaches), "临时文件夹本身不能删");
        Assert.True(Ok("AppData/Local/D3DSCache", CategoryKind.AppCaches));
        Assert.False(Ok("AppData/Local/Discord/Cache/../Local Storage", CategoryKind.AppCaches), "不能用 .. 绕出去");
        Assert.False(Ok("Documents/Cache", CategoryKind.AppCaches));
    }

    [Fact]
    public void OtherCategories()
    {
        Assert.True(Ok("AppData/Local/CrashDumps/app.dmp", CategoryKind.Logs));
        Assert.True(Ok("AppData/Roaming/Code/logs", CategoryKind.Logs));
        Assert.False(Ok("AppData/Roaming/Code/User", CategoryKind.Logs));
        Assert.True(Ok("AppData/Local/npm-cache", CategoryKind.Developer), "npm 缓存文件夹整个可以删");
        Assert.False(Ok(".nuget", CategoryKind.Developer));
        Assert.True(Ok("AppData/Local/JetBrains/Rider2025.1/caches", CategoryKind.Developer));
        Assert.True(Ok("AppData/Local/Google/Chrome/User Data/Default/Cache", CategoryKind.Browser));
        Assert.False(Ok("AppData/Local/Google/Chrome/User Data/Default/Bookmarks", CategoryKind.Browser), "书签不能删");
        Assert.True(Ok("Downloads/old.zip", CategoryKind.Downloads));
        Assert.False(Ok("Downloads", CategoryKind.Downloads));
        Assert.True(Ok("Videos/big.mp4", CategoryKind.LargeFiles));
        Assert.False(Ok("Videos", CategoryKind.LargeFiles), "个人文件夹第一层的文件夹不能删");
        Assert.False(Ok("AppData/Local/x/big.bin", CategoryKind.LargeFiles));
        Assert.False(Ok("Toolula/models/m.safetensors", CategoryKind.LargeFiles), "Toolula AI 的数据和模型不能删");
    }

    [Fact]
    public void RemoveRefusesAndDoesNotTouchFile()
    {
        var f = File("Documents/keep.txt");
        Assert.Throws<TidyException>(() => Cleaner.Remove(f, CategoryKind.AppCaches, permanent: true));
        Assert.True(System.IO.File.Exists(f));
    }

    [Fact]
    public void ErrorReasons()
    {
        Assert.Contains("权限", Safety.Reason(new UnauthorizedAccessException()));
        Assert.True(Safety.IsPermission(new UnauthorizedAccessException()));
        Assert.Equal("文件已经不存在了", Safety.Reason(new FileNotFoundException()));
        Assert.Equal("正在被使用", Safety.Reason(new IOException("x", unchecked((int)0x80070020))));
    }
}

/// <summary>翻译和占位符</summary>
public class LocTests
{
    [Fact]
    public void FormatPlaceholders()
    {
        Assert.Equal("a 1 b 2", Loc.Format("a %@ b %@", [1, 2]));
        Assert.Equal("2 then 1", Loc.Format("%2$@ then %1$@", [1, 2]));
        Assert.Equal("100%", Loc.Format("100%", []));
        Assert.Equal("x ", Loc.Format("x %@", []));
    }

    [Fact]
    public void ResolveLanguage()
    {
        Assert.Equal("zh-Hans", Loc.FromCulture(new System.Globalization.CultureInfo("zh-CN")));
        Assert.Equal("zh-Hant", Loc.FromCulture(new System.Globalization.CultureInfo("zh-TW")));
        Assert.Equal("de", Loc.FromCulture(new System.Globalization.CultureInfo("de-AT")));
        Assert.Equal("en", Loc.FromCulture(new System.Globalization.CultureInfo("nl-NL")));
        Assert.Equal("ja", Loc.Resolve("ja"));
    }

    [Fact]
    public void TranslatesKnownKeys()
    {
        try
        {
            Loc.SetLanguage("en");
            Assert.Equal("Recycle Bin", Loc.T("回收站"));
            Assert.Equal("3 items", Loc.T("共 %@ 项", 3));
            Loc.SetLanguage("zh-Hans");
            Assert.Equal("回收站", Loc.T("回收站"));
        }
        finally { Loc.SetLanguage("zh-Hans"); }
    }

    [Fact]
    public void BytesFormat()
    {
        Assert.Equal("512 B", Bytes.Format(512));
        Assert.EndsWith("GB", Bytes.Format(2_790_000_000));
        Assert.EndsWith("MB", Bytes.Format(45_000_000));
    }
}
