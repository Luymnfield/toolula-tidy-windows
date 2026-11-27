using System.Diagnostics;
using System.Runtime.Versioning;
using Microsoft.Win32;
using static Toolula.Tidy.Strings;

namespace Toolula.Tidy;

public enum StartupSource { UserRun, MachineRun, MachineRun32, UserFolder, CommonFolder }

/// <summary>一个登录时自动启动的程序</summary>
public sealed class StartupEntry : ObservableObject
{
    public required StartupSource Source { get; init; }
    /// <summary>注册表值的名字, 或启动文件夹里的文件名</summary>
    public required string ValueName { get; init; }
    public required string Command { get; init; }
    public string? Program { get; init; }
    /// <summary>启动文件夹里的快捷方式文件 (注册表项没有)</summary>
    public string? FilePath { get; init; }
    public required string Name { get; init; }
    public string Publisher { get; init; } = "";
    public bool ProgramMissing { get; init; }

    bool enabled;
    public bool Enabled { get => enabled; set => Set(ref enabled, value); }
    bool running;
    public bool Running { get => running; set => Set(ref running, value); }
    bool busy;
    public bool Busy { get => busy; set => Set(ref busy, value); }

    public string Id => $"{Source}:{ValueName}";
    /// <summary>只有你自己的启动项能开关 (所有用户的要管理员权限)</summary>
    public bool CanToggle => Source is StartupSource.UserRun or StartupSource.UserFolder;
    public bool IsLocked => !CanToggle;
    /// <summary>程序已经不存在的你自己的启动项可以删掉</summary>
    public bool CanRemove => CanToggle && ProgramMissing;
    public bool ForAllUsers => !CanToggle;
    public string Detail => Program != null ? $"{ValueName} · {Program}" : $"{ValueName} · {Command}";
    public string? IconSource => Program != null && File.Exists(Program) ? Program : FilePath;
}

public static class Startup
{
    /// <summary>注册表里 CurrentVersion 的位置 (测试时换成一个测试用的键, 不改真实的启动项)</summary>
    public static string UserBase { get; set; } = @"Software\Microsoft\Windows\CurrentVersion";
    /// <summary>是否读所有用户的启动项 (测试时关掉)</summary>
    public static bool IncludeMachine { get; set; } = true;

    const string MachineBase = @"SOFTWARE\Microsoft\Windows\CurrentVersion";

    public static List<StartupEntry> List()
    {
        if (!OperatingSystem.IsWindows()) return [];
        return ListWindows();
    }

    [SupportedOSPlatform("windows")]
    static List<StartupEntry> ListWindows()
    {
        var list = new List<StartupEntry>();
        ReadRun(list, Registry.CurrentUser, UserBase, StartupSource.UserRun, "Run");
        if (IncludeMachine)
        {
            ReadRun(list, RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64), MachineBase, StartupSource.MachineRun, "Run");
            ReadRun(list, RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32), MachineBase, StartupSource.MachineRun32, "Run32");
        }
        ReadFolder(list, Env.StartupFolder, StartupSource.UserFolder);
        if (IncludeMachine) ReadFolder(list, Env.CommonStartupFolder, StartupSource.CommonFolder);

        var running = RunningPaths();
        foreach (var e in list) e.Running = e.Program != null && running.Contains(e.Program);
        return list.OrderBy(e => e.ForAllUsers).ThenBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    [SupportedOSPlatform("windows")]
    static void ReadRun(List<StartupEntry> list, RegistryKey root, string baseKey, StartupSource source, string approvedName)
    {
        try
        {
            using var k = root.OpenSubKey(baseKey + @"\Run");
            if (k == null) return;
            var approvedRoot = source == StartupSource.UserRun ? Registry.CurrentUser : RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            var approvedBase = source == StartupSource.UserRun ? UserBase : MachineBase;
            foreach (var name in k.GetValueNames())
            {
                if (string.IsNullOrEmpty(name)) continue;
                if (k.GetValue(name) is not string cmd || cmd.Trim().Length == 0) continue;
                var program = ParseProgram(cmd);
                list.Add(new StartupEntry
                {
                    Source = source, ValueName = name, Command = cmd, Program = program,
                    Name = DisplayName(program, name), Publisher = Publisher(program),
                    ProgramMissing = program != null && Path.IsPathRooted(program) && !File.Exists(program),
                    Enabled = IsEnabled(ReadApproved(approvedRoot, approvedBase, approvedName, name)),
                });
            }
        }
        catch (Exception) { }
    }

    [SupportedOSPlatform("windows")]
    static void ReadFolder(List<StartupEntry> list, string folder, StartupSource source)
    {
        var root = source == StartupSource.UserFolder ? Registry.CurrentUser : RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        var baseKey = source == StartupSource.UserFolder ? UserBase : MachineBase;
        foreach (var f in Fs.Children(folder))
        {
            var file = Path.GetFileName(f);
            if (string.Equals(file, "desktop.ini", Fs.Cmp) || Directory.Exists(f)) continue;
            string? target = string.Equals(Path.GetExtension(f), ".lnk", Fs.Cmp) ? ShortcutTarget(f) : f;
            list.Add(new StartupEntry
            {
                Source = source, ValueName = file, Command = target ?? f, Program = target, FilePath = f,
                Name = DisplayName(target, Path.GetFileNameWithoutExtension(f)), Publisher = Publisher(target),
                ProgramMissing = target != null && Path.IsPathRooted(target) && !File.Exists(target) && !Directory.Exists(target),
                Enabled = IsEnabled(ReadApproved(root, baseKey, "StartupFolder", file)),
            });
        }
    }

    [SupportedOSPlatform("windows")]
    static string? ShortcutTarget(string lnk)
    {
        try
        {
            var t = Type.GetTypeFromProgID("WScript.Shell");
            if (t == null) return null;
            dynamic shell = Activator.CreateInstance(t)!;
            dynamic sc = shell.CreateShortcut(lnk);
            string target = sc.TargetPath;
            return string.IsNullOrWhiteSpace(target) ? null : target;
        }
        catch (Exception) { return null; }
    }

    [SupportedOSPlatform("windows")]
    static byte[]? ReadApproved(RegistryKey root, string baseKey, string sub, string name)
    {
        try
        {
            using var k = root.OpenSubKey($@"{baseKey}\Explorer\StartupApproved\{sub}");
            return k?.GetValue(name) as byte[];
        }
        catch (Exception) { return null; }
    }

    /// <summary>StartupApproved 里的值: 第一个字节是偶数 (02 / 06) 表示开启, 奇数 (03 / 01 / 07) 表示关掉. 没有记录也算开启</summary>
    public static bool IsEnabled(byte[]? approved) => approved == null || approved.Length == 0 || (approved[0] & 1) == 0;

    /// <summary>和任务管理器写的格式一样: 4 个字节的状态 + 8 个字节的时间</summary>
    public static byte[] ApprovedValue(bool enabled, DateTime nowUtc)
    {
        var b = new byte[12];
        b[0] = enabled ? (byte)2 : (byte)3;
        if (!enabled) BitConverter.GetBytes(nowUtc.ToFileTimeUtc()).CopyTo(b, 4);
        return b;
    }

    /// <summary>命令行里的程序路径 (展开 %环境变量%)</summary>
    public static string? ParseProgram(string command)
    {
        var expanded = Environment.ExpandEnvironmentVariables(command.Trim());
        if (expanded.Length == 0) return null;
        var (file, _) = Uninstaller.ParseCommand(expanded);
        return file.Length == 0 ? null : file;
    }

    static string DisplayName(string? program, string fallback)
    {
        if (program == null || !File.Exists(program)) return fallback;
        try
        {
            var v = FileVersionInfo.GetVersionInfo(program);
            if (!string.IsNullOrWhiteSpace(v.FileDescription)) return v.FileDescription.Trim();
            if (!string.IsNullOrWhiteSpace(v.ProductName)) return v.ProductName.Trim();
        }
        catch (Exception) { }
        return fallback;
    }

    static string Publisher(string? program)
    {
        if (program == null || !File.Exists(program)) return "";
        try { return FileVersionInfo.GetVersionInfo(program).CompanyName?.Trim() ?? ""; }
        catch (Exception) { return ""; }
    }

    [SupportedOSPlatform("windows")]
    static HashSet<string> RunningPaths()
    {
        var set = new HashSet<string>(Fs.PathComparer);
        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                try { if (Native.ProcessPath(p.Id) is { } path) set.Add(path); } catch (Exception) { }
            }
        }
        return set;
    }

    /// <summary>打开 / 关掉 (只对你自己的启动项). 返回出错原因</summary>
    public static string? SetEnabled(StartupEntry e, bool on)
    {
        if (!e.CanToggle) return L("需要管理员权限");
        if (!OperatingSystem.IsWindows()) return L("只支持 Windows");
        return SetEnabledWindows(e, on);
    }

    [SupportedOSPlatform("windows")]
    static string? SetEnabledWindows(StartupEntry e, bool on)
    {
        try
        {
            var sub = e.Source == StartupSource.UserFolder ? "StartupFolder" : "Run";
            using var k = Registry.CurrentUser.CreateSubKey($@"{UserBase}\Explorer\StartupApproved\{sub}", writable: true);
            k.SetValue(e.ValueName, ApprovedValue(on, DateTime.UtcNow), RegistryValueKind.Binary);
            e.Enabled = on;
            return null;
        }
        catch (Exception ex) { return Safety.Reason(ex); }
    }

    /// <summary>删除一个 (程序已经不存在的) 启动项. 注册表里的先备份, 快捷方式移到回收站 — 都能撤销</summary>
    public static (List<Move> Moves, List<RegBackup> Backups, string? Error) Remove(StartupEntry e)
    {
        if (!e.CanToggle) return ([], [], L("需要管理员权限"));
        if (!OperatingSystem.IsWindows()) return ([], [], L("只支持 Windows"));
        return RemoveWindows(e);
    }

    [SupportedOSPlatform("windows")]
    static (List<Move>, List<RegBackup>, string?) RemoveWindows(StartupEntry e)
    {
        try
        {
            if (e.Source == StartupSource.UserFolder && e.FilePath != null)
            {
                if (!Fs.IsInside(e.FilePath, Env.StartupFolder)) return ([], [], L("不在允许清理的位置：%@", e.FilePath));
                var to = RecycleBin.Recycle(e.FilePath);
                DeleteApproved("StartupFolder", e.ValueName);
                return (to != null ? [new Move(e.FilePath, to)] : [], [], null);
            }
            using var k = Registry.CurrentUser.OpenSubKey(UserBase + @"\Run", writable: true);
            if (k == null) return ([], [], L("文件已经不存在了"));
            var kind = k.GetValueKind(e.ValueName);
            var data = k.GetValue(e.ValueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string ?? e.Command;
            var backup = new RegBackup("HKCU", UserBase + @"\Run", e.ValueName, kind.ToString(), data);
            k.DeleteValue(e.ValueName, throwOnMissingValue: false);
            DeleteApproved("Run", e.ValueName);
            return ([], [backup], null);
        }
        catch (Exception ex) { return ([], [], Safety.Reason(ex)); }
    }

    [SupportedOSPlatform("windows")]
    static void DeleteApproved(string sub, string name)
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey($@"{UserBase}\Explorer\StartupApproved\{sub}", writable: true);
            k?.DeleteValue(name, throwOnMissingValue: false);
        }
        catch (Exception) { }
    }

    /// <summary>撤销: 把删掉的注册表值写回去</summary>
    public static List<Failure> RestoreRegistry(IEnumerable<RegBackup> backups)
    {
        var failures = new List<Failure>();
        if (!OperatingSystem.IsWindows()) return failures;
        foreach (var b in backups)
        {
            try { RestoreOne(b); }
            catch (Exception e) { failures.Add(new Failure(b.Name, Safety.Reason(e))); }
        }
        return failures;
    }

    [SupportedOSPlatform("windows")]
    static void RestoreOne(RegBackup b)
    {
        if (b.Hive != "HKCU") throw new TidyException(L("需要管理员权限"));
        using var k = Registry.CurrentUser.CreateSubKey(b.Key, writable: true);
        if (k.GetValue(b.Name) != null) throw new TidyException(L("原来的位置已经有同名的东西（可能已经重新生成）"));
        var kind = Enum.TryParse<RegistryValueKind>(b.Kind, out var kk) && kk == RegistryValueKind.ExpandString
            ? RegistryValueKind.ExpandString : RegistryValueKind.String;
        k.SetValue(b.Name, b.Data, kind);
    }

    public static void OpenTaskManagerStartup()
    {
        try { Process.Start(new ProcessStartInfo("taskmgr.exe", "/0 /startup") { UseShellExecute = true }); }
        catch (Exception) { }
    }
}
