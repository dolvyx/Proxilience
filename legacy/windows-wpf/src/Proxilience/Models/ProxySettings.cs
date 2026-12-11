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

    // WireGuard
    private string _wgPrivateKey = string.Empty;
    private string _wgPublicKey = string.Empty;
    private string _wgPresharedKey = string.Empty;
    private string _wgLocalAddress = string.Empty;
    private string _wgDns = string.Empty;
    private string _wgAllowedIps = "0.0.0.0/0, ::/0";
    private int _wgKeepalive = 25;

    // Shadowsocks / VMess / VLESS / Trojan extras
    private string _ssMethod = "aes-256-gcm";
    private string _uuid = string.Empty;
    private int _alterId;
    private string _security = "auto";
    private string _flow = string.Empty;
    private string _network = "tcp";
    private string _sni = string.Empty;
    private bool _tlsEnabled = true;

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

            if (value == ProxyProtocol.Socks5)
            {
                Port = SocksPort > 0 ? SocksPort : 63729;
            }
            else if (value == ProxyProtocol.Http)
            {
                Port = HttpPort > 0 ? HttpPort : 63728;
            }
        }
    }

    public bool TlsToProxy
    {
        get => _tlsToProxy;
        set => SetField(ref _tlsToProxy, value);
    }

    public string WgPrivateKey
    {
        get => _wgPrivateKey;
        set => SetField(ref _wgPrivateKey, value);
    }

    public string WgPublicKey
    {
        get => _wgPublicKey;
        set => SetField(ref _wgPublicKey, value);
    }

    public string WgPresharedKey
    {
        get => _wgPresharedKey;
        set => SetField(ref _wgPresharedKey, value);
    }

    public string WgLocalAddress
    {
        get => _wgLocalAddress;
        set => SetField(ref _wgLocalAddress, value);
    }

    public string WgDns
    {
        get => _wgDns;
        set => SetField(ref _wgDns, value);
    }

    public string WgAllowedIps
    {
        get => _wgAllowedIps;
        set => SetField(ref _wgAllowedIps, value);
    }

    public int WgKeepalive
    {
        get => _wgKeepalive;
        set => SetField(ref _wgKeepalive, value);
    }

    public string SsMethod
    {
        get => _ssMethod;
        set => SetField(ref _ssMethod, value);
    }

    public string Uuid
    {
        get => _uuid;
        set => SetField(ref _uuid, value);
    }

    public int AlterId
    {
        get => _alterId;
        set => SetField(ref _alterId, value);
    }

    public string Security
    {
        get => _security;
        set => SetField(ref _security, value);
    }

    public string Flow
    {
        get => _flow;
        set => SetField(ref _flow, value);
    }

    public string Network
    {
        get => _network;
        set => SetField(ref _network, value);
    }

    public string Sni
    {
        get => _sni;
        set => SetField(ref _sni, value);
    }

    public bool TlsEnabled
    {
        get => _tlsEnabled;
        set => SetField(ref _tlsEnabled, value);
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
