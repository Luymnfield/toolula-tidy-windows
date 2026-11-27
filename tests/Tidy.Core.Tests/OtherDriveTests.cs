namespace Toolula.Tidy.Tests;

/// <summary>其他本机硬盘 (D:、E:…): 用一个临时文件夹当作「另一块硬盘的根目录」, 不碰真实的盘</summary>
public class OtherDriveTests : FakeHome
{
    readonly string drive;

    public OtherDriveTests()
    {
        drive = Fs.Norm(Path.Combine(Path.GetTempPath(), "TidyDrive-" + Guid.NewGuid().ToString("N")[..10]));
        Directory.CreateDirectory(drive);
        Safety.OtherDriveRoots = () => [drive + Path.DirectorySeparatorChar];
    }

    string D(string rel, int bytes = 1000)
    {
        var p = Path.Combine(drive, rel.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        var data = new byte[bytes];
        for (int i = 0; i < bytes; i++) data[i] = (byte)(i * 31 + 7);
        System.IO.File.WriteAllBytes(p, data);
        return p;
    }

    void Done()
    {
        Safety.OtherDriveRoots = () => [];
        try { Fs.DeleteTree(drive); } catch (Exception) { }
    }

    [Fact]
    public void AllowsOwnFilesButNotSystemPlaces()
    {
        try
        {
            var photo = D("Photos/2025/a.jpg");
            D("Windows/System32/x.dll");
            D("Program Files/App/app.exe");
            D("$Recycle.Bin/S-1-5/x");
            D("pagefile.sys");
            Assert.True(Safety.IsUserFile(photo));
            Assert.True(Safety.IsUserFile(Path.Combine(drive, "Photos")), "第一层你自己的文件夹可以移到回收站");
            Assert.True(Safety.Allowed(photo, CategoryKind.LargeFiles));
            Assert.False(Safety.IsUserFile(drive), "盘的根目录本身不能删");
            Assert.False(Safety.IsUserFile(Path.Combine(drive, "Windows", "System32", "x.dll")));
            Assert.False(Safety.IsUserFile(Path.Combine(drive, "Program Files", "App", "app.exe")));
            Assert.False(Safety.IsUserFile(Path.Combine(drive, "$Recycle.Bin", "S-1-5", "x")));
            Assert.False(Safety.IsUserFile(Path.Combine(drive, "pagefile.sys")));
            Assert.False(Safety.Allowed(photo, CategoryKind.AppCaches), "其他盘只用于大文件 / 重复文件 / 空间地图");
        }
        finally { Done(); }
    }

    [WindowsFact]
    public void SkipsSystemFoldersAndJunctions()
    {
        try
        {
            var sys = Path.Combine(drive, "OemData");
            D("OemData/x.bin");
            System.IO.File.SetAttributes(sys, FileAttributes.Directory | FileAttributes.System);
            Assert.False(Safety.IsUserFile(Path.Combine(sys, "x.bin")), "系统属性的文件夹不碰");
            System.IO.File.SetAttributes(sys, FileAttributes.Directory);

            // 连接点: 指到个人文件夹以外的地方
            var target = Path.Combine(Path.GetTempPath(), "TidyJunctionTarget-" + Guid.NewGuid().ToString("N")[..8]);
            Directory.CreateDirectory(target);
            System.IO.File.WriteAllText(Path.Combine(target, "keep.txt"), "x");
            var link = Path.Combine(drive, "Data", "Link");
            Directory.CreateDirectory(Path.GetDirectoryName(link)!);
            var mk = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"")
            { CreateNoWindow = true, UseShellExecute = false })!;
            mk.WaitForExit();
            try
            {
                Assert.True(Directory.Exists(Path.Combine(link)));
                Assert.False(Safety.IsUserFile(Path.Combine(link, "keep.txt")), "不经过连接点");
            }
            finally
            {
                Directory.Delete(link);   // 只删连接点本身
                Fs.DeleteTree(target);
            }
        }
        finally { Done(); }
    }

    [Fact]
    public void LargeFilesAndDuplicatesIncludeOtherDrives()
    {
        try
        {
            var big = D("Videos/movie.mkv", 1_200_000);
            D("Program Files/Game/data.pak", 1_200_000);
            File("Documents/movie copy.mkv", 1_200_000);

            var roots = Scanner.UserDataRoots();
            Assert.Contains(roots, r => Fs.SamePath(r, Path.Combine(drive, "Videos")));
            Assert.DoesNotContain(roots, r => Fs.SamePath(r, Path.Combine(drive, "Program Files")));

            var o = Scanner.Scan(CategoryKind.LargeFiles, Ctx());
            Assert.Contains(o.Items, i => Fs.SamePath(i.Paths[0], big));
            Assert.DoesNotContain(o.Items, i => i.Paths[0].Contains("Program Files"));

            var g = Assert.Single(Duplicates.Find(1_000_000));
            Assert.Equal(2, g.Files.Count);
        }
        finally { Done(); }
    }

    /// <summary>
    /// 在一块真实的其他硬盘上: 移到那块盘自己的回收站, 再撤销放回. 平时跳过;
    /// 手动运行: $env:TIDY_REAL_DRIVE = "E:\"; dotnet test --filter RealDrive
    /// (只动它自己建的 TidyTest-… 文件夹, 结束时删掉)
    /// </summary>
    [Fact]
    public void RealDriveRecycleAndUndo()
    {
        var real = Environment.GetEnvironmentVariable("TIDY_REAL_DRIVE");
        if (!OperatingSystem.IsWindows() || string.IsNullOrEmpty(real)) { Done(); return; }
        Safety.OtherDriveRoots = () => [real];
        var dir = Path.Combine(real, "TidyTest-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var f = Path.Combine(dir, "sample.bin");
            Directory.CreateDirectory(dir);
            System.IO.File.WriteAllBytes(f, new byte[300_000]);
            Assert.True(Safety.Allowed(f, CategoryKind.LargeFiles));
            var to = RecycleBin.Recycle(f);
            Assert.False(System.IO.File.Exists(f));
            Assert.NotNull(to);
            Assert.StartsWith(Path.Combine(real, "$Recycle.Bin"), to, StringComparison.OrdinalIgnoreCase);
            var (restored, failures) = RecycleBin.Restore([new Move(f, to!)]);
            Assert.Equal(1, restored);
            Assert.Empty(failures);
            Assert.True(System.IO.File.Exists(f));
        }
        finally
        {
            try { Fs.DeleteTree(dir); } catch (Exception) { }
            Done();
        }
    }

    [Fact]
    public void DriveRootPaths()
    {
        try
        {
            var root = Path.GetPathRoot(Path.GetTempPath())!;
            Assert.True(Fs.IsInside(Path.Combine(root, "a"), root));
            Assert.False(Fs.IsInside(root, root));
            Assert.Equal(2, Fs.Depth(Path.Combine(root, "a", "b"), root));
        }
        finally { Done(); }
    }
}
