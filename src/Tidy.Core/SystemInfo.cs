using System.Runtime.Versioning;
using Microsoft.Win32;
using static Toolula.Tidy.Strings;

namespace Toolula.Tidy;

/// <summary>电脑的基本信息 (主页和左侧栏底部显示)</summary>
public sealed record MachineInfo(string Model, string Cpu, string Cores, string Gpu, string Os, ulong MemoryTotal, bool IsLaptop)
{
    public string MemoryText => Bytes.Format(MemoryTotal);
    /// <summary>左侧栏用的短名字 (例如 "Core i7-13700H")</summary>
    public string ShortCpu
    {
        get
        {
            var s = Cpu.Replace("(R)", "").Replace("(TM)", "").Replace("(tm)", "").Replace(" CPU", "")
                       .Replace("Intel ", "").Replace("AMD ", "").Replace("Qualcomm ", "").Replace("Snapdragon(R) ", "Snapdragon ");
            var at = s.IndexOf(" @", StringComparison.Ordinal);
            if (at > 0) s = s[..at];
            s = string.Join(' ', s.Split(' ', StringSplitOptions.RemoveEmptyEntries));
            return s.Length > 24 ? s[..24] : s;
        }
    }
}

public sealed record DiskUsage(string Name, long Total, long Free, string Root = "")
{
    /// <summary>快满了 (用了 90% 以上)</summary>
    public bool AlmostFull => UsedFraction >= 0.9;
    public long Used => Total - Free;
    public double UsedFraction => Total == 0 ? 0 : (double)Used / Total;
}

public static class SystemInfo
{
    public static MachineInfo Read()
    {
        var mem = MemoryInfo.Read().Total;
        if (!OperatingSystem.IsWindows())
            return new MachineInfo(Environment.MachineName, "CPU", L("%@ 核 CPU", Environment.ProcessorCount), "", Environment.OSVersion.ToString(), mem, false);
        return ReadWindows(mem);
    }

    [SupportedOSPlatform("windows")]
    static MachineInfo ReadWindows(ulong mem)
    {
        string Get(string key, string name)
        {
            try
            {
                using var k = Registry.LocalMachine.OpenSubKey(key);
                return (k?.GetValue(name) as string)?.Trim() ?? "";
            }
            catch (Exception) { return ""; }
        }
        var cpu = Get(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString");
        var maker = Get(@"HARDWARE\DESCRIPTION\System\BIOS", "SystemManufacturer");
        var product = Get(@"HARDWARE\DESCRIPTION\System\BIOS", "SystemProductName");
        string[] junk = ["To be filled by O.E.M.", "System Product Name", "Default string", "System manufacturer"];
        var model = string.Join(' ', new[] { maker, product }.Where(s => s.Length > 0 && !junk.Contains(s)).Distinct());
        if (model.Length == 0) model = Environment.MachineName;

        var os = Get(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "ProductName");
        var display = Get(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "DisplayVersion");
        var build = Get(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuild");
        // Windows 11 的注册表里还写着 "Windows 10"
        if (int.TryParse(build, out var b) && b >= 22000) os = os.Replace("Windows 10", "Windows 11");
        if (display.Length > 0) os += " " + display;

        string gpu = "";
        for (int i = 0; i < 6 && gpu.Length == 0; i++)
        {
            var desc = Get($@"SYSTEM\CurrentControlSet\Control\Class\{{4d36e968-e325-11ce-bfc1-08002be10318}}\{i:0000}", "DriverDesc");
            if (desc.Length > 0 && !desc.Contains("Basic", StringComparison.OrdinalIgnoreCase) && !desc.Contains("Remote", StringComparison.OrdinalIgnoreCase)) gpu = desc;
        }

        bool laptop = Native.GetSystemPowerStatus(out var ps) && ps.BatteryFlag != 128 && ps.BatteryFlag != 255;
        return new MachineInfo(model, cpu.Length > 0 ? cpu : "CPU", L("%@ 线程", Environment.ProcessorCount), gpu, os, mem, laptop);
    }

    /// <summary>系统盘的空间</summary>
    public static DiskUsage? SystemDisk()
    {
        try
        {
            var root = Path.GetPathRoot(Environment.SystemDirectory);
            if (string.IsNullOrEmpty(root)) root = Path.GetPathRoot(Env.UserProfile) ?? "/";
            return Usage(new DriveInfo(root));
        }
        catch (Exception) { return null; }
    }

    /// <summary>所有本机硬盘和插着的 U 盘 / 移动硬盘 (系统盘在最前面). 网络盘和光驱不算</summary>
    public static List<DiskUsage> AllDisks()
    {
        var list = new List<DiskUsage>();
        var sys = SystemDisk();
        if (sys != null) list.Add(sys);
        if (!OperatingSystem.IsWindows()) return list;
        foreach (var d in DriveInfo.GetDrives())
        {
            try
            {
                if (!d.IsReady || d.DriveType is not (DriveType.Fixed or DriveType.Removable)) continue;
                if (sys != null && Fs.SamePath(d.RootDirectory.FullName, sys.Root)) continue;
                if (Usage(d) is { Total: > 0 } u) list.Add(u);
            }
            catch (Exception) { }
        }
        return list;
    }

    /// <summary>路径所在的盘 (找不到返回 null)</summary>
    public static DiskUsage? DiskOf(string path)
    {
        try
        {
            var root = Path.GetPathRoot(path);
            return string.IsNullOrEmpty(root) ? null : Usage(new DriveInfo(root));
        }
        catch (Exception) { return null; }
    }

    static DiskUsage? Usage(DriveInfo d)
    {
        try
        {
            var name = d.Name.TrimEnd('\\');
            var label = OperatingSystem.IsWindows() && !string.IsNullOrEmpty(d.VolumeLabel) ? $"{d.VolumeLabel} ({name})" : name;
            return new DiskUsage(label, d.TotalSize, d.AvailableFreeSpace, d.RootDirectory.FullName);
        }
        catch (Exception) { return null; }
    }
}
