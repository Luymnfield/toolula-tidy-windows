namespace Toolula.Tidy.Tests;

/// <summary>每个清理类别在假个人文件夹里的扫描结果</summary>
public class ScannerTests : FakeHome
{
    static List<string> Names(ScanOutput o) => o.Items.Select(i => i.Name).OrderBy(n => n, StringComparer.Ordinal).ToList();

    [Fact]
    public void AppCachesFindsCacheFoldersAndSkipsBrowsersAndDevTools()
    {
        File("AppData/Roaming/discord/Cache/Cache_Data/f_000001", 20_000);
        File("AppData/Roaming/discord/Code Cache/js/x", 5_000);
        File("AppData/Roaming/discord/settings.json", 500);            // 设置: 不算
        File("AppData/Local/Notes/Cache/c.bin", 20_000);
        File("AppData/Local/Google/Chrome/User Data/Default/Cache/x");   // 属于「浏览器」
        File("AppData/Local/npm-cache/_cacache/x");                    // 属于「开发者」
        File("AppData/Local/D3DSCache/abc/x.idx", 3_000);
        File("AppData/Local/Temp/old.tmp", 7_000, DaysAgo(3));
        File("AppData/Local/Temp/new.tmp", 7_000);                     // 新的临时文件可能正在用
        var o = Scanner.Scan(CategoryKind.AppCaches, Ctx("discord"));
        Assert.Equal(["DirectX 着色器缓存", "Notes", "discord", "临时文件（24 小时前的）"], Names(o));
        var discord = o.Items.Single(i => i.Name == "discord");
        Assert.Equal(2, discord.Paths.Count);
        Assert.False(discord.Selected, "正在运行的应用默认不勾选");
        Assert.NotNull(discord.Note);
        var temp = o.Items.Single(i => i.Id == "temp");
        Assert.Equal(CleanMode.Permanent, temp.Mode);
        Assert.Single(temp.Paths);
        Assert.Equal(7_000, temp.Size);
        Assert.All(o.Items.SelectMany(i => i.Paths), p => Assert.True(Safety.Allowed(p, CategoryKind.AppCaches), p));
        Assert.Equal(o.Items.Select(i => i.Size).OrderByDescending(s => s), o.Items.Select(i => i.Size));
    }

    [Fact]
    public void LogsAndDeveloper()
    {
        File("AppData/Local/CrashDumps/app.exe.123.dmp", 50_000);
        File("AppData/Local/Microsoft/Windows/WER/ReportArchive/AppCrash_x/Report.wer", 4_000);
        File("AppData/Roaming/Code/logs/20250101/main.log", 3_000);
        var logs = Scanner.Scan(CategoryKind.Logs, Ctx());
        Assert.Equal(["Code · 日志", "Windows 错误报告", "崩溃转储"], Names(logs));
        Assert.All(logs.Items.SelectMany(i => i.Paths), p => Assert.True(Safety.Allowed(p, CategoryKind.Logs), p));

        File("AppData/Local/npm-cache/_cacache/index/x", 30_000);
        File(".nuget/packages/newtonsoft.json/13.0.1/x.nupkg", 30_000);
        File("AppData/Local/JetBrains/Rider2025.1/caches/x", 30_000);
        var dev = Scanner.Scan(CategoryKind.Developer, Ctx());
        Assert.Equal(3, dev.Items.Count);
        Assert.False(dev.Items.Single(i => i.Name.StartsWith("NuGet", StringComparison.Ordinal)).Selected, "NuGet 包默认不勾选");
        Assert.All(dev.Items.SelectMany(i => i.Paths), p => Assert.True(Safety.Allowed(p, CategoryKind.Developer), p));
    }

    [Fact]
    public void BrowserCachesPerProfileAndRunningIsDeselected()
    {
        File("AppData/Local/Google/Chrome/User Data/Default/Cache/Cache_Data/x", 10_000);
        File("AppData/Local/Google/Chrome/User Data/Profile 1/Code Cache/x", 10_000);
        File("AppData/Local/Google/Chrome/User Data/Default/Bookmarks", 10_000);
        File("AppData/Local/Google/Chrome/User Data/ShaderCache/x", 1_000);
        File("AppData/Local/Mozilla/Firefox/Profiles/abc.default/cache2/entries/x", 10_000);
        var o = Scanner.Scan(CategoryKind.Browser, Ctx("chrome"));
        var chrome = o.Items.Single(i => i.Name == "Google Chrome");
        Assert.Equal(3, chrome.Paths.Count);
        Assert.Equal(21_000, chrome.Size);
        Assert.False(chrome.Selected);
        Assert.True(o.Items.Single(i => i.Name == "Firefox").Selected);
        Assert.All(o.Items.SelectMany(i => i.Paths), p => Assert.True(Safety.Allowed(p, CategoryKind.Browser), p));
    }

    [Fact]
    public void DownloadsOnlyOldFilesAndUnselected()
    {
        File("Downloads/old.zip", 5_000, DaysAgo(200));
        File("Downloads/new.zip", 5_000);
        File("Downloads/desktop.ini", 100, DaysAgo(200));
        var o = Scanner.Scan(CategoryKind.Downloads, Ctx());
        // 有的系统不能修改「创建时间」: 那时只检查不会多出新文件
        Assert.DoesNotContain(o.Items, i => i.Name == "new.zip" || i.Name == "desktop.ini");
        Assert.All(o.Items, i => Assert.False(i.Selected));
    }

    [Fact]
    public void LargeFilesSkipsAppDataHiddenAndToolula()
    {
        File("Videos/big.mp4", 2_000_000);
        File("Videos/small.mp4", 1_000);
        File("AppData/Local/x/big.bin", 2_000_000);
        File("Toolula/models/m.safetensors", 2_000_000);
        File(".cache/big.bin", 2_000_000);
        File("Projects/model.safetensors", 60_000_000);
        var o = Scanner.Scan(CategoryKind.LargeFiles, Ctx());
        Assert.Equal(["big.mp4", "model.safetensors"], Names(o));
        Assert.All(o.Items, i => Assert.False(i.Selected));
        Assert.NotNull(o.Items.Single(i => i.Name == "model.safetensors").Note);
    }

    [Fact]
    public void RecycleBinInFakeModeOnlyLooksAtStandIn()
    {
        File(".tidy-recycle-bin/abc/thing.zip", 3_000);
        var o = Scanner.Scan(CategoryKind.RecycleBin, Ctx());
        var item = Assert.Single(o.Items);
        Assert.Equal(CleanMode.Permanent, item.Mode);
        Assert.True(Safety.Allowed(item.Paths[0], CategoryKind.RecycleBin));
    }

    [Fact]
    public void RunningMatch()
    {
        var running = new HashSet<string> { "discord", "code", "spotify" };
        Assert.True(Scanner.IsRunning("Discord", running));
        Assert.True(Scanner.IsRunning("Spotify", running));
        Assert.False(Scanner.IsRunning("Slack", running));
        Assert.False(Scanner.IsRunning("go", new HashSet<string> { "go" }), "太短的名字不比");
    }
}

/// <summary>开发项目里的垃圾</summary>
public class ProjectJunkTests : FakeHome
{
    [Fact]
    public void FindsOnlyRealProjectFolders()
    {
        Text("Code/web/package.json", "{}");
        File("Code/web/node_modules/react/index.js", 40_000);
        File("Code/web/node_modules/react/node_modules/x/y.js");   // 里面的不再单独列
        File("Code/py/.venv/pyvenv.cfg");
        File("Code/py/.venv/Lib/big.pyd", 30_000);
        Text("Code/api/Api.csproj", "<Project/>");
        File("Code/api/bin/Debug/Api.dll", 30_000);
        File("Code/api/obj/project.assets.json", 30_000);
        File("Code/rust/Cargo.toml");
        File("Code/rust/target/debug/app.exe", 30_000);
        File("Documents/build/my-notes.txt");                     // 你自己叫 build 的文件夹, 不是项目
        File("Documents/bin/tool.exe");                           // 旁边没有 .csproj
        File("Documents/node_modules/x.js");                      // 旁边没有 package.json
        File("AppData/Local/x/node_modules/x.js"); Text("AppData/Local/x/package.json", "{}");
        File("Toolula/app/node_modules/x.js"); Text("Toolula/app/package.json", "{}");
        var o = Scanner.Scan(CategoryKind.Projects, Ctx());
        var paths = o.Items.Select(i => Env.Short(i.Paths[0]).Replace('\\', '/')).OrderBy(p => p, StringComparer.Ordinal).ToList();
        Assert.Equal(["~/Code/api/bin", "~/Code/api/obj", "~/Code/py/.venv", "~/Code/rust/target", "~/Code/web/node_modules"], paths);
        Assert.All(o.Items, i => Assert.True(Safety.Allowed(i.Paths[0], CategoryKind.Projects), i.Paths[0]));
    }

    [Fact]
    public void StaleProjectsSelectedRecentNot()
    {
        Text("Code/old/package.json", "{}");
        File("Code/old/node_modules/a.js", 20_000);
        System.IO.File.SetLastWriteTimeUtc(P("Code/old/package.json"), DaysAgo(90));
        Directory.SetLastWriteTimeUtc(P("Code/old"), DaysAgo(90));
        Text("Code/new/package.json", "{}");
        File("Code/new/node_modules/a.js", 20_000);
        var o = Scanner.Scan(CategoryKind.Projects, Ctx());
        var old = o.Items.Single(i => i.Paths[0].EndsWith(Path.Combine("old", "node_modules"), StringComparison.Ordinal));
        var recent = o.Items.Single(i => i.Paths[0].EndsWith(Path.Combine("new", "node_modules"), StringComparison.Ordinal));
        Assert.True(old.Selected);
        Assert.Null(old.Note);
        Assert.False(recent.Selected, "最近在用的项目不勾选");
        Assert.NotNull(recent.Note);
    }

    [Fact]
    public void SafetyRefusesSourceAndUnmatched()
    {
        Text("Code/web/package.json", "{}");
        File("Code/web/src/main.js");
        File("Code/web/node_modules/a.js");
        Assert.True(Safety.Allowed(P("Code/web/node_modules"), CategoryKind.Projects));
        Assert.False(Safety.Allowed(P("Code/web/src"), CategoryKind.Projects));
        Assert.False(Safety.Allowed(P("Code/web"), CategoryKind.Projects));
        File("Documents/build/x.txt");
        Assert.False(Safety.Allowed(P("Documents/build"), CategoryKind.Projects));
        Assert.Throws<TidyException>(() => Cleaner.Remove(P("Code/web/src"), CategoryKind.Projects, permanent: true));
        Assert.True(System.IO.File.Exists(P("Code/web/src/main.js")));
    }
}
