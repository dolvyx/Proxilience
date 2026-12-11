using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace Proxilience.Models;

public sealed class AppConfig : INotifyPropertyChanged
{
    private bool _proxyAllTraffic;
    private string? _activeProfileId;
    private bool _startWithWindows;
    private bool _startProxyOnLaunch;
    private bool _minimizeToTray = true;
    private bool _closeToTray = true;
    private bool _autoReconnect = true;
    private bool _onboardingCompleted;
    private string _logFilter = "all";
    private string _uiLanguage = string.Empty;

    public ProxySettings Proxy { get; set; } = new();
    public ObservableCollection<ProxyProfile> Profiles { get; set; } = new();
    public ObservableCollection<ProxyRule> Rules { get; set; } = new();
    public ObservableCollection<string> BypassHosts { get; set; } = new();
    public string LogLevel { get; set; } = "info";

    public string UiLanguage
    {
        get => _uiLanguage;
        set
        {
            if (_uiLanguage == value)
            {
                return;
            }

            _uiLanguage = value ?? string.Empty;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UiLanguage)));
        }
    }

    public string? ActiveProfileId
    {
        get => _activeProfileId;
        set
        {
            if (_activeProfileId == value)
            {
                return;
            }

            _activeProfileId = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ActiveProfileId)));
        }
    }

    /// <summary>
    /// When true, all traffic goes through the proxy (rules are ignored for routing).
    /// </summary>
    public bool ProxyAllTraffic
    {
        get => _proxyAllTraffic;
        set
        {
            if (_proxyAllTraffic == value)
            {
                return;
            }

            _proxyAllTraffic = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ProxyAllTraffic)));
        }
    }

    public bool StartWithWindows
    {
        get => _startWithWindows;
        set
        {
            if (_startWithWindows == value)
            {
                return;
            }

            _startWithWindows = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(StartWithWindows)));
        }
    }

    public bool StartProxyOnLaunch
    {
        get => _startProxyOnLaunch;
        set
        {
            if (_startProxyOnLaunch == value)
            {
                return;
            }

            _startProxyOnLaunch = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(StartProxyOnLaunch)));
        }
    }

    public bool MinimizeToTray
    {
        get => _minimizeToTray;
        set
        {
            if (_minimizeToTray == value)
            {
                return;
            }

            _minimizeToTray = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(MinimizeToTray)));
        }
    }

    public bool CloseToTray
    {
        get => _closeToTray;
        set
        {
            if (_closeToTray == value)
            {
                return;
            }

            _closeToTray = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CloseToTray)));
        }
    }

    public bool AutoReconnect
    {
        get => _autoReconnect;
        set
        {
            if (_autoReconnect == value)
            {
                return;
            }

            _autoReconnect = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(AutoReconnect)));
        }
    }

    public bool OnboardingCompleted
    {
        get => _onboardingCompleted;
        set
        {
            if (_onboardingCompleted == value)
            {
                return;
            }

            _onboardingCompleted = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(OnboardingCompleted)));
        }
    }

    [JsonIgnore]
    public string LogFilter
    {
        get => _logFilter;
        set
        {
            if (_logFilter == value)
            {
                return;
            }

            _logFilter = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(LogFilter)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ProxyProfile? GetActiveProfile()
    {
        if (Profiles.Count == 0)
        {
            return null;
        }

        return Profiles.FirstOrDefault(p => p.Id == ActiveProfileId) ?? Profiles[0];
    }

    public void EnsureMigrated()
    {
        if (Profiles.Count == 0)
        {
            var profile = new ProxyProfile
            {
                Name = Proxilience.Shared.Loc.T("app.profile.primary"),
                Proxy = CloneProxy(Proxy)
            };
            Profiles.Add(profile);
            ActiveProfileId = profile.Id;
        }
        else if (string.IsNullOrWhiteSpace(ActiveProfileId)
                 || Profiles.All(p => p.Id != ActiveProfileId))
        {
            ActiveProfileId = Profiles[0].Id;
        }

        SyncProxyFromActiveProfile();
    }

    public void SyncProxyFromActiveProfile()
    {
        var profile = GetActiveProfile();
        if (profile is null)
        {
            return;
        }

        Proxy = profile.Proxy;
    }

    public void SyncActiveProfileFromProxy()
    {
        var profile = GetActiveProfile();
        if (profile is null)
        {
            return;
        }

        profile.Proxy = Proxy;
    }

    private static ProxySettings CloneProxy(ProxySettings source) => new()
    {
        Host = source.Host,
        Port = source.Port,
        HttpPort = source.HttpPort,
        SocksPort = source.SocksPort,
        Username = source.Username,
        Password = source.Password,
        Protocol = source.Protocol,
        TlsToProxy = source.TlsToProxy,
        WgPrivateKey = source.WgPrivateKey,
        WgPublicKey = source.WgPublicKey,
        WgPresharedKey = source.WgPresharedKey,
        WgLocalAddress = source.WgLocalAddress,
        WgDns = source.WgDns,
        WgAllowedIps = source.WgAllowedIps,
        WgKeepalive = source.WgKeepalive,
        SsMethod = source.SsMethod,
        Uuid = source.Uuid,
        AlterId = source.AlterId,
        Security = source.Security,
        Flow = source.Flow,
        Network = source.Network,
        Sni = source.Sni,
        TlsEnabled = source.TlsEnabled
    };
}
