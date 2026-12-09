using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Proxilience.Models;

public sealed class AppConfig : INotifyPropertyChanged
{
    private bool _proxyAllTraffic = true;

    public ProxySettings Proxy { get; set; } = new();
    public ObservableCollection<ProxyRule> Rules { get; set; } = new();
    public string LogLevel { get; set; } = "info";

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

    public event PropertyChangedEventHandler? PropertyChanged;
}
