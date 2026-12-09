using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Proxilience.Setup;

public partial class MainWindow : Window
{
    private int _step;
    private readonly string _defaultDir;

    public MainWindow()
    {
        InitializeComponent();
        _defaultDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs",
            "Proxilience");
        PathBox.Text = _defaultDir;
        ShowStep(0);
    }

    private void ShowStep(int step)
    {
        _step = step;
        PageWelcome.Visibility = step == 0 ? Visibility.Visible : Visibility.Collapsed;
        PageOptions.Visibility = step == 1 ? Visibility.Visible : Visibility.Collapsed;
        PageInstall.Visibility = step == 2 ? Visibility.Visible : Visibility.Collapsed;

        BackButton.Visibility = step is > 0 and < 2 ? Visibility.Visible : Visibility.Collapsed;
        StepLabel.Text = step switch
        {
            0 => "Шаг 1 из 3",
            1 => "Шаг 2 из 3",
            _ => "Шаг 3 из 3"
        };

        NextButton.Content = step switch
        {
            0 => "Далее",
            1 => "Установить",
            2 => "Готово",
            _ => "Далее"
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

        // Done
        if (LaunchAfter.IsChecked == true)
        {
            var exe = Path.Combine(PathBox.Text.Trim(), "Proxilience.exe");
            if (File.Exists(exe))
            {
                Process.Start(new ProcessStartInfo { FileName = exe, UseShellExecute = true });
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
            var targetDir = PathBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(targetDir))
            {
                throw new InvalidOperationException("Укажите папку установки.");
            }

            InstallTitle.Text = "Установка…";
            InstallStatus.Text = "Копирую файлы";
            Progress.Value = 10;
            Log($"→ {targetDir}");

            var payload = FindPayload();
            Directory.CreateDirectory(targetDir);

            await Task.Run(() =>
            {
                File.Copy(payload, Path.Combine(targetDir, "Proxilience.exe"), overwrite: true);
            });
            Progress.Value = 55;
            Log("Proxilience.exe");

            // Optional companion assets next to setup
            var logoSrc = Path.Combine(AppContext.BaseDirectory, "logo.ico");
            if (File.Exists(logoSrc))
            {
                File.Copy(logoSrc, Path.Combine(targetDir, "logo.ico"), overwrite: true);
            }

            Progress.Value = 75;
            InstallStatus.Text = "Ярлыки";

            var exePath = Path.Combine(targetDir, "Proxilience.exe");
            if (DesktopShortcut.IsChecked == true)
            {
                CreateShortcut(
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Proxilience.lnk"),
                    exePath,
                    "Proxilience");
                Log("Ярлык: рабочий стол");
            }

            if (StartMenuShortcut.IsChecked == true)
            {
                var startDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
                    "Programs",
                    "Proxilience");
                Directory.CreateDirectory(startDir);
                CreateShortcut(Path.Combine(startDir, "Proxilience.lnk"), exePath, "Proxilience");
                Log("Ярлык: Пуск");
            }

            WriteUninstallHelper(targetDir, exePath);
            Progress.Value = 100;
            InstallTitle.Text = "Готово";
            InstallStatus.Text = "Proxilience установлен.";
            Log("OK");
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

    private string FindPayload()
    {
        var exeDir = Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;
        var candidates = new[]
        {
            Path.Combine(exeDir, "Proxilience.exe"),
            Path.Combine(AppContext.BaseDirectory, "Proxilience.exe"),
            Path.Combine(exeDir, "payload", "Proxilience.exe"),
        };

        var hit = candidates.FirstOrDefault(File.Exists);
        if (hit is null)
        {
            throw new FileNotFoundException(
                "Рядом с установщиком нет Proxilience.exe. Положите оба файла в одну папку или запустите build.ps1.");
        }

        return hit;
    }

    private static void WriteUninstallHelper(string targetDir, string exePath)
    {
        var ps1 = Path.Combine(targetDir, "Uninstall.ps1");
        var script = $$"""
            $ErrorActionPreference = 'Stop'
            Remove-Item -LiteralPath '{{exePath.Replace("'", "''")}}' -Force -ErrorAction SilentlyContinue
            $desktop = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Proxilience.lnk'
            $start = Join-Path ([Environment]::GetFolderPath('StartMenu')) 'Programs\Proxilience'
            Remove-Item -LiteralPath $desktop -Force -ErrorAction SilentlyContinue
            Remove-Item -LiteralPath $start -Recurse -Force -ErrorAction SilentlyContinue
            Remove-Item -LiteralPath '{{targetDir.Replace("'", "''")}}' -Recurse -Force -ErrorAction SilentlyContinue
            """;
        File.WriteAllText(ps1, script, new UTF8Encoding(false));
    }

    private void Log(string line) => InstallLog.Text = string.IsNullOrEmpty(InstallLog.Text)
        ? line
        : InstallLog.Text + Environment.NewLine + line;

    private static void CreateShortcut(string lnkPath, string target, string description)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell")
                        ?? throw new InvalidOperationException("WScript.Shell недоступен.");
        dynamic shell = Activator.CreateInstance(shellType)!;
        var shortcut = shell.CreateShortcut(lnkPath);
        shortcut.TargetPath = target;
        shortcut.WorkingDirectory = Path.GetDirectoryName(target);
        shortcut.Description = description;
        var ico = Path.Combine(Path.GetDirectoryName(target)!, "logo.ico");
        if (File.Exists(ico))
        {
            shortcut.IconLocation = ico;
        }
        else
        {
            shortcut.IconLocation = target;
        }

        shortcut.Save();
        Marshal.FinalReleaseComObject(shortcut);
        Marshal.FinalReleaseComObject(shell);
    }
}
