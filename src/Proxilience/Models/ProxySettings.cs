using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Proxilience.Models;

public sealed class ProxySettings : INotifyPropertyChanged
{
    private string _host = string.Empty;
    private int _port = 8080;
    private int _httpPort = 63728;
    private int _socksPort = 63729;
    private string _username = string.Empty;
    private string _password = string.Empty;
    private bool _tlsToProxy;
    private ProxyProtocol _protocol = ProxyProtocol.Http;

    public string Host
    {
        get => _host;
        set => SetField(ref _host, value);
    }

    public int Port
    {
        get => _port;
        set => SetField(ref _port, value);
    }

    public int HttpPort
    {
        get => _httpPort;
        set => SetField(ref _httpPort, value);
    }

    public int SocksPort
    {
        get => _socksPort;
        set => SetField(ref _socksPort, value);
    }

    public string Username
    {
        get => _username;
        set => SetField(ref _username, value);
    }

    public string Password
    {
        get => _password;
        set => SetField(ref _password, value);
    }

    public ProxyProtocol Protocol
    {
        get => _protocol;
        set
        {
            if (!SetField(ref _protocol, value))
            {
                return;
            }

            Port = value == ProxyProtocol.Socks5 ? SocksPort : HttpPort;
        }
    }

    /// <summary>
    /// When true, connect to the proxy endpoint over TLS (true HTTPS proxy).
    /// Ordinary HTTP CONNECT proxies that tunnel HTTPS leave this off.
    /// </summary>
    public bool TlsToProxy
    {
        get => _tlsToProxy;
        set => SetField(ref _tlsToProxy, value);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        return true;
    }
}
