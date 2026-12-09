using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using Proxilience.Models;
using Proxilience.Services;

namespace Proxilience;

public partial class MainWindow : Window
{
    private readonly ConfigStore _store = new();
    private readonly ProxyEngine _engine = new();
    private readonly SingBoxDownloader _downloader = new();
    private readonly ObservableCollection<LogEntry> _log = new();
    private AppConfig _config = new();
    private bool _autoStart;
    private bool _syncingPassword;
    private bool _syncingProtocol;

    public MainWindow()
    {
        InitializeComponent();

        var args = Environment.GetCommandLineArgs();
        _autoStart = args.Any(a => string.Equals(a, "--autostart", StringComparison.OrdinalIgnoreCase));

        _config = _store.Load();
        EnsureProxyDefaults(_config.Proxy);
        ProxyEndpointParser.Normalize(_config.Proxy);
        DataContext = _config;
        LogList.ItemsSource = _log;
        SyncPasswordBox();
        SyncProtocolBox();

        _engine.LogReceived += line => Dispatcher.Invoke(() => AppendLog(line));
        _engine.StateChanged += () => Dispatcher.Invoke(RefreshUiState);

        Closed += (_, _) =>
        {
            _engine.Stop();
            _engine.Dispose();
        };

        RefreshUiState();
        AppendLog("Готов");

        Loaded += async (_, _) =>
        {
            if (_autoStart)
            {
                await StartInternalAsync();
            }
        };
    }

    private void PasswordBox_OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (!_syncingPassword)
        {
            _config.Proxy.Password = PasswordBox.Password;
        }
    }

    private void HostBox_OnLostFocus(object sender, RoutedEventArgs e) => NormalizeProxyFields();

    private void ProtocolBox_OnSelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_syncingProtocol || ProtocolBox.SelectedItem is not System.Windows.Controls.ComboBoxItem item)
        {
            return;
        }

        var tag = item.Tag?.ToString() ?? "Http";
        _config.Proxy.Protocol = tag.Equals("Socks5", StringComparison.OrdinalIgnoreCase)
            ? ProxyProtocol.Socks5
            : ProxyProtocol.Http;

        if (_config.Proxy.Protocol == ProxyProtocol.Socks5)
        {
            _config.Proxy.Port = _config.Proxy.SocksPort > 0 ? _config.Proxy.SocksPort : 63729;
        }
        else
        {
            _config.Proxy.Port = _config.Proxy.HttpPort > 0 ? _config.Proxy.HttpPort : 63728;
        }
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        Persist();
        AppendLog("Сохранено");
    }

    private async void StartButton_Click(object sender, RoutedEventArgs e) => await StartInternalAsync();

    private void StopButton_Click(object sender, RoutedEventArgs e)
    {
        _engine.Stop();
        AppendLog("Остановлено");
        RefreshUiState();
    }

    private void ElevateButton_Click(object sender, RoutedEventArgs e)
    {
        Persist();
        if (Elevation.RelaunchElevated("--autostart"))
        {
            Close();
        }
        else
        {
            MessageBox.Show(this, "UAC отменён.", "Proxilience", MessageBoxButton.OK, MessageBoxImage.Warning);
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
            MessageBox.Show(this, ex.Message, "Proxilience", MessageBoxButton.OK, MessageBoxImage.Error);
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
            _config.Rules.Add(new ProxyRule { Kind = RuleKind.Executable, Path = dialog.FileName, Enabled = true });
        }
    }

    private void AddFolderButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Папка" };
        if (dialog.ShowDialog(this) == true && !string.IsNullOrWhiteSpace(dialog.FolderName))
        {
            _config.Rules.Add(new ProxyRule { Kind = RuleKind.Folder, Path = dialog.FolderName, Enabled = true });
        }
    }

    private void RemoveRuleButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: ProxyRule rule })
        {
            _config.Rules.Remove(rule);
        }
    }

    private void ClearLogButton_Click(object sender, RoutedEventArgs e) => _log.Clear();

    private async Task StartInternalAsync()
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
                    Close();
                }

                return;
            }

            SetBusy(true);
            await _engine.StartAsync(_config, new Progress<string>(m => AppendLog(m)));
            RefreshUiState();
        }
        catch (Exception ex)
        {
            AppendLog(ex.Message, "error");
            MessageBox.Show(this, ex.Message, "Proxilience", MessageBoxButton.OK, MessageBoxImage.Error);
            RefreshUiState();
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void Persist()
    {
        _config.Proxy.Password = PasswordBox.Password;
        NormalizeProxyFields();
        _store.Save(_config);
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
            || text.Contains("завершился", StringComparison.OrdinalIgnoreCase))
        {
            kind = "error";
        }

        _log.Add(new LogEntry
        {
            Time = DateTime.Now.ToString("HH:mm:ss"),
            Text = text,
            Kind = kind
        });

        while (_log.Count > 300)
        {
            _log.RemoveAt(0);
        }

        LogScroll.ScrollToEnd();
    }
}
