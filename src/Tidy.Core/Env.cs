namespace Toolula.Tidy;

/// <summary>
/// 个人文件夹和各个常用位置. 测试时用 <see cref="UseFakeHome"/> 换成一个临时文件夹, 这样测试永远不会碰到真实文件.
/// </summary>
public static class Env
{
    public static string UserProfile { get; private set; } = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    public static string LocalAppData { get; private set; } = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    public static string RoamingAppData { get; private set; } = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    public static string ProgramData { get; private set; } = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
    public static string Temp { get; private set; } = Path.GetTempPath().TrimEnd('\\', '/');
    public static string Downloads { get; private set; } = DefaultDownloads();
    public static string Desktop { get; private set; } = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    public static string StartMenuPrograms { get; private set; } = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
    public static string CommonStartMenuPrograms { get; private set; } = Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms);
    public static string StartupFolder { get; private set; } = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
    public static string CommonStartupFolder { get; private set; } = Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup);

    /// <summary>LocalLow (浏览器插件、Unity 游戏等的数据)</summary>
    public static string LocalLow => Path.Combine(UserProfile, "AppData", "LocalLow");
    public static string AppDataRoot => Path.Combine(UserProfile, "AppData");

    /// <summary>本程序自己的数据 (设置、清理记录)</summary>
    public static string AppDataDir => Path.Combine(LocalAppData, "ToolulaTidy");

    /// <summary>在用假个人文件夹 (测试 / 冒烟测试)</summary>
    public static bool IsFake { get; private set; }

    public static bool IsWindows => OperatingSystem.IsWindows();

    public static void UseFakeHome(string root)
    {
        root = Path.GetFullPath(root).TrimEnd('\\', '/');
        UserProfile = root;
        LocalAppData = Path.Combine(root, "AppData", "Local");
        RoamingAppData = Path.Combine(root, "AppData", "Roaming");
        ProgramData = Path.Combine(root, "ProgramData");
        Temp = Path.Combine(LocalAppData, "Temp");
        Downloads = Path.Combine(root, "Downloads");
        Desktop = Path.Combine(root, "Desktop");
        StartMenuPrograms = Path.Combine(RoamingAppData, "Microsoft", "Windows", "Start Menu", "Programs");
        CommonStartMenuPrograms = Path.Combine(ProgramData, "Microsoft", "Windows", "Start Menu", "Programs");
        StartupFolder = Path.Combine(StartMenuPrograms, "Startup");
        CommonStartupFolder = Path.Combine(CommonStartMenuPrograms, "StartUp");
        IsFake = true;
    }

    static string DefaultDownloads()
    {
        if (OperatingSystem.IsWindows())
        {
            var p = Native.KnownFolder(new Guid("374DE290-123F-4565-9164-39C4925E467B"));
            if (!string.IsNullOrEmpty(p)) return p;
        }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    }

    /// <summary>显示用: 个人文件夹开头的路径缩短成 ~\…</summary>
    public static string Short(string path) =>
        Fs.IsInside(path, UserProfile) ? "~" + path[UserProfile.Length..] : path;
}
