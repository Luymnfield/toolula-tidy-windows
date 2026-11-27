using System.Windows;
using System.Windows.Threading;

namespace Toolula.Tidy.App;

public partial class App : Application
{
    MainVm? vm;

    /// <summary>出错日志: %LOCALAPPDATA%\ToolulaTidy\crash.log</summary>
    static string CrashLog => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ToolulaTidy", "crash.log");

    static App()
    {
        // 在任何界面创建之前就挂上: 启动时 (包括读取界面文件时) 出的错也能记下来, 不会无声无息地退出
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Crash(e.ExceptionObject as Exception, fatal: true);
        TaskScheduler.UnobservedTaskException += (_, e) => { Log(e.Exception); e.SetObserved(); };
    }

    static void Log(Exception? e)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CrashLog)!);
            File.AppendAllText(CrashLog, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {Environment.OSVersion} {System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}\n{e}\n\n");
        }
        catch (Exception) { }
    }

    static void Crash(Exception? e, bool fatal)
    {
        Log(e);
        try
        {
            MessageBox.Show($"Toolula Tidy {(fatal ? "无法启动 / could not start" : "出错了 / error")}:\n\n{e?.GetBaseException().GetType().Name}: {e?.GetBaseException().Message}\n\n{CrashLog}",
                            "Toolula Tidy", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        catch (Exception) { }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnUnhandled;
        try { Start(e.Args); }
        catch (Exception ex)
        {
            Crash(ex, fatal: true);
            Shutdown(1);
        }
    }

    void Start(string[] args)
    {

        // 冒烟测试: ToolulaTidy.exe --smoke-test <输出文件>  (CI 用: 打开所有页面、所有语言, 在假个人文件夹里清理再撤销)
        int smoke = Array.IndexOf(args, "--smoke-test");
        if (smoke >= 0)
        {
            var output = smoke + 1 < args.Length ? args[smoke + 1] : Path.Combine(Path.GetTempPath(), "tidy-smoke.txt");
            SmokeTest.Run(this, output);
            return;
        }

        // 手动测试: --fake-home <文件夹>  把这个文件夹当成个人文件夹 (只接受系统临时文件夹里的)
        int fake = Array.IndexOf(args, "--fake-home");
        if (fake >= 0 && fake + 1 < args.Length)
        {
            var dir = Fs.Norm(args[fake + 1]);
            if (!Fs.IsInside(dir, Path.GetTempPath()))
            {
                MessageBox.Show("--fake-home 只能用系统临时文件夹里的文件夹");
                Shutdown(2);
                return;
            }
            Env.UseFakeHome(dir);
            global::Toolula.Tidy.Startup.UserBase = @"Software\ToolulaTidyFake\CurrentVersion";
            global::Toolula.Tidy.Startup.IncludeMachine = false;
        }

        Loc.SetLanguage(Settings.Load().Language);   // 先定语言, 电脑信息等文字一开始就用对的语言
        vm = new MainVm();
        ThemeManager.Apply(vm.Settings.Theme);
        var w = new MainWindow(vm);
        MainWindow = w;
        w.Show();
        _ = vm.Scan(Categories.Quick);
    }

    /// <summary>换语言: 用新语言重建窗口 (位置和大小不变), 已经扫描的结果重新整理</summary>
    public void ChangeLanguage(string code)
    {
        if (vm == null) return;
        vm.Settings.Language = code;
        vm.SaveSettings();
        Loc.SetLanguage(code);
        RebuildWindow();
        vm.Relocalize();
    }

    public void RebuildWindow()
    {
        if (vm == null || MainWindow is not MainWindow old) return;
        var w = new MainWindow(vm)
        {
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = old.Left, Top = old.Top, Width = old.Width, Height = old.Height, WindowState = old.WindowState,
        };
        MainWindow = w;
        w.Show();
        old.Close();
    }

    internal void AttachForSmokeTest(MainVm model) => vm = model;

    void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // 不让一个意外的错误把整个程序关掉: 记下来, 提示原因, 继续运行
        e.Handled = true;
        Log(e.Exception);
        if (MainVm.Instance == null) { Crash(e.Exception, fatal: true); Shutdown(1); return; }
        try { MainVm.Instance?.Report(Loc.T("出错了：%@", e.Exception.GetBaseException().Message)); }
        catch (Exception) { }
    }
}
