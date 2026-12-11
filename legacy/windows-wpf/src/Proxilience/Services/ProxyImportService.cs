using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Proxilience.Models;
using Proxilience.Shared;

namespace Proxilience.Services;

public static class ProxyImportService
{
    public sealed record ImportResult(ProxySettings Settings, string Summary);

    public static ImportResult ImportText(string raw)
    {
        var text = (raw ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            throw new InvalidOperationException(Loc.T("svc.import.empty"));
        }

        if (text.Contains("[Interface]", StringComparison.OrdinalIgnoreCase)
            && text.Contains("[Peer]", StringComparison.OrdinalIgnoreCase))
        {
            return ImportWireGuardConf(text);
        }

        if (text.Contains("proxies:", StringComparison.OrdinalIgnoreCase)
            && (text.Contains("type:", StringComparison.OrdinalIgnoreCase) || text.Contains("- {")))
        {
            return ImportClashYaml(text);
        }

        var line = FirstMeaningfulLine(text);
        if (line.StartsWith("ss://", StringComparison.OrdinalIgnoreCase))
        {
            return ImportShadowsocksUri(line);
        }

        if (line.StartsWith("vmess://", StringComparison.OrdinalIgnoreCase))
        {
            return ImportVmessUri(line);
        }

        if (line.StartsWith("vless://", StringComparison.OrdinalIgnoreCase))
        {
            return ImportVlessUri(line);
        }

        if (line.StartsWith("trojan://", StringComparison.OrdinalIgnoreCase))
        {
            return ImportTrojanUri(line);
        }

        if (line.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || line.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            || line.StartsWith("socks://", StringComparison.OrdinalIgnoreCase)
            || line.StartsWith("socks5://", StringComparison.OrdinalIgnoreCase)
            || LooksLikeEndpoint(line))
        {
            return ImportHttpSocks(line);
        }

        throw new InvalidOperationException(Loc.T("svc.import.unsupported"));
    }

    public static ImportResult ImportFile(string path)
    {
        var text = File.ReadAllText(path);
        return ImportText(text);
    }

    private static ImportResult ImportHttpSocks(string line)
    {
        var settings = new ProxySettings();
        var lower = line.ToLowerInvariant();
        if (lower.StartsWith("socks5://") || lower.StartsWith("socks://"))
        {
            settings.Protocol = ProxyProtocol.Socks5;
        }
        else
        {
            settings.Protocol = ProxyProtocol.Http;
        }

        settings.Host = line;
        ProxyEndpointParser.Normalize(settings);
        ProxyEndpointParser.Validate(settings);
        return new ImportResult(settings, $"{settings.Protocol} {settings.Host}:{settings.Port}");
    }

    private static ImportResult ImportWireGuardConf(string text)
    {
        var map = ParseIniSections(text);
        map.TryGetValue("Interface", out var iface);
        map.TryGetValue("Peer", out var peer);
        iface ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        peer ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (!iface.TryGetValue("PrivateKey", out var priv) || string.IsNullOrWhiteSpace(priv))
        {
            throw new InvalidOperationException(Loc.T("svc.import.wg.privateKey"));
        }

        if (!peer.TryGetValue("PublicKey", out var pub) || string.IsNullOrWhiteSpace(pub))
        {
            throw new InvalidOperationException(Loc.T("svc.import.wg.publicKey"));
        }

        if (!peer.TryGetValue("Endpoint", out var endpoint) || string.IsNullOrWhiteSpace(endpoint))
        {
            throw new InvalidOperationException(Loc.T("svc.import.wg.endpoint"));
        }

        var (host, port) = SplitHostPort(endpoint);
        var settings = new ProxySettings
        {
            Protocol = ProxyProtocol.WireGuard,
            Host = host,
            Port = port,
            WgPrivateKey = priv.Trim(),
            WgPublicKey = pub.Trim(),
            WgPresharedKey = peer.GetValueOrDefault("PresharedKey")?.Trim() ?? string.Empty,
            WgLocalAddress = iface.GetValueOrDefault("Address")?.Trim() ?? string.Empty,
            WgDns = iface.GetValueOrDefault("DNS")?.Trim() ?? string.Empty,
            WgAllowedIps = peer.GetValueOrDefault("AllowedIPs")?.Trim() ?? "0.0.0.0/0, ::/0",
            WgKeepalive = int.TryParse(peer.GetValueOrDefault("PersistentKeepalive"), out var ka) ? ka : 25
        };

        ProxyEndpointParser.Validate(settings);
        return new ImportResult(settings, $"WireGuard {host}:{port}");
    }

    private static ImportResult ImportShadowsocksUri(string uri)
    {
        // ss://BASE64(method:password@host:port)#name  OR  ss://BASE64(method:pass)@host:port
        var body = uri["ss://".Length..];
        var hash = body.IndexOf('#');
        if (hash >= 0)
        {
            body = body[..hash];
        }

        string method;
        string password;
        string host;
        int port;

        if (body.Contains('@'))
        {
            var at = body.LastIndexOf('@');
            var userInfo = DecodeBase64Url(body[..at]);
            var hp = body[(at + 1)..];
            var colon = userInfo.IndexOf(':');
            if (colon < 0)
            {
                throw new InvalidOperationException(Loc.T("svc.import.ss.bad"));
            }

            method = userInfo[..colon];
            password = userInfo[(colon + 1)..];
            (host, port) = SplitHostPort(hp);
        }
        else
        {
            var decoded = DecodeBase64Url(body);
            var at = decoded.LastIndexOf('@');
            if (at < 0)
            {
                throw new InvalidOperationException(Loc.T("svc.import.ss.bad"));
            }

            var userInfo = decoded[..at];
            var colon = userInfo.IndexOf(':');
            if (colon < 0)
            {
                throw new InvalidOperationException(Loc.T("svc.import.ss.bad"));
            }

            method = userInfo[..colon];
            password = userInfo[(colon + 1)..];
            (host, port) = SplitHostPort(decoded[(at + 1)..]);
        }

        var settings = new ProxySettings
        {
            Protocol = ProxyProtocol.Shadowsocks,
            Host = host,
            Port = port,
            Password = password,
            SsMethod = method
        };
        ProxyEndpointParser.Validate(settings);
        return new ImportResult(settings, $"Shadowsocks {host}:{port}");
    }

    private static ImportResult ImportVmessUri(string uri)
    {
        var b64 = uri["vmess://".Length..].Trim();
        var json = DecodeBase64Url(b64);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var host = root.TryGetProperty("add", out var add) ? add.GetString() ?? "" : "";
        var port = root.TryGetProperty("port", out var p)
            ? (p.ValueKind == JsonValueKind.Number ? p.GetInt32() : int.Parse(p.GetString() ?? "0"))
            : 0;
        var uuid = root.TryGetProperty("id", out var id) ? id.GetString() ?? "" : "";
        var aid = root.TryGetProperty("aid", out var a)
            ? (a.ValueKind == JsonValueKind.Number ? a.GetInt32() : int.TryParse(a.GetString(), out var ai) ? ai : 0)
            : 0;
        var net = root.TryGetProperty("net", out var n) ? n.GetString() ?? "tcp" : "tcp";
        var tls = root.TryGetProperty("tls", out var t) && !string.IsNullOrWhiteSpace(t.GetString());
        var sni = root.TryGetProperty("sni", out var s) ? s.GetString() ?? "" : "";
        var security = root.TryGetProperty("scy", out var sc) ? sc.GetString() ?? "auto" : "auto";

        var settings = new ProxySettings
        {
            Protocol = ProxyProtocol.Vmess,
            Host = host,
            Port = port,
            Uuid = uuid,
            AlterId = aid,
            Network = net,
            TlsEnabled = tls,
            Sni = string.IsNullOrWhiteSpace(sni) ? host : sni,
            Security = security
        };
        ProxyEndpointParser.Validate(settings);
        return new ImportResult(settings, $"VMess {host}:{port}");
    }

    private static ImportResult ImportVlessUri(string uri)
    {
        // vless://uuid@host:port?encryption=none&security=tls&sni=...&type=tcp#name
        var u = new Uri(uri);
        var uuid = Uri.UnescapeDataString(u.UserInfo);
        var q = ParseQuery(u.Query);
        var settings = new ProxySettings
        {
            Protocol = ProxyProtocol.Vless,
            Host = u.Host,
            Port = u.Port > 0 ? u.Port : 443,
            Uuid = uuid,
            Flow = q.GetValueOrDefault("flow") ?? string.Empty,
            Network = q.GetValueOrDefault("type") ?? "tcp",
            TlsEnabled = string.Equals(q.GetValueOrDefault("security"), "tls", StringComparison.OrdinalIgnoreCase)
                         || string.Equals(q.GetValueOrDefault("security"), "reality", StringComparison.OrdinalIgnoreCase),
            Sni = q.GetValueOrDefault("sni") ?? u.Host
        };
        ProxyEndpointParser.Validate(settings);
        return new ImportResult(settings, $"VLESS {settings.Host}:{settings.Port}");
    }

    private static ImportResult ImportTrojanUri(string uri)
    {
        // trojan://password@host:port?sni=...&security=tls#name
        var u = new Uri(uri);
        var q = ParseQuery(u.Query);
        var settings = new ProxySettings
        {
            Protocol = ProxyProtocol.Trojan,
            Host = u.Host,
            Port = u.Port > 0 ? u.Port : 443,
            Password = Uri.UnescapeDataString(u.UserInfo),
            TlsEnabled = true,
            Sni = q.GetValueOrDefault("sni") ?? u.Host,
            Network = q.GetValueOrDefault("type") ?? "tcp"
        };
        ProxyEndpointParser.Validate(settings);
        return new ImportResult(settings, $"Trojan {settings.Host}:{settings.Port}");
    }

    private static ImportResult ImportClashYaml(string text)
    {
        // Minimal YAML scrape for first supported proxy block under proxies:
        var proxiesIdx = text.IndexOf("proxies:", StringComparison.OrdinalIgnoreCase);
        if (proxiesIdx < 0)
        {
            throw new InvalidOperationException(Loc.T("svc.import.clash.none"));
        }

        var slice = text[proxiesIdx..];
        var items = Regex.Matches(slice, @"-\s*\{([^}]+)\}", RegexOptions.Singleline);
        if (items.Count == 0)
        {
            // multi-line style: - name: ...\n  type: ...
            var block = Regex.Match(slice, @"-\s+name:\s*[^\n]+\n(?:\s+[^\n]+\n)+", RegexOptions.IgnoreCase);
            if (!block.Success)
            {
                throw new InvalidOperationException(Loc.T("svc.import.clash.none"));
            }

            return ImportClashFields(ParseLooseFields(block.Value));
        }

        foreach (Match m in items)
        {
            var fields = ParseLooseFields(m.Groups[1].Value);
            if (!fields.TryGetValue("type", out var type))
            {
                continue;
            }

            try
            {
                return ImportClashFields(fields);
            }
            catch
            {
                // try next
            }
        }

        throw new InvalidOperationException(Loc.T("svc.import.clash.unsupported"));
    }

    private static ImportResult ImportClashFields(Dictionary<string, string> f)
    {
        var type = (f.GetValueOrDefault("type") ?? "").ToLowerInvariant();
        var server = f.GetValueOrDefault("server") ?? "";
        var port = int.TryParse(f.GetValueOrDefault("port"), out var p) ? p : 0;

        return type switch
        {
            "ss" or "shadowsocks" => new ImportResult(Validated(new ProxySettings
            {
                Protocol = ProxyProtocol.Shadowsocks,
                Host = server,
                Port = port,
                Password = f.GetValueOrDefault("password") ?? "",
                SsMethod = f.GetValueOrDefault("cipher") ?? f.GetValueOrDefault("method") ?? "aes-256-gcm"
            }), $"Shadowsocks {server}:{port}"),
            "vmess" => new ImportResult(Validated(new ProxySettings
            {
                Protocol = ProxyProtocol.Vmess,
                Host = server,
                Port = port,
                Uuid = f.GetValueOrDefault("uuid") ?? "",
                AlterId = int.TryParse(f.GetValueOrDefault("alterId"), out var aid) ? aid : 0,
                Network = f.GetValueOrDefault("network") ?? "tcp",
                TlsEnabled = string.Equals(f.GetValueOrDefault("tls"), "true", StringComparison.OrdinalIgnoreCase),
                Sni = f.GetValueOrDefault("servername") ?? server,
                Security = f.GetValueOrDefault("cipher") ?? "auto"
            }), $"VMess {server}:{port}"),
            "vless" => new ImportResult(Validated(new ProxySettings
            {
                Protocol = ProxyProtocol.Vless,
                Host = server,
                Port = port,
                Uuid = f.GetValueOrDefault("uuid") ?? "",
                Flow = f.GetValueOrDefault("flow") ?? "",
                Network = f.GetValueOrDefault("network") ?? "tcp",
                TlsEnabled = true,
                Sni = f.GetValueOrDefault("servername") ?? server
            }), $"VLESS {server}:{port}"),
            "trojan" => new ImportResult(Validated(new ProxySettings
            {
                Protocol = ProxyProtocol.Trojan,
                Host = server,
                Port = port,
                Password = f.GetValueOrDefault("password") ?? "",
                TlsEnabled = true,
                Sni = f.GetValueOrDefault("sni") ?? server,
                Network = f.GetValueOrDefault("network") ?? "tcp"
            }), $"Trojan {server}:{port}"),
            "wireguard" or "wg" => new ImportResult(Validated(new ProxySettings
            {
                Protocol = ProxyProtocol.WireGuard,
                Host = server,
                Port = port,
                WgPrivateKey = f.GetValueOrDefault("private-key") ?? f.GetValueOrDefault("private_key") ?? "",
                WgPublicKey = f.GetValueOrDefault("public-key") ?? f.GetValueOrDefault("public_key") ?? "",
                WgPresharedKey = f.GetValueOrDefault("pre-shared-key") ?? "",
                WgLocalAddress = f.GetValueOrDefault("ip") ?? f.GetValueOrDefault("address") ?? "",
                WgAllowedIps = f.GetValueOrDefault("allowed-ips") ?? "0.0.0.0/0"
            }), $"WireGuard {server}:{port}"),
            "http" or "https" => new ImportResult(Validated(new ProxySettings
            {
                Protocol = ProxyProtocol.Http,
                Host = server,
                Port = port,
                Username = f.GetValueOrDefault("username") ?? "",
                Password = f.GetValueOrDefault("password") ?? "",
                TlsToProxy = type == "https"
            }), $"HTTP {server}:{port}"),
            "socks5" or "socks" => new ImportResult(Validated(new ProxySettings
            {
                Protocol = ProxyProtocol.Socks5,
                Host = server,
                Port = port,
                Username = f.GetValueOrDefault("username") ?? "",
                Password = f.GetValueOrDefault("password") ?? ""
            }), $"SOCKS5 {server}:{port}"),
            _ => throw new InvalidOperationException(Loc.T("svc.import.clash.unsupported"))
        };
    }

    private static ProxySettings Validated(ProxySettings s)
    {
        ProxyEndpointParser.Validate(s);
        return s;
    }

    private static Dictionary<string, string> ParseLooseFields(string raw)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match m in Regex.Matches(raw, @"([A-Za-z0-9_-]+)\s*[:=]\s*(""[^""]*""|'[^']*'|[^,\n]+)"))
        {
            var key = m.Groups[1].Value.Trim();
            var val = m.Groups[2].Value.Trim().Trim('"', '\'');
            d[key] = val;
        }

        return d;
    }

    private static Dictionary<string, Dictionary<string, string>> ParseIniSections(string text)
    {
        var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        string? section = null;
        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#') || line.StartsWith(';'))
            {
                continue;
            }

            var sec = Regex.Match(line, @"^\[(.+)\]$");
            if (sec.Success)
            {
                section = sec.Groups[1].Value.Trim();
                if (!result.ContainsKey(section))
                {
                    result[section] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                }

                continue;
            }

            if (section is null)
            {
                continue;
            }

            var eq = line.IndexOf('=');
            if (eq <= 0)
            {
                continue;
            }

            result[section][line[..eq].Trim()] = line[(eq + 1)..].Trim();
        }

        return result;
    }

    private static (string Host, int Port) SplitHostPort(string endpoint)
    {
        endpoint = endpoint.Trim().Trim('[', ']');
        var idx = endpoint.LastIndexOf(':');
        if (idx <= 0 || idx == endpoint.Length - 1)
        {
            throw new InvalidOperationException(string.Format(Loc.T("svc.parse.badPort"), endpoint));
        }

        var host = endpoint[..idx].Trim().Trim('[', ']');
        if (!int.TryParse(endpoint[(idx + 1)..], out var port) || port is < 1 or > 65535)
        {
            throw new InvalidOperationException(string.Format(Loc.T("svc.parse.badPort"), endpoint));
        }

        return (host, port);
    }

    private static string DecodeBase64Url(string input)
    {
        var s = input.Trim().Replace('-', '+').Replace('_', '/');
        switch (s.Length % 4)
        {
            case 2: s += "=="; break;
            case 3: s += "="; break;
        }

        return Encoding.UTF8.GetString(Convert.FromBase64String(s));
    }

    private static string FirstMeaningfulLine(string text)
    {
        foreach (var line in text.Split('\n'))
        {
            var t = line.Trim();
            if (t.Length > 0 && !t.StartsWith('#'))
            {
                return t;
            }
        }

        return text.Trim();
    }

    private static bool LooksLikeEndpoint(string line) =>
        line.Contains(':') && !line.Contains(' ') && line.Length < 512;

    private static Dictionary<string, string> ParseQuery(string query)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(query))
        {
            return d;
        }

        var q = query.StartsWith('?') ? query[1..] : query;
        foreach (var part in q.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var eq = part.IndexOf('=');
            if (eq < 0)
            {
                d[Uri.UnescapeDataString(part)] = string.Empty;
            }
            else
            {
                d[Uri.UnescapeDataString(part[..eq])] = Uri.UnescapeDataString(part[(eq + 1)..]);
            }
        }

        return d;
    }
}
