using System.Text.Json;

namespace Toolula.Tidy;

/// <summary>设置 (存在 %LOCALAPPDATA%\ToolulaTidy\settings.json)</summary>
public sealed class Settings
{
    public string Language { get; set; } = Loc.System;
    /// <summary>system / light / dark</summary>
    public string Theme { get; set; } = "system";
    /// <summary>清理时直接删除 (不经过回收站). 你自己的文件永远只移到回收站</summary>
    public bool DeleteDirectly { get; set; }
    public int LargeThresholdMB { get; set; } = 500;
    public int DownloadsDays { get; set; } = 90;
    public int DuplicateMinSizeMB { get; set; } = 1;
    /// <summary>显示桌面悬浮窗 (内存球)</summary>
    public bool ShowFloat { get; set; }
    /// <summary>悬浮窗位置 (与 DPI 无关的单位); 没有记录时放在主屏幕右侧</summary>
    public double? FloatLeft { get; set; }
    public double? FloatTop { get; set; }

    static string FilePath => Path.Combine(Env.AppDataDir, "settings.json");

    public static Settings Load() => Json.Read<Settings>(FilePath) ?? new Settings();
    public void Save() => Json.Write(FilePath, this);
}

/// <summary>清理记录 (最多 50 条)</summary>
public static class History
{
    static string FilePath => Path.Combine(Env.AppDataDir, "history.json");

    public static List<CleanRecord> Load() => Json.Read<List<CleanRecord>>(FilePath) ?? [];

    public static void Save(List<CleanRecord> records) => Json.Write(FilePath, records.Take(50).ToList());
}

static class Json
{
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static T? Read<T>(string path) where T : class
    {
        try { return File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options) : null; }
        catch (Exception) { return null; }
    }

    public static void Write<T>(string path, T value)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(value, Options));
            File.Move(tmp, path, overwrite: true);
        }
        catch (Exception) { }
    }
}
