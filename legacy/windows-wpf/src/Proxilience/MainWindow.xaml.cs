using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Win32;
using Proxilience.Models;
using Proxilience.Services;
using Proxilience.Shared;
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
    private bool _syncingLanguage;
    private bool _uiReady;
    private bool _persisting;
    private bool _exitRequested;
    private bool _reconnectInFlight;
    private int _reconnectAttempt;
    private bool _quietMode;
    private bool _syncingLogLevel;

    public MainWindow()
    {
        InitializeComponent();

        var args = Environment.GetCommandLineArgs();
        _autoStart = args.Any(a => string.Equals(a, "--autostart", StringComparison.OrdinalIgnoreCase));
        _quietMode = _autoStart
                     || args.Any(a => string.Equals(a, "--quiet", StringComparison.OrdinalIgnoreCase));

        _config = _store.Load();
        _config.EnsureMigrated();
        EnsureProxyDefaults(_config.Proxy);
        ProxyEndpointParser.Normalize(_config.Proxy);

        if (string.IsNullOrWhiteSpace(_config.UiLanguage))
        {
            _config.UiLanguage = LanguageStore.Load("en");
        }

        Loc.Set(_config.UiLanguage);
        LanguageStore.Save(Loc.Code);

        DataContext = _config;
        VersionText.Text = AppUpdater.CurrentVersion;
        VersionPanelText.Text = AppUpdater.CurrentVersion;
        ShowSection("proxy");

        _logView = CollectionViewSource.GetDefaultView(_log);
        _logView.Filter = LogFilterPredicate;
        LogList.ItemsSource = _logView;

        LanguageBox.ItemsSource = Loc.Languages;
        _syncingLanguage = true;
        LanguageBox.SelectedItem = Loc.Languages.FirstOrDefault(l => l.Code == Loc.Code) ?? Loc.Languages[0];
        _syncingLanguage = false;

        SyncPasswordBox();
        SyncProtocolBox();
        SyncProfileBox();
        SyncLogLevelBox();
        ApplyLocalization();
        RefreshExtraFields();

        _engine.LogReceived += line => Dispatcher.BeginInvoke(() => AppendLog(line));
        _engine.StateChanged += () => Dispatcher.BeginInvoke(RefreshUiState);
        _engine.UnexpectedExit += () => Dispatcher.InvokeAsync(() => OnUnexpectedExitAsync());

        _tray.ShowRequested += () => Dispatcher.BeginInvoke(ShowFromTray);
        _tray.StartRequested += () => Dispatcher.InvokeAsync(() => StartInternalAsync());
        _tray.StopRequested += () => Dispatcher.BeginInvoke(StopFromTray);
        _tray.ExitRequested += () => Dispatcher.BeginInvoke(ExitFromTray);
        _tray.ProfileSwitchRequested += id => Dispatcher.InvokeAsync(() => SwitchProfileFromTrayAsync(id));
        _tray.Show();
        _tray.SetProfiles(_config.Profiles.ToList(), _config.ActiveProfileId);
        _tray.SetStatus(false, Loc.T("app.tray.tip.stop"));

        // Migrate legacy HKCU Run → Task Scheduler as soon as config is known.
        try
        {
            AutostartService.SetEnabled(_config.StartWithWindows);
        }
        catch
        {
            // Non-fatal on startup; settings toggle still surfaces errors.
        }

        if (_autoStart)
        {
            WindowState = WindowState.Minimized;
            ShowInTaskbar = false;
            Visibility = Visibility.Hidden;
        }

        RefreshUiState();
        if (!_quietMode && !_autoStart)
        {
            AppendLog(Loc.T("app.ready"));
        }

        Loaded += async (_, _) =>
        {
            _uiReady = true;

            if (_autoStart)
            {
                Hide();
                ShowInTaskbar = false;
                await StartInternalAsync();
                return;
            }

            if (!_config.OnboardingCompleted)
            {
                var onboarding = new OnboardingWindow(_config) { Owner = this };
                onboarding.ShowDialog();
                Persist();
                SyncPasswordBox();
                SyncProtocolBox();
                SyncProfileBox();
                TrySetAutostart(_config.StartWithWindows);
                ApplyLocalization();
                RefreshUiState();
            }

            if (_config.StartProxyOnLaunch)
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
            TrayBalloon(Loc.T("app.tray.minimized"));
        }
    }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!_exitRequested && _config.CloseToTray)
        {
            e.Cancel = true;
            Hide();
            TrayBalloon(Loc.T("app.tray.running"));
            return;
        }

        Persist();
        _engine.Stop();
        _engine.Dispose();
        _tray.Dispose();
    }

    private void ShowFromTray()
    {
        ShowInTaskbar = true;
        Show();
        WindowState = WindowState.Normal;
        Visibility = Visibility.Visible;
        Activate();
    }

    private void StopFromTray()
    {
        _engine.Stop();
        AppendLog(Loc.T("app.stopped"));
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
        _config.Proxy.Protocol = ParseProtocolTag(tag);

        if (_config.Proxy.Protocol == ProxyProtocol.Socks5)
        {
            _config.Proxy.Port = _config.Proxy.SocksPort > 0 ? _config.Proxy.SocksPort : 63729;
        }
        else if (_config.Proxy.Protocol == ProxyProtocol.Http)
        {
            _config.Proxy.Port = _config.Proxy.HttpPort > 0 ? _config.Proxy.HttpPort : 63728;
        }

        RefreshExtraFields();
    }

    private static ProxyProtocol ParseProtocolTag(string tag) => tag.ToLowerInvariant() switch
    {
        "socks5" => ProxyProtocol.Socks5,
        "wireguard" => ProxyProtocol.WireGuard,
        "shadowsocks" => ProxyProtocol.Shadowsocks,
        "vmess" => ProxyProtocol.Vmess,
        "vless" => ProxyProtocol.Vless,
        "trojan" => ProxyProtocol.Trojan,
        _ => ProxyProtocol.Http
    };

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
        RefreshExtraFields();
        _tray.SetProfiles(_config.Profiles.ToList(), _config.ActiveProfileId);
        AppendLog(string.Format(Loc.T("app.profile.switched"), profile.Name));
    }

    private void AddProfile_Click(object sender, RoutedEventArgs e)
    {
        PersistFieldsToActive();
        var name = string.Format(Loc.T("app.profile.defaultName"), _config.Profiles.Count + 1);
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
        RefreshExtraFields();
        _tray.SetProfiles(_config.Profiles.ToList(), _config.ActiveProfileId);
        Persist();
    }

    private void RemoveProfile_Click(object sender, RoutedEventArgs e)
    {
        if (_config.Profiles.Count <= 1)
        {
            MessageBox.Show(this, Loc.T("app.profile.needOne"), "Proxilience",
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
        RefreshExtraFields();
        _tray.SetProfiles(_config.Profiles.ToList(), _config.ActiveProfileId);
        Persist();
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        Persist();
        AppendLog(Loc.T("app.saved"));
    }

    private async void StartButton_Click(object sender, RoutedEventArgs e) => await StartInternalAsync();

    private void StopButton_Click(object sender, RoutedEventArgs e)
    {
        _reconnectAttempt = 0;
        _engine.Stop();
        AppendLog(Loc.T("app.stopped"));
        Banner.Visibility = Visibility.Collapsed;
        RefreshUiState();
    }

    private void Autostart_Click(object sender, RoutedEventArgs e)
    {
        if (!_uiReady)
        {
            return;
        }

        try
        {
            TrySetAutostart(_config.StartWithWindows);
            SaveConfigOnly();
        }
        catch (Exception ex)
        {
            ShowBanner(ex.Message, danger: true);
            AppendLog(ex.Message, "error");
        }
    }

    private void SettingsToggle_Click(object sender, RoutedEventArgs e)
    {
        if (!_uiReady)
        {
            return;
        }

        SaveConfigOnly();
    }

    private void LanguageBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingLanguage || !_uiReady || LanguageBox.SelectedItem is not Loc.Lang lang)
        {
            return;
        }

        Loc.SetAndNotify(lang.Code);
        _config.UiLanguage = Loc.Code;
        LanguageStore.Save(Loc.Code);
        ApplyLocalization();
        foreach (var rule in _config.Rules)
        {
            rule.NotifyLabelsChanged();
        }

        SaveConfigOnly();
        RefreshUiState();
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
            TestResultText.Text = Loc.T("app.test.checking");
            var result = await ProxyTester.TestAsync(_config.Proxy);
            TestResultText.Text = result.Message;
            TestResultText.Foreground = (Brush)FindResource(result.Ok ? "Ok" : "Danger");
            AppendLog(
                string.Format(Loc.T(result.Ok ? "app.test.ok" : "app.test.fail"), result.Message),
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
                var open = MessageBox.Show(this, info.Message + "\n" + Loc.T("app.update.openReleases"),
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
        var dialog = new OpenFileDialog { Filter = Loc.T("app.dialog.exeFilter"), Title = Loc.T("app.dialog.exe") };
        if (dialog.ShowDialog(this) == true)
        {
            AddRule(RuleKind.Executable, dialog.FileName);
        }
    }

    private void AddFolderButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = Loc.T("app.dialog.folder") };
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
            Filter = Loc.T("app.dialog.textFilter"),
            Title = Loc.T("app.dialog.import")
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

        AppendLog(string.Format(Loc.T("app.import.added"), added));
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
            text = Loc.T("app.log.empty");
        }

        text += Environment.NewLine + $"--- Proxilience {AppUpdater.CurrentVersion} / {Environment.OSVersion} ---";
        Clipboard.SetText(text);
        AppendLog(Loc.T("app.log.copied"));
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
        TrySetAutostart(_config.StartWithWindows);
        ApplyLocalization();
        RefreshUiState();
    }

    private async Task OnUnexpectedExitAsync()
    {
        RefreshUiState();
        if (!_config.AutoReconnect)
        {
            ShowBanner(Loc.T("app.reconnect.off"), danger: true);
            return;
        }

        if (_reconnectInFlight || _reconnectAttempt >= 5)
        {
            ShowBanner(Loc.T("app.reconnect.fail"), danger: true);
            return;
        }

        _reconnectInFlight = true;
        _reconnectAttempt++;
        var delay = Math.Min(8000, 1000 * _reconnectAttempt);
        ShowBanner(string.Format(Loc.T("app.reconnect.try"), delay / 1000, _reconnectAttempt));
        AppendLog(string.Format(Loc.T("app.reconnect.log"), _reconnectAttempt), "error");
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
                Persist();
                var relaunched = _config.StartProxyOnLaunch || _autoStart
                    ? Elevation.RelaunchElevated("--autostart")
                    : Elevation.RelaunchElevated();
                if (relaunched)
                {
                    _exitRequested = true;
                    Close();
                    return;
                }

                MessageBox.Show(this, Loc.T("app.admin.need"), "Proxilience",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                _exitRequested = true;
                Close();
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
        if (_persisting)
        {
            return;
        }

        _persisting = true;
        try
        {
            PersistFieldsToActive(rebindUi: false);
            TrySetAutostart(_config.StartWithWindows);
            _store.Save(_config);
        }
        finally
        {
            _persisting = false;
        }
    }

    private void SaveConfigOnly()
    {
        if (_persisting)
        {
            return;
        }

        _persisting = true;
        try
        {
            if (PasswordBox is not null)
            {
                _config.Proxy.Password = PasswordBox.Password;
            }

            _config.SyncActiveProfileFromProxy();
            _store.Save(_config);
        }
        finally
        {
            _persisting = false;
        }
    }

    private static void TrySetAutostart(bool enabled)
    {
        AutostartService.SetEnabled(enabled);
    }

    private void PersistFieldsToActive(bool rebindUi = true)
    {
        if (PasswordBox is not null)
        {
            _config.Proxy.Password = PasswordBox.Password;
        }

        NormalizeProxyFields(rebindUi);
        _config.SyncActiveProfileFromProxy();
    }

    private void NormalizeProxyFields(bool rebindUi = true)
    {
        if (PasswordBox is not null)
        {
            _config.Proxy.Password = PasswordBox.Password;
        }

        ProxyEndpointParser.Normalize(_config.Proxy);
        if (_config.Proxy.Protocol == ProxyProtocol.Socks5)
        {
            _config.Proxy.SocksPort = _config.Proxy.Port;
        }
        else if (_config.Proxy.Protocol == ProxyProtocol.Http)
        {
            _config.Proxy.HttpPort = _config.Proxy.Port;
        }

        SyncPasswordBox();
        if (rebindUi)
        {
            // Avoid rebinding while a control event is on the stack — that crashed Settings toggles.
            DataContext = null;
            DataContext = _config;
            SyncProtocolBox();
            RefreshExtraFields();
        }
    }

    private void ApplyLocalization()
    {
        StartButton.Content = Loc.T("app.start");
        StopButton.Content = Loc.T("app.stop");
        NavConfigLabel.Text = Loc.T("app.nav.config");
        NavRuntimeLabel.Text = Loc.T("app.nav.runtime");
        NavSystemLabel.Text = Loc.T("app.nav.system");
        NavProxy.Content = Loc.T("app.tab.proxy");
        NavRules.Content = Loc.T("app.tab.rules");
        NavBypass.Content = Loc.T("app.tab.bypass");
        NavLog.Content = Loc.T("app.tab.log");
        NavSettings.Content = Loc.T("app.tab.settings");
        ProfileTitle.Text = Loc.T("app.profile");
        BtnAddProfile.Content = Loc.T("app.profile.add");
        BtnRemoveProfile.Content = Loc.T("app.profile.remove");
        HostLabel.Text = Loc.T("app.host");
        PortLabel.Text = Loc.T("app.port");
        UserLabel.Text = Loc.T("app.user");
        PassLabel.Text = Loc.T("app.pass");
        ProtocolLabel.Text = Loc.T("app.protocol");
        AllTrafficBox.Content = Loc.T("app.allTraffic");
        BtnTestProxy.Content = Loc.T("app.test");
        BtnPasteProxy.Content = Loc.T("app.proxy.paste");
        BtnPasteProfile.Content = Loc.T("app.proxy.pasteProfile");
        BtnExportDiag.Content = Loc.T("app.log.export");
        BtnImportProxy.Content = Loc.T("app.proxy.import");
        ExtraHint.Text = Loc.T("app.proxy.extra");
        BtnSave.Content = Loc.T("app.save");
        ReadyLabel.Text = Loc.T("app.readiness");
        VersionLabel.Text = Loc.T("app.version");
        BtnUpdateComponents.Content = Loc.T("app.update.components");
        BtnCheckUpdate.Content = Loc.T("app.update.check");
        BtnDiagnose.Content = Loc.T("app.diagnose");
        StateTitle.Text = Loc.T("app.runtime");
        RulesTitle.Text = Loc.T("app.rules.title");
        RulesHint.Text = Loc.T("app.rules.hint");
        BtnAddProcess.Content = Loc.T("app.rules.process");
        BtnAddExe.Content = Loc.T("app.rules.exe");
        BtnAddFolder.Content = Loc.T("app.rules.folder");
        BtnImportRules.Content = Loc.T("app.rules.import");
        BypassTitle.Text = Loc.T("app.bypass.title");
        BypassHint.Text = Loc.T("app.bypass.hint");
        BtnAddBypass.Content = Loc.T("app.bypass.add");
        LogTitle.Text = Loc.T("app.log");
        LogFilterAll.Content = Loc.T("app.log.all");
        LogFilterErrors.Content = Loc.T("app.log.errors");
        LogFilterInfo.Content = Loc.T("app.log.info");
        BtnCopyLog.Content = Loc.T("app.log.copy");
        BtnReportIssue.Content = Loc.T("app.log.report");
        BtnAddBypassHint.Content = Loc.T("app.log.addBypass");
        BtnClearLog.Content = Loc.T("app.log.clear");
        SettingsBehavior.Text = Loc.T("app.settings.behavior");
        SettingsLanguageLabel.Text = Loc.T("app.settings.language");
        LogLevelLabel.Text = Loc.T("app.settings.logLevel");
        AutostartBox.Content = Loc.T("app.settings.autostart");
        AutostartHint.Text = Loc.T("app.settings.autostart.hint");
        StartOnLaunchBox.Content = Loc.T("app.settings.startOnLaunch");
        MinTrayBox.Content = Loc.T("app.settings.minTray");
        CloseTrayBox.Content = Loc.T("app.settings.closeTray");
        ReconnectBox.Content = Loc.T("app.settings.reconnect");
        BtnOnboarding.Content = Loc.T("app.settings.onboarding");
        ColRuleType.Header = Loc.T("app.rules.col.type");
        ColRulePath.Header = Loc.T("app.rules.col.path");
        _tray.SetProfiles(_config.Profiles.ToList(), _config.ActiveProfileId);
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
        var tag = _config.Proxy.Protocol.ToString();
        for (var i = 0; i < ProtocolBox.Items.Count; i++)
        {
            if (ProtocolBox.Items[i] is ComboBoxItem item
                && string.Equals(item.Tag?.ToString(), tag, StringComparison.OrdinalIgnoreCase))
            {
                ProtocolBox.SelectedIndex = i;
                _syncingProtocol = false;
                RefreshExtraFields();
                return;
            }
        }

        ProtocolBox.SelectedIndex = 0;
        _syncingProtocol = false;
        RefreshExtraFields();
    }

    private void SyncLogLevelBox()
    {
        _syncingLogLevel = true;
        var level = string.IsNullOrWhiteSpace(_config.LogLevel) ? "info" : _config.LogLevel;
        for (var i = 0; i < LogLevelBox.Items.Count; i++)
        {
            if (LogLevelBox.Items[i] is ComboBoxItem item
                && string.Equals(item.Tag?.ToString(), level, StringComparison.OrdinalIgnoreCase))
            {
                LogLevelBox.SelectedIndex = i;
                _syncingLogLevel = false;
                return;
            }
        }

        LogLevelBox.SelectedIndex = 0;
        _syncingLogLevel = false;
    }

    private void RefreshExtraFields()
    {
        if (ExtraFieldsPanel is null)
        {
            return;
        }

        ExtraFieldsPanel.Visibility = _config.Proxy.Protocol is ProxyProtocol.Http or ProxyProtocol.Socks5
            ? Visibility.Collapsed
            : Visibility.Visible;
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

        StartButton.IsEnabled = !running;
        StopButton.IsEnabled = running;
        var ready = _downloader.IsInstalled()
            ? Loc.T("app.ready.ok")
            : Loc.T("app.ready.pending");
        ReadyText.Text = ready;
        StatusBarReady.Text = ready;
        StatusBarEndpoint.Text = $"{_config.Proxy.Protocol} {_config.Proxy.Host}:{_config.Proxy.Port}";
        StatusBarMode.Text = _config.ProxyAllTraffic ? Loc.T("app.subtitle.all") : Loc.T("app.subtitle.rules");
        StatusBarHint.Text = BuildTrafficHint(running);
        SubtitleText.Text = StatusBarMode.Text;
        _tray.SetStatus(running, running ? Loc.T("app.tray.tip.run") : Loc.T("app.tray.tip.stop"));

        if (running)
        {
            StatusText.Text = Loc.T("app.status.running");
            StatusText.Foreground = (Brush)FindResource("Ok");
            StatusDot.Fill = (Brush)FindResource("Ok");
            StatusPill.Background = (Brush)FindResource("OkSoft");
            StatusPill.BorderBrush = (Brush)FindResource("Ok");
        }
        else
        {
            StatusText.Text = Loc.T("app.status.stop");
            StatusText.Foreground = (Brush)FindResource("Muted");
            StatusDot.Fill = (Brush)FindResource("Muted");
            StatusPill.Background = (Brush)FindResource("SurfaceRaised");
            StatusPill.BorderBrush = (Brush)FindResource("Line");
        }
    }

    private string BuildTrafficHint(bool running)
    {
        if (!Elevation.IsElevated())
        {
            return Loc.T("app.hint.needAdmin");
        }

        if (running)
        {
            return Loc.T("app.hint.running");
        }

        if (!_downloader.IsInstalled())
        {
            return Loc.T("app.hint.engineMissing");
        }

        if (string.IsNullOrWhiteSpace(_config.Proxy.Host)
            && string.IsNullOrWhiteSpace(_config.Proxy.WgPrivateKey))
        {
            return Loc.T("app.hint.noHost");
        }

        var enabledRules = _config.Rules.Count(r => r.Enabled && !string.IsNullOrWhiteSpace(r.Path));
        if (!_config.ProxyAllTraffic && enabledRules == 0)
        {
            return Loc.T("app.hint.noRules");
        }

        return Loc.T("app.hint.stopped");
    }

    private void TrayBalloon(string text)
    {
        if (_quietMode)
        {
            return;
        }

        _tray.Balloon("Proxilience", text);
    }

    private void Nav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is string tag)
        {
            ShowSection(tag);
        }
    }

    private void ShowSection(string section)
    {
        PanelProxy.Visibility = section == "proxy" ? Visibility.Visible : Visibility.Collapsed;
        PanelRules.Visibility = section == "rules" ? Visibility.Visible : Visibility.Collapsed;
        PanelBypass.Visibility = section == "bypass" ? Visibility.Visible : Visibility.Collapsed;
        PanelLog.Visibility = section == "log" ? Visibility.Visible : Visibility.Collapsed;
        PanelSettings.Visibility = section == "settings" ? Visibility.Visible : Visibility.Collapsed;

        SetNavStyle(NavProxy, section == "proxy");
        SetNavStyle(NavRules, section == "rules");
        SetNavStyle(NavBypass, section == "bypass");
        SetNavStyle(NavLog, section == "log");
        SetNavStyle(NavSettings, section == "settings");
    }

    private void SetNavStyle(System.Windows.Controls.Button btn, bool active)
    {
        btn.Style = (Style)FindResource(active ? "NavBtnActive" : "NavBtn");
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

        if (LooksLikeError(text))
        {
            kind = "error";
        }

        if (_quietMode && kind != "error")
        {
            return;
        }

        if (string.Equals(_config.LogLevel, "error", StringComparison.OrdinalIgnoreCase) && kind != "error")
        {
            return;
        }

        if (string.Equals(_config.LogLevel, "warn", StringComparison.OrdinalIgnoreCase)
            && kind is not ("error" or "warn"))
        {
            // keep info unless quiet; warn filter is soft for UI buffer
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

    private void PasteProxy_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!Clipboard.ContainsText())
            {
                MessageBox.Show(this, Loc.T("svc.import.empty"), "Proxilience",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            ApplyImported(ProxyImportService.ImportText(Clipboard.GetText()));
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Proxilience", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void PasteProfile_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!Clipboard.ContainsText())
            {
                MessageBox.Show(this, Loc.T("svc.import.empty"), "Proxilience",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var imported = ProxyImportService.ImportText(Clipboard.GetText());
            PersistFieldsToActive(rebindUi: false);
            var name = string.IsNullOrWhiteSpace(imported.Summary)
                ? string.Format(Loc.T("app.profile.defaultName"), _config.Profiles.Count + 1)
                : Truncate(imported.Summary, 40);
            var profile = new ProxyProfile
            {
                Name = name,
                Proxy = imported.Settings
            };
            EnsureProxyDefaults(profile.Proxy);
            _config.Profiles.Add(profile);
            _config.ActiveProfileId = profile.Id;
            _config.SyncProxyFromActiveProfile();
            DataContext = null;
            DataContext = _config;
            SyncPasswordBox();
            SyncProtocolBox();
            SyncProfileBox();
            RefreshExtraFields();
            _tray.SetProfiles(_config.Profiles.ToList(), _config.ActiveProfileId);
            Persist();
            AppendLog(string.Format(Loc.T("app.proxy.pasteProfile.ok"), profile.Name));
            RefreshUiState();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Proxilience", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ImportProxy_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = Loc.T("app.proxy.import"),
            Filter = Loc.T("app.dialog.proxyFilter")
        };
        if (dlg.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            ApplyImported(ProxyImportService.ImportFile(dlg.FileName));
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Proxilience", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ApplyImported(ProxyImportService.ImportResult result)
    {
        PersistFieldsToActive(rebindUi: false);
        _config.Proxy = result.Settings;
        _config.SyncActiveProfileFromProxy();
        EnsureProxyDefaults(_config.Proxy);
        DataContext = null;
        DataContext = _config;
        SyncPasswordBox();
        SyncProtocolBox();
        RefreshExtraFields();
        Persist();
        AppendLog(string.Format(Loc.T("app.proxy.imported"), result.Summary));
    }

    private async Task SwitchProfileFromTrayAsync(string profileId)
    {
        var profile = _config.Profiles.FirstOrDefault(p => p.Id == profileId);
        if (profile is null || profile.Id == _config.ActiveProfileId)
        {
            return;
        }

        var wasRunning = _engine.IsRunning;
        if (wasRunning)
        {
            _engine.Stop();
        }

        PersistFieldsToActive(rebindUi: false);
        _config.ActiveProfileId = profile.Id;
        _config.SyncProxyFromActiveProfile();
        EnsureProxyDefaults(_config.Proxy);
        DataContext = null;
        DataContext = _config;
        SyncPasswordBox();
        SyncProtocolBox();
        SyncProfileBox();
        RefreshExtraFields();
        _tray.SetProfiles(_config.Profiles.ToList(), _config.ActiveProfileId);
        Persist();
        AppendLog(string.Format(Loc.T("app.profile.switched"), profile.Name));

        if (wasRunning)
        {
            await StartInternalAsync();
        }
    }

    private void LogLevelBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingLogLevel || LogLevelBox.SelectedItem is not ComboBoxItem item)
        {
            return;
        }

        _config.LogLevel = item.Tag?.ToString() ?? "info";
        if (_uiReady)
        {
            Persist();
        }
    }

    private async void Diagnose_Click(object sender, RoutedEventArgs e)
    {
        AppendLog(Loc.T("app.diagnose.start"));
        var admin = new WindowsPrincipal(WindowsIdentity.GetCurrent())
            .IsInRole(WindowsBuiltInRole.Administrator);
        AppendLog(admin ? Loc.T("app.diagnose.adminOk") : Loc.T("app.diagnose.adminFail"),
            admin ? "info" : "error");

        var engineOk = _downloader.IsInstalled();
        AppendLog(engineOk ? Loc.T("app.diagnose.engineOk") : Loc.T("app.diagnose.engineFail"),
            engineOk ? "info" : "error");

        try
        {
            ProxyEndpointParser.Validate(_config.Proxy);
            AppendLog(string.Format(Loc.T("app.diagnose.endpoint"), _config.Proxy.Protocol,
                _config.Proxy.Host, _config.Proxy.Port));
            var result = await ProxyTester.TestAsync(_config.Proxy);
            AppendLog(result.Message, result.Ok ? "info" : "error");
        }
        catch (Exception ex)
        {
            AppendLog(ex.Message, "error");
        }

        AppendLog(Loc.T("app.diagnose.done"));
    }

    private void ReportIssue_Click(object sender, RoutedEventArgs e)
    {
        var body = BuildSupportBundle(redact: true);
        try
        {
            Clipboard.SetText(body);
        }
        catch
        {
            // ignore
        }

        var url =
            "https://github.com/dolvyx/Proxilience/issues/new?template=bug_report.yml&title="
            + Uri.EscapeDataString("Support: Proxilience " + AppUpdater.CurrentVersion)
            + "&body="
            + Uri.EscapeDataString("```\n" + Truncate(body, 3500) + "\n```");
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppendLog(ex.Message, "error");
        }

        AppendLog(Loc.T("app.log.reportOpened"));
    }

    private void ExportDiagnostics_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = Loc.T("app.diagnose.exportTitle"),
            Filter = Loc.T("app.diagnose.exportFilter"),
            FileName = $"proxilience-diag-{DateTime.Now:yyyyMMdd-HHmmss}.txt",
            AddExtension = true,
            DefaultExt = ".txt"
        };
        if (dlg.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            File.WriteAllText(dlg.FileName, BuildSupportBundle(redact: true));
            AppendLog(string.Format(Loc.T("app.log.exported"), dlg.FileName));
        }
        catch (Exception ex)
        {
            AppendLog(ex.Message, "error");
            ShowBanner(ex.Message, danger: true);
        }
    }

    private void AddBypassFromLog_Click(object sender, RoutedEventArgs e)
    {
        var host = ExtractHostHint(_log.Select(l => l.Text).Reverse());
        if (string.IsNullOrWhiteSpace(host))
        {
            MessageBox.Show(this, Loc.T("app.bypass.hintNone"), "Proxilience",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (_config.BypassHosts.Any(h => string.Equals(h, host, StringComparison.OrdinalIgnoreCase)))
        {
            AppendLog(string.Format(Loc.T("app.bypass.exists"), host));
            return;
        }

        _config.BypassHosts.Add(host);
        Persist();
        AppendLog(string.Format(Loc.T("app.bypass.added"), host));
    }

    private string BuildSupportBundle(bool redact)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Proxilience {AppUpdater.CurrentVersion}");
        sb.AppendLine(Environment.OSVersion.ToString());
        sb.AppendLine($"Elevated={Elevation.IsElevated()} EngineInstalled={_downloader.IsInstalled()} Running={_engine.IsRunning}");
        sb.AppendLine($"Autostart={AutostartService.IsEnabled()} Quiet={_quietMode}");
        sb.AppendLine($"Lang={Loc.Code} Protocol={_config.Proxy.Protocol} Host={_config.Proxy.Host} Port={_config.Proxy.Port}");
        sb.AppendLine($"AllTraffic={_config.ProxyAllTraffic} Rules={_config.Rules.Count(r => r.Enabled)} Profiles={_config.Profiles.Count}");
        sb.AppendLine($"Hint={BuildTrafficHint(_engine.IsRunning)}");
        if (!redact)
        {
            sb.AppendLine($"User={_config.Proxy.Username}");
        }

        sb.AppendLine("--- log ---");
        foreach (var line in _log.TakeLast(120))
        {
            var text = line.Text;
            if (redact)
            {
                text = Regex.Replace(text, @"(password|pass|key)=([^\s]+)", "$1=***", RegexOptions.IgnoreCase);
            }

            sb.AppendLine($"[{line.Time}] [{line.Kind}] {text}");
        }

        try
        {
            if (File.Exists(_engine.LogPath))
            {
                sb.AppendLine("--- sing-box tail ---");
                foreach (var line in File.ReadLines(_engine.LogPath).TakeLast(40))
                {
                    var text = redact
                        ? Regex.Replace(line, @"(password|pass|key)=([^\s]+)", "$1=***", RegexOptions.IgnoreCase)
                        : line;
                    sb.AppendLine(text);
                }
            }
        }
        catch
        {
            // ignore
        }

        return sb.ToString();
    }

    private static string Truncate(string s, int max) =>
        s.Length <= max ? s : s[..max] + "…";

    private static string? ExtractHostHint(IEnumerable<string> lines)
    {
        var rx = new Regex(@"\b([a-z0-9]([a-z0-9\-]{0,61}[a-z0-9])?\.)+[a-z]{2,}\b", RegexOptions.IgnoreCase);
        foreach (var line in lines)
        {
            foreach (Match m in rx.Matches(line))
            {
                var host = m.Value.Trim('.').ToLowerInvariant();
                if (host is "api.ipify.org" or "github.com" or "githubusercontent.com")
                {
                    continue;
                }

                return host;
            }
        }

        return null;
    }

    private static bool LooksLikeError(string text)
    {
        if (text.Contains("error", StringComparison.OrdinalIgnoreCase)
            || text.Contains("FATAL", StringComparison.OrdinalIgnoreCase)
            || text.Contains("fail", StringComparison.OrdinalIgnoreCase)
            || text.Contains("exception", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // Match localized engine/user-facing failure lines in the active language.
        ReadOnlySpan<string> markers =
        [
            Loc.T("svc.engine.unexpected"),
            Loc.T("svc.engine.startFail"),
            Loc.T("svc.engine.restartFail"),
            Loc.T("svc.engine.stopErr").Split('{')[0],
            Loc.T("svc.engine.exitCode").Split('{')[0],
            Loc.T("svc.engine.crashAgain").Split('{')[0],
            Loc.T("app.test.fail").Split('{')[0],
            Loc.T("app.reconnect.fail"),
            Loc.T("app.reconnect.off"),
            Loc.T("svc.upd.fail").Split('{')[0],
        ];

        foreach (var marker in markers)
        {
            if (!string.IsNullOrWhiteSpace(marker)
                && text.Contains(marker, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
