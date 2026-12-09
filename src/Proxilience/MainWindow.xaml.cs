using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Win32;
using Proxilience.Models;
using Proxilience.Services;
using Brush = System.Windows.Media.Brush;
using Clipboard = System.Windows.Clipboard;
using MessageBox = System.Windows.MessageBox;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;

namespace Proxilience;

public partial class MainWindow : Window
{
    private readonly ConfigStore _store = new();
    private readonly ProxyEngine _engine = new();
    private readonly SingBoxDownloader _downloader = new();
    private readonly TrayService _tray = new();
    private readonly ObservableCollection<LogEntry> _log = new();
    private readonly ICollectionView _logView;
    private AppConfig _config = new();
    private bool _autoStart;
    private bool _syncingPassword;
    private bool _syncingProtocol;
    private bool _syncingProfile;
    private bool _exitRequested;
    private bool _reconnectInFlight;
    private int _reconnectAttempt;

    public MainWindow()
    {
        InitializeComponent();

        var args = Environment.GetCommandLineArgs();
        _autoStart = args.Any(a => string.Equals(a, "--autostart", StringComparison.OrdinalIgnoreCase));

        _config = _store.Load();
        _config.EnsureMigrated();
        EnsureProxyDefaults(_config.Proxy);
        ProxyEndpointParser.Normalize(_config.Proxy);
        DataContext = _config;
        VersionText.Text = AppUpdater.CurrentVersion;

        _logView = CollectionViewSource.GetDefaultView(_log);
        _logView.Filter = LogFilterPredicate;
        LogList.ItemsSource = _logView;

        SyncPasswordBox();
        SyncProtocolBox();
        SyncProfileBox();

        _engine.LogReceived += line => Dispatcher.Invoke(() => AppendLog(line));
        _engine.StateChanged += () => Dispatcher.Invoke(RefreshUiState);
        _engine.UnexpectedExit += () => Dispatcher.InvokeAsync(() => OnUnexpectedExitAsync());

        _tray.ShowRequested += () => Dispatcher.Invoke(ShowFromTray);
        _tray.StartRequested += () => Dispatcher.InvokeAsync(() => StartInternalAsync());
        _tray.StopRequested += () => Dispatcher.Invoke(StopFromTray);
        _tray.ExitRequested += () => Dispatcher.Invoke(ExitFromTray);
        _tray.Show();
        _tray.SetStatus(false, "Proxilience · стоп");

        RefreshUiState();
        AppendLog("Готов");

        Loaded += async (_, _) =>
        {
            if (!_config.OnboardingCompleted)
            {
                var onboarding = new OnboardingWindow(_config) { Owner = this };
                onboarding.ShowDialog();
                Persist();
                SyncPasswordBox();
                SyncProtocolBox();
                SyncProfileBox();
                AutostartService.SetEnabled(_config.StartWithWindows);
                RefreshUiState();
            }

            if (_autoStart || _config.StartProxyOnLaunch)
            {
                await StartInternalAsync();
            }
        };
    }

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized && _config.MinimizeToTray)
        {
            Hide();
            _tray.Balloon("Proxilience", "Свёрнуто в трей");
        }
    }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!_exitRequested && _config.CloseToTray)
        {
            e.Cancel = true;
            Hide();
            _tray.Balloon("Proxilience", "Работает в трее. Выход — из меню иконки.");
            return;
        }

        Persist();
        _engine.Stop();
        _engine.Dispose();
        _tray.Dispose();
    }

    private void ShowFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void StopFromTray()
    {
        _engine.Stop();
        AppendLog("Остановлено");
        RefreshUiState();
    }

    private void ExitFromTray()
    {
        _exitRequested = true;
        Close();
    }

    private void BannerDismiss_Click(object sender, RoutedEventArgs e) => Banner.Visibility = Visibility.Collapsed;

    private void ShowBanner(string text, bool danger = false)
    {
        BannerText.Text = text;
        Banner.Background = (Brush)FindResource(danger ? "DangerSoft" : "WarnSoft");
        BannerText.Foreground = (Brush)FindResource(danger ? "Danger" : "Warn");
        Banner.Visibility = Visibility.Visible;
    }

    private void PasswordBox_OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (!_syncingPassword)
        {
            _config.Proxy.Password = PasswordBox.Password;
        }
    }

    private void HostBox_OnLostFocus(object sender, RoutedEventArgs e) => NormalizeProxyFields();

    private void ProtocolBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingProtocol || ProtocolBox.SelectedItem is not ComboBoxItem item)
        {
            return;
        }

        var tag = item.Tag?.ToString() ?? "Http";
        _config.Proxy.Protocol = tag.Equals("Socks5", StringComparison.OrdinalIgnoreCase)
            ? ProxyProtocol.Socks5
            : ProxyProtocol.Http;

        _config.Proxy.Port = _config.Proxy.Protocol == ProxyProtocol.Socks5
            ? (_config.Proxy.SocksPort > 0 ? _config.Proxy.SocksPort : 63729)
            : (_config.Proxy.HttpPort > 0 ? _config.Proxy.HttpPort : 63728);
    }

    private void ProfileBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingProfile || ProfileBox.SelectedItem is not ProxyProfile profile)
        {
            return;
        }

        PersistFieldsToActive();
        _config.ActiveProfileId = profile.Id;
        _config.SyncProxyFromActiveProfile();
        EnsureProxyDefaults(_config.Proxy);
        DataContext = null;
        DataContext = _config;
        SyncPasswordBox();
        SyncProtocolBox();
        AppendLog($"Профиль: {profile.Name}");
    }

    private void AddProfile_Click(object sender, RoutedEventArgs e)
    {
        PersistFieldsToActive();
        var name = $"Профиль {_config.Profiles.Count + 1}";
        var profile = new ProxyProfile { Name = name, Proxy = new ProxySettings() };
        EnsureProxyDefaults(profile.Proxy);
        _config.Profiles.Add(profile);
        _config.ActiveProfileId = profile.Id;
        _config.SyncProxyFromActiveProfile();
        SyncProfileBox();
        DataContext = null;
        DataContext = _config;
        SyncPasswordBox();
        SyncProtocolBox();
        Persist();
    }

    private void RemoveProfile_Click(object sender, RoutedEventArgs e)
    {
        if (_config.Profiles.Count <= 1)
        {
            MessageBox.Show(this, "Нужен хотя бы один профиль.", "Proxilience",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var active = _config.GetActiveProfile();
        if (active is null)
        {
            return;
        }

        _config.Profiles.Remove(active);
        _config.ActiveProfileId = _config.Profiles[0].Id;
        _config.SyncProxyFromActiveProfile();
        SyncProfileBox();
        DataContext = null;
        DataContext = _config;
        SyncPasswordBox();
        SyncProtocolBox();
        Persist();
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        Persist();
        AppendLog("Сохранено");
    }

    private async void StartButton_Click(object sender, RoutedEventArgs e) => await StartInternalAsync();

    private void StopButton_Click(object sender, RoutedEventArgs e)
    {
        _reconnectAttempt = 0;
        _engine.Stop();
        AppendLog("Остановлено");
        Banner.Visibility = Visibility.Collapsed;
        RefreshUiState();
    }

    private void ElevateButton_Click(object sender, RoutedEventArgs e)
    {
        Persist();
        if (Elevation.RelaunchElevated("--autostart"))
        {
            _exitRequested = true;
            Close();
        }
        else
        {
            ShowBanner("UAC отменён — без прав администратора TUN не стартует.", danger: true);
        }
    }

    private async void EnsureEngineButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SetBusy(true);
            await _downloader.EnsureInstalledAsync(new Progress<string>(m => AppendLog(m)), force: true);
            RefreshUiState();
        }
        catch (Exception ex)
        {
            AppendLog(ex.Message, "error");
            ShowBanner(ex.Message, danger: true);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void TestProxy_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            PersistFieldsToActive();
            SetBusy(true);
            TestResultText.Text = "Проверяю…";
            var result = await ProxyTester.TestAsync(_config.Proxy);
            TestResultText.Text = result.Message;
            TestResultText.Foreground = (Brush)FindResource(result.Ok ? "Ok" : "Danger");
            AppendLog(result.Ok ? $"Проверка: {result.Message}" : $"Проверка неудачна: {result.Message}",
                result.Ok ? "info" : "error");
            if (!result.Ok)
            {
                ShowBanner(result.Message, danger: true);
            }
            else
            {
                Banner.Visibility = Visibility.Collapsed;
            }
        }
        catch (Exception ex)
        {
            TestResultText.Text = ex.Message;
            TestResultText.Foreground = (Brush)FindResource("Danger");
            AppendLog(ex.Message, "error");
            ShowBanner(ex.Message, danger: true);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void CheckUpdate_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SetBusy(true);
            var info = await AppUpdater.CheckAsync();
            AppendLog(info.Message);
            if (info.HasUpdate && !string.IsNullOrWhiteSpace(info.Url))
            {
                ShowBanner(info.Message);
                var open = MessageBox.Show(this, info.Message + "\nОткрыть страницу релизов?",
                    "Proxilience", MessageBoxButton.YesNo, MessageBoxImage.Information);
                if (open == MessageBoxResult.Yes)
                {
                    Process.Start(new ProcessStartInfo(info.Url) { UseShellExecute = true });
                }
            }
            else
            {
                MessageBox.Show(this, info.Message, "Proxilience", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            AppendLog(ex.Message, "error");
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void AddExeButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Executable (*.exe)|*.exe", Title = "EXE" };
        if (dialog.ShowDialog(this) == true)
        {
            AddRule(RuleKind.Executable, dialog.FileName);
        }
    }

    private void AddFolderButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Папка" };
        if (dialog.ShowDialog(this) == true && !string.IsNullOrWhiteSpace(dialog.FolderName))
        {
            AddRule(RuleKind.Folder, dialog.FolderName);
        }
    }

    private void AddProcess_Click(object sender, RoutedEventArgs e)
    {
        var picker = new ProcessPickerWindow { Owner = this };
        if (picker.ShowDialog() == true && picker.Selected is not null)
        {
            AddRule(RuleKind.Executable, picker.Selected.Path);
        }
    }

    private void ImportRules_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Text (*.txt)|*.txt|All (*.*)|*.*",
            Title = "Импорт правил"
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var added = 0;
        foreach (var line in File.ReadAllLines(dialog.FileName))
        {
            var path = line.Trim().Trim('"');
            if (path.Length == 0 || path.StartsWith('#'))
            {
                continue;
            }

            var kind = Directory.Exists(path) ? RuleKind.Folder : RuleKind.Executable;
            if (_config.Rules.Any(r => string.Equals(r.Path, path, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            _config.Rules.Add(new ProxyRule { Kind = kind, Path = path, Enabled = true });
            added++;
        }

        AppendLog($"Импорт: +{added}");
        Persist();
    }

    private void AddRule(RuleKind kind, string path)
    {
        if (_config.Rules.Any(r => string.Equals(r.Path, path, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        _config.Rules.Add(new ProxyRule { Kind = kind, Path = path, Enabled = true });
        Persist();
    }

    private void RemoveRuleButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: ProxyRule rule })
        {
            _config.Rules.Remove(rule);
            Persist();
        }
    }

    private void AddBypass_Click(object sender, RoutedEventArgs e)
    {
        var value = (BypassInput.Text ?? string.Empty).Trim();
        if (value.Length == 0)
        {
            return;
        }

        if (!_config.BypassHosts.Contains(value, StringComparer.OrdinalIgnoreCase))
        {
            _config.BypassHosts.Add(value);
            Persist();
        }

        BypassInput.Text = string.Empty;
    }

    private void RemoveBypass_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string host })
        {
            _config.BypassHosts.Remove(host);
            Persist();
        }
    }

    private void ClearLogButton_Click(object sender, RoutedEventArgs e) => _log.Clear();

    private void CopyLog_Click(object sender, RoutedEventArgs e)
    {
        var lines = _log.Select(l => $"[{l.Time}] [{l.Kind}] {l.Text}");
        var text = string.Join(Environment.NewLine, lines);
        if (string.IsNullOrWhiteSpace(text))
        {
            text = "(пусто)";
        }

        text += Environment.NewLine + $"--- Proxilience {AppUpdater.CurrentVersion} / {Environment.OSVersion} ---";
        Clipboard.SetText(text);
        AppendLog("Лог скопирован");
    }

    private void LogFilter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (LogFilterBox?.SelectedItem is ComboBoxItem item)
        {
            _config.LogFilter = item.Tag?.ToString() ?? "all";
            _logView?.Refresh();
        }
    }

    private bool LogFilterPredicate(object obj)
    {
        if (obj is not LogEntry entry)
        {
            return false;
        }

        return _config.LogFilter switch
        {
            "error" => entry.Kind == "error",
            "info" => entry.Kind != "error",
            _ => true
        };
    }

    private void Autostart_Changed(object sender, RoutedEventArgs e)
    {
        AutostartService.SetEnabled(_config.StartWithWindows);
        Persist();
    }

    private void ResetOnboarding_Click(object sender, RoutedEventArgs e)
    {
        _config.OnboardingCompleted = false;
        Persist();
        var onboarding = new OnboardingWindow(_config) { Owner = this };
        onboarding.ShowDialog();
        Persist();
        SyncPasswordBox();
        SyncProtocolBox();
        SyncProfileBox();
        AutostartService.SetEnabled(_config.StartWithWindows);
        RefreshUiState();
    }

    private async Task OnUnexpectedExitAsync()
    {
        RefreshUiState();
        if (!_config.AutoReconnect)
        {
            ShowBanner("Движок остановился. Включите автопереподключение или нажмите Старт.", danger: true);
            return;
        }

        if (_reconnectInFlight || _reconnectAttempt >= 5)
        {
            ShowBanner("Автопереподключение исчерпано. Проверьте TUN / права администратора.", danger: true);
            return;
        }

        _reconnectInFlight = true;
        _reconnectAttempt++;
        var delay = Math.Min(8000, 1000 * _reconnectAttempt);
        ShowBanner($"Движок упал — переподключение через {delay / 1000} с (попытка {_reconnectAttempt}/5)…");
        AppendLog($"Автопереподключение {_reconnectAttempt}/5…", "error");
        try
        {
            await Task.Delay(delay);
            await StartInternalAsync(fromReconnect: true);
        }
        finally
        {
            _reconnectInFlight = false;
        }
    }

    private async Task StartInternalAsync(bool fromReconnect = false)
    {
        try
        {
            Persist();

            if (!Elevation.IsElevated())
            {
                var answer = MessageBox.Show(this,
                    "Нужны права администратора для TUN.\nПерезапустить от админа?",
                    "Proxilience", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (answer == MessageBoxResult.Yes && Elevation.RelaunchElevated("--autostart"))
                {
                    _exitRequested = true;
                    Close();
                }
                else
                {
                    ShowBanner("Без прав администратора TUN не запускается.", danger: true);
                }

                return;
            }

            SetBusy(true);
            await _engine.StartAsync(_config, new Progress<string>(m => AppendLog(m)));
            if (!fromReconnect)
            {
                _reconnectAttempt = 0;
            }

            Banner.Visibility = Visibility.Collapsed;
            RefreshUiState();
        }
        catch (Exception ex)
        {
            AppendLog(ex.Message, "error");
            ShowBanner(ex.Message, danger: true);
            RefreshUiState();
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void Persist()
    {
        PersistFieldsToActive();
        AutostartService.SetEnabled(_config.StartWithWindows);
        _store.Save(_config);
    }

    private void PersistFieldsToActive()
    {
        _config.Proxy.Password = PasswordBox.Password;
        NormalizeProxyFields();
        _config.SyncActiveProfileFromProxy();
    }

    private void NormalizeProxyFields()
    {
        _config.Proxy.Password = PasswordBox.Password;
        ProxyEndpointParser.Normalize(_config.Proxy);
        if (_config.Proxy.Protocol == ProxyProtocol.Socks5)
        {
            _config.Proxy.SocksPort = _config.Proxy.Port;
        }
        else
        {
            _config.Proxy.HttpPort = _config.Proxy.Port;
        }

        SyncPasswordBox();
        DataContext = null;
        DataContext = _config;
        SyncProtocolBox();
    }

    private void SyncPasswordBox()
    {
        _syncingPassword = true;
        PasswordBox.Password = _config.Proxy.Password ?? string.Empty;
        _syncingPassword = false;
    }

    private void SyncProtocolBox()
    {
        _syncingProtocol = true;
        ProtocolBox.SelectedIndex = _config.Proxy.Protocol == ProxyProtocol.Socks5 ? 1 : 0;
        _syncingProtocol = false;
    }

    private void SyncProfileBox()
    {
        _syncingProfile = true;
        ProfileBox.ItemsSource = null;
        ProfileBox.ItemsSource = _config.Profiles;
        ProfileBox.SelectedItem = _config.GetActiveProfile();
        _syncingProfile = false;
    }

    private static void EnsureProxyDefaults(ProxySettings proxy)
    {
        if (proxy.HttpPort <= 0) proxy.HttpPort = 63728;
        if (proxy.SocksPort <= 0) proxy.SocksPort = 63729;
        if (proxy.Port <= 0)
        {
            proxy.Port = proxy.Protocol == ProxyProtocol.Socks5 ? proxy.SocksPort : proxy.HttpPort;
        }
    }

    private void RefreshUiState()
    {
        var running = _engine.IsRunning;
        var elevated = Elevation.IsElevated();

        StartButton.IsEnabled = !running;
        StopButton.IsEnabled = running;
        ElevateButton.Visibility = elevated ? Visibility.Collapsed : Visibility.Visible;
        ElevationText.Text = elevated ? "Администратор" : "Обычный";
        EngineText.Text = _downloader.IsInstalled() ? "sing-box + wintun готовы" : "скачается при старте";
        SubtitleText.Text = _config.ProxyAllTraffic ? "весь трафик через прокси" : "прокси по правилам";
        _tray.SetStatus(running, running ? "Proxilience · работает" : "Proxilience · стоп");

        if (running)
        {
            StatusText.Text = "Работает";
            StatusText.Foreground = (Brush)FindResource("Ok");
            StatusDot.Fill = (Brush)FindResource("Ok");
            StatusPill.Background = (Brush)FindResource("OkSoft");
        }
        else
        {
            StatusText.Text = "Стоп";
            StatusText.Foreground = (Brush)FindResource("Muted");
            StatusDot.Fill = (Brush)FindResource("Muted");
            StatusPill.Background = (Brush)FindResource("Surface");
        }
    }

    private void SetBusy(bool busy)
    {
        StartButton.IsEnabled = !busy && !_engine.IsRunning;
        StopButton.IsEnabled = !busy && _engine.IsRunning;
        Cursor = busy ? System.Windows.Input.Cursors.Wait : System.Windows.Input.Cursors.Arrow;
    }

    private void AppendLog(string line, string kind = "info")
    {
        var text = line.Trim();
        if (text.Length == 0)
        {
            return;
        }

        if (text.Contains("error", StringComparison.OrdinalIgnoreCase)
            || text.Contains("FATAL", StringComparison.OrdinalIgnoreCase)
            || text.Contains("упал", StringComparison.OrdinalIgnoreCase)
            || text.Contains("завершился", StringComparison.OrdinalIgnoreCase)
            || text.Contains("неудач", StringComparison.OrdinalIgnoreCase))
        {
            kind = "error";
        }

        _log.Add(new LogEntry
        {
            Time = DateTime.Now.ToString("HH:mm:ss"),
            Text = text,
            Kind = kind
        });

        while (_log.Count > 400)
        {
            _log.RemoveAt(0);
        }

        _logView.Refresh();
        LogScroll.ScrollToEnd();
    }
}
