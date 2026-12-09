using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using Microsoft.Win32;

namespace Proxilience.Setup;

public partial class MainWindow : Window
{
    private const string AppVersion = "1.3.0";
    private int _step;
    private string _installDir = string.Empty;

    public MainWindow()
    {
        InitializeComponent();
        PathBox.Text = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs",
            "Proxilience");
        ShowStep(0);
    }

    private void ShowStep(int step)
    {
        _step = step;
        PageWelcome.Visibility = step == 0 ? Visibility.Visible : Visibility.Collapsed;
        PageOptions.Visibility = step == 1 ? Visibility.Visible : Visibility.Collapsed;
        PageInstall.Visibility = step == 2 ? Visibility.Visible : Visibility.Collapsed;

        BackButton.Visibility = step is > 0 and < 2 ? Visibility.Visible : Visibility.Collapsed;
        StepLabel.Text = $"Шаг {step + 1} из 3";
        NextButton.Content = step switch
        {
            0 => "Далее",
            1 => "Установить",
            _ => "Готово"
        };
        HeaderSub.Text = step == 2 && Progress.Value >= 100 ? "Установка завершена" : "Мастер установки";
        NextButton.IsEnabled = true;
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
            ShowStep(1);
            return;
        }

        if (_step == 1)
        {
            NextButton.IsEnabled = false;
            BackButton.Visibility = Visibility.Collapsed;
            ShowStep(2);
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
            Title = "Папка установки",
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
                throw new InvalidOperationException("Укажите папку установки.");
            }

            InstallTitle.Text = "Установка…";
            InstallStatus.Text = "Распаковываю приложение и зависимости";
            Progress.Value = 5;
            Log("Подготовка…");

            Directory.CreateDirectory(_installDir);

            await Task.Run(() => ExtractPayload(_installDir, p =>
                Dispatcher.Invoke(() =>
                {
                    Progress.Value = Math.Min(70, 5 + p * 0.65);
                    InstallStatus.Text = "Копирую файлы…";
                })));

            Progress.Value = 75;
            Log("Файлы на месте");

            EnsureEnginePresent(_installDir);
            Progress.Value = 85;

            var exePath = Path.Combine(_installDir, "Proxilience.exe");
            if (!File.Exists(exePath))
            {
                throw new FileNotFoundException("После распаковки не найден Proxilience.exe.");
            }

            InstallStatus.Text = "Ярлыки и регистрация";
            if (DesktopShortcut.IsChecked == true)
            {
                CreateShortcut(
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Proxilience.lnk"),
                    exePath);
                Log("Ярлык: рабочий стол");
            }

            if (StartMenuShortcut.IsChecked == true)
            {
                var startDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
                    "Programs",
                    "Proxilience");
                Directory.CreateDirectory(startDir);
                CreateShortcut(Path.Combine(startDir, "Proxilience.lnk"), exePath);
                CreateShortcut(Path.Combine(startDir, "Удалить Proxilience.lnk"),
                    Path.Combine(_installDir, "Uninstall.cmd"));
                Log("Ярлык: Пуск");
            }

            WriteUninstallCmd(_installDir, exePath);
            RegisterUninstall(_installDir, exePath);
            Progress.Value = 100;

            InstallTitle.Text = "Готово";
            InstallStatus.Text = "Proxilience установлен. Можно запускать.";
            Log("OK — всё включено в установку (.NET, движок, приложение)");
            NextButton.IsEnabled = true;
            NextButton.Content = "Готово";
            HeaderSub.Text = "Установка завершена";
        }
        catch (Exception ex)
        {
            InstallTitle.Text = "Ошибка";
            InstallStatus.Text = ex.Message;
            Log(ex.Message);
            NextButton.Content = "Закрыть";
            NextButton.IsEnabled = true;
        }
    }

    private void ExtractPayload(string targetDir, Action<int> progress)
    {
        var asm = Assembly.GetExecutingAssembly();
        using var stream = asm.GetManifestResourceStream("Proxilience.Setup.payload.zip")
                           ?? throw new InvalidOperationException(
                               "В установщике нет пакета приложения. Пересоберите через build.ps1.");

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
            Log("Движок: sing-box + wintun");
            return;
        }

        throw new InvalidOperationException(
            "В пакете нет движка (engine). Пересоберите установщик через build.ps1.");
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
                        ?? throw new InvalidOperationException("WScript.Shell недоступен.");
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
