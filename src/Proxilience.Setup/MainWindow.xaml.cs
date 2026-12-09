using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Proxilience.Shared;

namespace Proxilience.Setup;

public partial class MainWindow : Window
{
    private const string AppVersion = "1.5.0";
    private const int TotalSteps = 4;
    private int _step;
    private string _installDir = string.Empty;
    private bool _syncingLang;

    public MainWindow()
    {
        InitializeComponent();
        Loc.Set("en");
        PathBox.Text = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs",
            "Proxilience");

        LanguageList.ItemsSource = Loc.Languages;
        _syncingLang = true;
        LanguageList.SelectedItem = Loc.Languages[0];
        _syncingLang = false;

        ApplyLocalization();
        ShowStep(0);
    }

    private void LanguageList_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingLang || LanguageList.SelectedItem is not Loc.Lang lang)
        {
            return;
        }

        Loc.Set(lang.Code);
        ApplyLocalization();
        ShowStep(_step);
    }

    private void ShowStep(int step)
    {
        _step = step;
        PageLanguage.Visibility = step == 0 ? Visibility.Visible : Visibility.Collapsed;
        PageWelcome.Visibility = step == 1 ? Visibility.Visible : Visibility.Collapsed;
        PageOptions.Visibility = step == 2 ? Visibility.Visible : Visibility.Collapsed;
        PageInstall.Visibility = step == 3 ? Visibility.Visible : Visibility.Collapsed;

        BackButton.Visibility = step is > 0 and < 3 ? Visibility.Visible : Visibility.Collapsed;
        StepLabel.Text = string.Format(Loc.T("setup.step"), step + 1, TotalSteps);
        NextButton.Content = step switch
        {
            0 or 1 => Loc.T("setup.next"),
            2 => Loc.T("setup.install"),
            _ => Loc.T("setup.finish")
        };
        HeaderSub.Text = step == 3 && Progress.Value >= 100
            ? Loc.T("setup.header.done")
            : Loc.T("setup.header.wizard");
        NextButton.IsEnabled = true;
    }

    private void ApplyLocalization()
    {
        Title = "Proxilience Setup";
        BackButton.Content = Loc.T("setup.back");
        LangTitle.Text = Loc.T("setup.lang.title");
        LangSubtitle.Text = Loc.T("setup.lang.subtitle");
        LangHint.Text = Loc.T("setup.lang.hint");
        WelcomeTitle.Text = Loc.T("setup.welcome.title");
        WelcomeBody.Text = Loc.T("setup.welcome.body");
        WelcomeInside.Text = Loc.T("setup.welcome.inside");
        WelcomeBullets.Text = Loc.T("setup.welcome.bullets");
        WelcomeAdmin.Text = Loc.T("setup.welcome.admin");
        OptionsTitle.Text = Loc.T("setup.options.title");
        OptionsFolder.Text = Loc.T("setup.options.folder");
        BrowseButton.Content = Loc.T("setup.options.browse");
        DesktopShortcut.Content = Loc.T("setup.options.desktop");
        StartMenuShortcut.Content = Loc.T("setup.options.start");
        LaunchAfter.Content = Loc.T("setup.options.launch");
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (_step > 0)
        {
            ShowStep(_step - 1);
        }
    }

    private async void Next_Click(object sender, RoutedEventArgs e)
    {
        if (_step == 0)
        {
            if (LanguageList.SelectedItem is Loc.Lang lang)
            {
                Loc.Set(lang.Code);
            }

            ApplyLocalization();
            ShowStep(1);
            return;
        }

        if (_step == 1)
        {
            ShowStep(2);
            return;
        }

        if (_step == 2)
        {
            NextButton.IsEnabled = false;
            BackButton.Visibility = Visibility.Collapsed;
            ShowStep(3);
            await RunInstallAsync();
            return;
        }

        if (LaunchAfter.IsChecked == true && !string.IsNullOrWhiteSpace(_installDir))
        {
            var exe = Path.Combine(_installDir, "Proxilience.exe");
            if (File.Exists(exe))
            {
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = exe,
                        WorkingDirectory = _installDir,
                        UseShellExecute = true,
                        Verb = "runas"
                    });
                }
                catch
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = exe,
                        WorkingDirectory = _installDir,
                        UseShellExecute = true
                    });
                }
            }
        }

        Close();
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = Loc.T("setup.options.folder"),
            InitialDirectory = PathBox.Text
        };
        if (dialog.ShowDialog(this) == true && !string.IsNullOrWhiteSpace(dialog.FolderName))
        {
            PathBox.Text = Path.Combine(dialog.FolderName, "Proxilience");
        }
    }

    private async Task RunInstallAsync()
    {
        try
        {
            _installDir = PathBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(_installDir))
            {
                throw new InvalidOperationException(Loc.T("setup.path.required"));
            }

            InstallTitle.Text = Loc.T("setup.progress");
            InstallStatus.Text = Loc.T("setup.progress.copy");
            Progress.Value = 5;
            Log(Loc.T("setup.log.prep"));

            Directory.CreateDirectory(_installDir);

            await Task.Run(() => ExtractPayload(_installDir, p =>
                Dispatcher.Invoke(() =>
                {
                    Progress.Value = Math.Min(70, 5 + p * 0.65);
                    InstallStatus.Text = Loc.T("setup.progress.files");
                })));

            Progress.Value = 75;
            Log(Loc.T("setup.log.files"));

            EnsureEnginePresent(_installDir);
            Progress.Value = 85;

            var exePath = Path.Combine(_installDir, "Proxilience.exe");
            if (!File.Exists(exePath))
            {
                throw new FileNotFoundException(Loc.T("setup.missing.exe"));
            }

            LanguageStore.Save(Loc.Code);
            try
            {
                File.WriteAllText(Path.Combine(_installDir, "ui-language.txt"), Loc.Code, new UTF8Encoding(false));
            }
            catch
            {
                // AppData store is enough
            }

            InstallStatus.Text = Loc.T("setup.progress.shortcuts");
            if (DesktopShortcut.IsChecked == true)
            {
                CreateShortcut(
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Proxilience.lnk"),
                    exePath);
                Log(Loc.T("setup.log.desktop"));
            }

            if (StartMenuShortcut.IsChecked == true)
            {
                var startDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
                    "Programs",
                    "Proxilience");
                Directory.CreateDirectory(startDir);
                CreateShortcut(Path.Combine(startDir, "Proxilience.lnk"), exePath);
                CreateShortcut(Path.Combine(startDir, "Uninstall Proxilience.lnk"),
                    Path.Combine(_installDir, "Uninstall.cmd"));
                Log(Loc.T("setup.log.start"));
            }

            WriteUninstallCmd(_installDir, exePath);
            RegisterUninstall(_installDir, exePath);
            Progress.Value = 100;

            InstallTitle.Text = Loc.T("setup.done.title");
            InstallStatus.Text = Loc.T("setup.done.body");
            Log(Loc.T("setup.log.ok"));
            NextButton.IsEnabled = true;
            NextButton.Content = Loc.T("setup.finish");
            HeaderSub.Text = Loc.T("setup.header.done");
        }
        catch (Exception ex)
        {
            InstallTitle.Text = Loc.T("setup.error");
            InstallStatus.Text = ex.Message;
            Log(ex.Message);
            NextButton.Content = Loc.T("setup.close");
            NextButton.IsEnabled = true;
        }
    }

    private void ExtractPayload(string targetDir, Action<int> progress)
    {
        var asm = Assembly.GetExecutingAssembly();
        using var stream = asm.GetManifestResourceStream("Proxilience.Setup.payload.zip")
                           ?? throw new InvalidOperationException(
                               "Installer package is missing. Rebuild with build.ps1.");

        var tempZip = Path.Combine(Path.GetTempPath(), $"proxilience-payload-{Guid.NewGuid():N}.zip");
        try
        {
            using (var fs = File.Create(tempZip))
            {
                stream.CopyTo(fs);
            }

            progress(20);
            using var zip = ZipFile.OpenRead(tempZip);
            var entries = zip.Entries.Where(e => !string.IsNullOrEmpty(e.Name)).ToList();
            for (var i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                var dest = Path.Combine(targetDir, entry.FullName.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                entry.ExtractToFile(dest, overwrite: true);
                progress(20 + (int)(70.0 * (i + 1) / entries.Count));
            }
        }
        finally
        {
            try { File.Delete(tempZip); } catch { /* ignore */ }
        }
    }

    private void EnsureEnginePresent(string targetDir)
    {
        var engineDir = Path.Combine(targetDir, "engine");
        var singBox = Path.Combine(engineDir, "sing-box.exe");
        var wintun = Path.Combine(engineDir, "wintun.dll");
        if (File.Exists(singBox) && File.Exists(wintun))
        {
            Log(Loc.T("setup.log.components"));
            return;
        }

        throw new InvalidOperationException(Loc.T("setup.missing.components"));
    }

    private static void WriteUninstallCmd(string targetDir, string exePath)
    {
        var cmd = Path.Combine(targetDir, "Uninstall.cmd");
        var content = $"""
            @echo off
            taskkill /F /IM Proxilience.exe >nul 2>&1
            taskkill /F /IM sing-box.exe >nul 2>&1
            del /F /Q "{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Proxilience.lnk")}" >nul 2>&1
            rmdir /S /Q "{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs", "Proxilience")}" >nul 2>&1
            reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\Proxilience" /f >nul 2>&1
            cd /d "%TEMP%"
            rmdir /S /Q "{targetDir}"
            """;
        File.WriteAllText(cmd, content, new UTF8Encoding(false));
    }

    private static void RegisterUninstall(string targetDir, string exePath)
    {
        using var key = Registry.CurrentUser.CreateSubKey(
            @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Proxilience");
        if (key is null)
        {
            return;
        }

        key.SetValue("DisplayName", "Proxilience");
        key.SetValue("DisplayVersion", AppVersion);
        key.SetValue("Publisher", "Proxilience");
        key.SetValue("InstallLocation", targetDir);
        key.SetValue("DisplayIcon", exePath);
        key.SetValue("UninstallString", Path.Combine(targetDir, "Uninstall.cmd"));
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        try
        {
            var sizeKb = Directory.EnumerateFiles(targetDir, "*", SearchOption.AllDirectories)
                .Sum(f => new FileInfo(f).Length) / 1024;
            key.SetValue("EstimatedSize", (int)Math.Min(int.MaxValue, sizeKb), RegistryValueKind.DWord);
        }
        catch
        {
            // ignore
        }
    }

    private void Log(string line) => InstallLog.Text = string.IsNullOrEmpty(InstallLog.Text)
        ? line
        : InstallLog.Text + Environment.NewLine + line;

    private static void CreateShortcut(string lnkPath, string target)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell")
                        ?? throw new InvalidOperationException("WScript.Shell unavailable.");
        dynamic shell = Activator.CreateInstance(shellType)!;
        var shortcut = shell.CreateShortcut(lnkPath);
        shortcut.TargetPath = target;
        shortcut.WorkingDirectory = Path.GetDirectoryName(target);
        shortcut.Description = "Proxilience";
        var ico = Path.Combine(Path.GetDirectoryName(target) ?? string.Empty, "logo.ico");
        shortcut.IconLocation = File.Exists(ico) ? ico : target;
        shortcut.Save();
        Marshal.FinalReleaseComObject(shortcut);
        Marshal.FinalReleaseComObject(shell);
    }
}
