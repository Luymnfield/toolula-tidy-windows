# Toolula Tidy for Windows

A safe, fast cleaner for Windows (WPF, .NET 10, Windows 10 / 11, x64 and ARM64).
It matches the Mac version of Toolula Tidy: it scans first and shows you everything; nothing is removed until you confirm. Items go to the Recycle Bin by default and every clean-up can be undone.

## Features

- **Clean**: app caches (including temporary files and GPU shader caches), logs and crash reports, developer caches (npm / pip / NuGet / Gradle / Go…), dev project junk (`node_modules`, `.venv`, `bin/obj`, `target`…), browser caches (Chrome / Edge / Brave / Vivaldi / Opera / Firefox), old files in Downloads, Recycle Bin, large files
- **Uninstall programs**: runs the program's own uninstaller, then moves what it left behind in AppData / ProgramData / the Start menu / the desktop to the Recycle Bin
- **Startup items**: programs that run at sign-in (registry Run keys and the Startup folder), with an on/off switch (the same switch Task Manager uses); items whose program no longer exists can be removed
- **Duplicate files**: compares size first, then the beginning and end, then the full content (SHA-256); at least one copy per group is always kept; files inside dev projects are unchecked by default
- **Space map**: a treemap of your user folder or a whole drive; click into folders level by level
- **Memory**: memory usage, the last 2 minutes of history, and the programs using the most (can be closed or ended)
- **Undo**: every clean-up, leftover removal and startup-item removal can be put back (restored from the Recycle Bin to its original location)
- **10 languages**: follows the system language or choose one in Settings; light and dark mode

## Safety

- Runs with normal (non-administrator) rights and only touches allowed locations in your user folder; never system folders or Program Files (uninstalling is done by the program's own uninstaller)
- Every item's location is checked again right before it is removed; symbolic links and junctions are never followed
- OneDrive files that exist only in the cloud are never read (so they are not downloaded)
- Caches of running programs are unchecked automatically; Downloads, large files and duplicates are only ever moved to the Recycle Bin

## Build and test

Requires the .NET 10 SDK. On Windows:

```powershell
dotnet build ToolulaTidy.slnx -c Release
dotnet test tests/Tidy.Core.Tests
src/Tidy.App/bin/Release/net10.0-windows/ToolulaTidy.exe --smoke-test smoke.txt   # smoke test: every page, every language
```

It also builds on macOS / Linux (`EnableWindowsTargeting`), where the platform-independent unit tests can run too.

On every push, GitHub Actions builds the app on Windows, runs all tests and the smoke test, and produces single-file
`ToolulaTidy.exe` builds (x64 and ARM64) that you can download from the Artifacts section of the Actions page.

For manual testing you can use a fake user folder so your real files are never touched:

```powershell
ToolulaTidy.exe --fake-home %TEMP%\tidy-test
```

## Translations

UI text is written in the code as `L("<source text>")` (in XAML: `{local:T <source text>}`). The source text (Simplified Chinese) is used as the key, and translations into the other languages live in `Localization/translations.json`.
`python Localization/extract.py --check` reports missing translations.
