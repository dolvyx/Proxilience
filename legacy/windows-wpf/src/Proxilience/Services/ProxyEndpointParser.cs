using System.Net;
using System.Text.RegularExpressions;
using Proxilience.Models;
using Proxilience.Shared;

namespace Proxilience.Services;

public static class ProxyEndpointParser
{
    private static readonly Regex HostPortUserPass = new(
        @"^(?<host>[^:\s]+):(?<port>\d{1,5}):(?<user>[^:\s]*):(?<pass>.*)$",
        RegexOptions.Compiled);

    private static readonly Regex UserPassAtHost = new(
        @"^(?<user>[^:@\s]+):(?<pass>[^@]*)@(?<host>[^:\s]+):(?<port>\d{1,5})$",
        RegexOptions.Compiled);

    private static readonly Regex HostPort = new(
        @"^(?<host>[^:\s]+):(?<port>\d{1,5})$",
        RegexOptions.Compiled);

    public static void Normalize(ProxySettings settings)
    {
        if (settings.Protocol is ProxyProtocol.WireGuard
            or ProxyProtocol.Shadowsocks
            or ProxyProtocol.Vmess
            or ProxyProtocol.Vless
            or ProxyProtocol.Trojan)
        {
            return;
        }

        var raw = (settings.Host ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(raw))
        {
            return;
        }

        if (raw.StartsWith("socks5://", StringComparison.OrdinalIgnoreCase)
            || raw.StartsWith("socks://", StringComparison.OrdinalIgnoreCase))
        {
            settings.Protocol = ProxyProtocol.Socks5;
        }

        raw = Regex.Replace(raw, @"^(https?|socks5?)://", string.Empty, RegexOptions.IgnoreCase);

        var match = UserPassAtHost.Match(raw);
        if (match.Success)
        {
            Apply(settings, match.Groups["host"].Value, match.Groups["port"].Value,
                match.Groups["user"].Value, match.Groups["pass"].Value);
            return;
        }

        match = HostPortUserPass.Match(raw);
        if (match.Success)
        {
            Apply(settings, match.Groups["host"].Value, match.Groups["port"].Value,
                match.Groups["user"].Value, match.Groups["pass"].Value);
            return;
        }

        match = HostPort.Match(raw);
        if (match.Success)
        {
            Apply(settings, match.Groups["host"].Value, match.Groups["port"].Value,
                settings.Username, settings.Password);
        }
    }

    public static void Validate(ProxySettings settings)
    {
        Normalize(settings);

        if (string.IsNullOrWhiteSpace(settings.Host))
        {
            throw new InvalidOperationException(Loc.T("svc.parse.hostRequired"));
        }

        if ((settings.Protocol is ProxyProtocol.Http or ProxyProtocol.Socks5)
            && settings.Host.Count(c => c == ':') >= 2
            && !IPAddress.TryParse(settings.Host, out _))
        {
            throw new InvalidOperationException(Loc.T("svc.parse.hostAmbiguous"));
        }

        if (settings.Port is < 1 or > 65535)
        {
            throw new InvalidOperationException(Loc.T("svc.parse.portRange"));
        }

        switch (settings.Protocol)
        {
            case ProxyProtocol.WireGuard:
                if (string.IsNullOrWhiteSpace(settings.WgPrivateKey)
                    || string.IsNullOrWhiteSpace(settings.WgPublicKey))
                {
                    throw new InvalidOperationException(Loc.T("svc.parse.wg.keys"));
                }

                break;
            case ProxyProtocol.Shadowsocks:
                if (string.IsNullOrWhiteSpace(settings.Password)
                    || string.IsNullOrWhiteSpace(settings.SsMethod))
                {
                    throw new InvalidOperationException(Loc.T("svc.parse.ss.need"));
                }

                break;
            case ProxyProtocol.Vmess:
            case ProxyProtocol.Vless:
                if (string.IsNullOrWhiteSpace(settings.Uuid))
                {
                    throw new InvalidOperationException(Loc.T("svc.parse.uuid"));
                }

                break;
            case ProxyProtocol.Trojan:
                if (string.IsNullOrWhiteSpace(settings.Password))
                {
                    throw new InvalidOperationException(Loc.T("svc.parse.trojan.pass"));
                }

                break;
        }
    }

    private static void Apply(ProxySettings settings, string host, string portText, string? user, string? pass)
    {
        if (!int.TryParse(portText, out var port) || port is < 1 or > 65535)
        {
            throw new InvalidOperationException(string.Format(Loc.T("svc.parse.badPort"), portText));
        }

        settings.Host = host.Trim();
        settings.Port = port;

        if (!string.IsNullOrWhiteSpace(user))
        {
            settings.Username = user;
        }

        if (!string.IsNullOrEmpty(user) || pass is not null)
        {
            settings.Password = pass ?? string.Empty;
        }
    }
}
