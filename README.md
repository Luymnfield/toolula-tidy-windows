# Toolula Tidy for Windows

安全、快速的 Windows 清理工具（WPF，.NET 10，Windows 10 / 11，x64 和 ARM64）。
和 Mac 版 Toolula Tidy 功能对应：先扫描给你看，确认了才清理；默认移到回收站，随时能撤销。

## 功能

- **清理**：应用缓存（含临时文件、显卡着色器缓存）、日志与崩溃报告、开发者缓存（npm / pip / NuGet / Gradle / Go…）、开发项目里的垃圾（node_modules、.venv、bin/obj、target…）、浏览器缓存（Chrome / Edge / Brave / Vivaldi / Opera / Firefox）、下载里的旧文件、回收站、大文件
- **卸载程序**：运行程序自带的卸载程序，再把它留在 AppData / ProgramData / 开始菜单 / 桌面上的东西一起移到回收站
- **启动项**：登录时自动运行的程序（注册表 Run 和启动文件夹），一键开关（和任务管理器用同一个开关）；程序已经不存在的可以删掉
- **重复文件**：先比大小，再比开头结尾，最后比完整内容（SHA-256）；每组至少留一份，开发项目里的文件默认不勾选
- **空间地图**：方块图显示个人文件夹或整个硬盘的空间占用，一层层点进去
- **内存**：内存使用率、最近 2 分钟的变化、占用最多的程序（可以退出 / 强制结束）
- **撤销**：每次清理、卸载残留、删除启动项都能放回原处（直接从回收站里放回原位置）
- **10 种语言**，跟随系统或在设置里自己选；白天 / 夜间模式

## 安全原则

- 普通权限运行，只动你个人文件夹里允许的位置；系统文件夹和 Program Files 不碰（卸载由程序自己的卸载程序完成）
- 删除前每一项都再检查一次位置；不进入链接和连接点
- 只在云端的 OneDrive 文件不会被读取（不会触发下载）
- 正在运行的程序的缓存自动取消勾选；下载、大文件、重复文件永远只移到回收站

## 编译和测试

需要 .NET 10 SDK。在 Windows 上：

```powershell
dotnet build ToolulaTidy.slnx -c Release
dotnet test tests/Tidy.Core.Tests
src/Tidy.App/bin/Release/net10.0-windows/ToolulaTidy.exe --smoke-test smoke.txt   # 冒烟测试: 所有页面、所有语言
```

在 Mac / Linux 上也能编译（`EnableWindowsTargeting`），并运行和系统无关的单元测试。

每次推送，GitHub Actions 会在 Windows 上编译、运行全部测试和冒烟测试，并打包出单文件的
`ToolulaTidy.exe`（x64 和 ARM64），在 Actions 页面的 Artifacts 里下载。

手动测试时可以用一个假的个人文件夹，不碰真实文件：

```powershell
ToolulaTidy.exe --fake-home %TEMP%\tidy-test
```

## 翻译

界面文字在代码里写成 `L("中文原文")`（XAML 里是 `{local:T 中文原文}`），翻译在 `Localization/translations.json`。
`python Localization/extract.py --check` 检查缺少的翻译。
