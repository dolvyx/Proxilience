using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Proxilience.Models;
using Proxilience.Shared;

namespace Proxilience.Services;

public static class SingBoxConfigBuilder
{
    public static string Build(AppConfig config)
    {
        ProxyEndpointParser.Validate(config.Proxy);

        var enabledRules = config.Rules
            .Where(r => r.Enabled && !string.IsNullOrWhiteSpace(r.Path))
            .ToList();

        var globalProxy = config.ProxyAllTraffic || enabledRules.Count == 0;

        var proxyOutbound = BuildProxyOutbound(config.Proxy);

        var processNames = new JsonArray();
        var processPaths = new JsonArray();
        var processPathRegex = new JsonArray();

        if (!globalProxy)
        {
            foreach (var rule in enabledRules)
            {
                var normalized = NormalizePath(rule.Path);
                if (rule.Kind == RuleKind.Executable)
                {
                    if (Path.IsPathRooted(normalized) && File.Exists(normalized))
                    {
                        processPaths.Add(normalized);
                    }
                    else
                    {
                        var fileName = Path.GetFileName(normalized);
                        if (string.IsNullOrWhiteSpace(fileName))
                        {
                            throw new InvalidOperationException(string.Format(Loc.T("svc.rule.badExe"), rule.Path));
                        }

                        processNames.Add(fileName);
                    }
                }
                else
                {
                    processPathRegex.Add(BuildFolderRegex(normalized));
                }
            }
        }

        var routeRules = new JsonArray
        {
            new JsonObject { ["action"] = "sniff" },
            new JsonObject
            {
                ["protocol"] = "dns",
                ["action"] = "hijack-dns"
            },
            new JsonObject
            {
                ["ip_is_private"] = true,
                ["outbound"] = "direct"
            },
            new JsonObject
            {
                ["process_name"] = new JsonArray("Proxilience.exe", "sing-box.exe"),
                ["outbound"] = "direct"
            }
        };

        AddBypassRules(routeRules, config.BypassHosts);

        // HTTP CONNECT doesn't carry UDP — send UDP direct (or use SOCKS5 / tunnel for full proxy).
        if (config.Proxy.Protocol == ProxyProtocol.Http)
        {
            routeRules.Add(new JsonObject
            {
                ["network"] = "udp",
                ["outbound"] = "direct"
            });
        }

        if (!globalProxy)
        {
            if (processNames.Count > 0)
            {
                routeRules.Add(new JsonObject
                {
                    ["process_name"] = processNames,
                    ["outbound"] = "proxy"
                });
            }

            if (processPaths.Count > 0)
            {
                routeRules.Add(new JsonObject
                {
                    ["process_path"] = processPaths,
                    ["outbound"] = "proxy"
                });
            }

            if (processPathRegex.Count > 0)
            {
                routeRules.Add(new JsonObject
                {
                    ["process_path_regex"] = processPathRegex,
                    ["outbound"] = "proxy"
                });
            }
        }

        var root = new JsonObject
        {
            ["log"] = new JsonObject
            {
                ["level"] = string.IsNullOrWhiteSpace(config.LogLevel) ? "info" : config.LogLevel,
                ["timestamp"] = true
            },
            ["dns"] = new JsonObject
            {
                ["servers"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["type"] = "local",
                        ["tag"] = "local"
                    }
                },
                ["strategy"] = "prefer_ipv4"
            },
            ["inbounds"] = new JsonArray
            {
                new JsonObject
                {
                    ["type"] = "tun",
                    ["tag"] = "tun-in",
                    // No fixed interface_name — avoids "file already exists" on stuck Wintun adapters.
                    ["address"] = new JsonArray("172.19.0.1/30"),
                    ["mtu"] = 1500,
                    ["auto_route"] = true,
                    ["strict_route"] = true
                }
            },
            ["outbounds"] = new JsonArray
            {
                proxyOutbound,
                new JsonObject
                {
                    ["type"] = "direct",
                    ["tag"] = "direct"
                }
            },
            ["route"] = new JsonObject
            {
                ["rules"] = routeRules,
                ["final"] = globalProxy ? "proxy" : "direct",
                ["auto_detect_interface"] = true
            }
        };

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            root.WriteTo(writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static JsonObject BuildProxyOutbound(ProxySettings proxy)
    {
        return proxy.Protocol switch
        {
            ProxyProtocol.Socks5 => BuildSocksHttp(proxy, socks: true),
            ProxyProtocol.Http => BuildSocksHttp(proxy, socks: false),
            ProxyProtocol.WireGuard => BuildWireGuard(proxy),
            ProxyProtocol.Shadowsocks => new JsonObject
            {
                ["type"] = "shadowsocks",
                ["tag"] = "proxy",
                ["server"] = proxy.Host.Trim(),
                ["server_port"] = proxy.Port,
                ["method"] = string.IsNullOrWhiteSpace(proxy.SsMethod) ? "aes-256-gcm" : proxy.SsMethod,
                ["password"] = proxy.Password ?? string.Empty
            },
            ProxyProtocol.Vmess => BuildVmess(proxy),
            ProxyProtocol.Vless => BuildVless(proxy),
            ProxyProtocol.Trojan => BuildTrojan(proxy),
            _ => BuildSocksHttp(proxy, socks: false)
        };
    }

    private static JsonObject BuildSocksHttp(ProxySettings proxy, bool socks)
    {
        var o = new JsonObject
        {
            ["type"] = socks ? "socks" : "http",
            ["tag"] = "proxy",
            ["server"] = proxy.Host.Trim(),
            ["server_port"] = proxy.Port
        };

        if (socks)
        {
            o["version"] = "5";
        }

        if (!string.IsNullOrWhiteSpace(proxy.Username))
        {
            o["username"] = proxy.Username;
            o["password"] = proxy.Password ?? string.Empty;
        }

        if (proxy.TlsToProxy && !socks)
        {
            o["tls"] = new JsonObject
            {
                ["enabled"] = true,
                ["server_name"] = proxy.Host.Trim()
            };
        }

        return o;
    }

    private static JsonObject BuildWireGuard(ProxySettings proxy)
    {
        var local = new JsonArray();
        foreach (var part in (proxy.WgLocalAddress ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            local.Add(part);
        }

        if (local.Count == 0)
        {
            local.Add("10.0.0.2/32");
        }

        var o = new JsonObject
        {
            ["type"] = "wireguard",
            ["tag"] = "proxy",
            ["server"] = proxy.Host.Trim(),
            ["server_port"] = proxy.Port,
            ["local_address"] = local,
            ["private_key"] = proxy.WgPrivateKey.Trim(),
            ["peer_public_key"] = proxy.WgPublicKey.Trim(),
            ["mtu"] = 1408
        };

        if (!string.IsNullOrWhiteSpace(proxy.WgPresharedKey))
        {
            o["pre_shared_key"] = proxy.WgPresharedKey.Trim();
        }

        if (proxy.WgKeepalive > 0)
        {
            o["persistent_keepalive_interval"] = proxy.WgKeepalive;
        }

        return o;
    }

    private static JsonObject BuildVmess(ProxySettings proxy)
    {
        var o = new JsonObject
        {
            ["type"] = "vmess",
            ["tag"] = "proxy",
            ["server"] = proxy.Host.Trim(),
            ["server_port"] = proxy.Port,
            ["uuid"] = proxy.Uuid.Trim(),
            ["security"] = string.IsNullOrWhiteSpace(proxy.Security) ? "auto" : proxy.Security,
            ["alter_id"] = proxy.AlterId
        };

        if (proxy.TlsEnabled)
        {
            o["tls"] = new JsonObject
            {
                ["enabled"] = true,
                ["server_name"] = string.IsNullOrWhiteSpace(proxy.Sni) ? proxy.Host.Trim() : proxy.Sni.Trim()
            };
        }

        return o;
    }

    private static JsonObject BuildVless(ProxySettings proxy)
    {
        var o = new JsonObject
        {
            ["type"] = "vless",
            ["tag"] = "proxy",
            ["server"] = proxy.Host.Trim(),
            ["server_port"] = proxy.Port,
            ["uuid"] = proxy.Uuid.Trim()
        };

        if (!string.IsNullOrWhiteSpace(proxy.Flow))
        {
            o["flow"] = proxy.Flow.Trim();
        }

        if (proxy.TlsEnabled)
        {
            o["tls"] = new JsonObject
            {
                ["enabled"] = true,
                ["server_name"] = string.IsNullOrWhiteSpace(proxy.Sni) ? proxy.Host.Trim() : proxy.Sni.Trim()
            };
        }

        return o;
    }

    private static JsonObject BuildTrojan(ProxySettings proxy)
    {
        var o = new JsonObject
        {
            ["type"] = "trojan",
            ["tag"] = "proxy",
            ["server"] = proxy.Host.Trim(),
            ["server_port"] = proxy.Port,
            ["password"] = proxy.Password ?? string.Empty,
            ["tls"] = new JsonObject
            {
                ["enabled"] = true,
                ["server_name"] = string.IsNullOrWhiteSpace(proxy.Sni) ? proxy.Host.Trim() : proxy.Sni.Trim()
            }
        };
        return o;
    }

    private static void AddBypassRules(JsonArray routeRules, IEnumerable<string> bypassHosts)
    {
        var domains = new JsonArray();
        var suffixes = new JsonArray();
        var cidrs = new JsonArray();

        foreach (var raw in bypassHosts)
        {
            var item = (raw ?? string.Empty).Trim();
            if (item.Length == 0 || item.StartsWith('#'))
            {
                continue;
            }

            if (LooksLikeCidrOrIp(item))
            {
                cidrs.Add(item.Contains('/') ? item : item + "/32");
                continue;
            }

            if (item.StartsWith('.'))
            {
                suffixes.Add(item.TrimStart('.'));
            }
            else if (item.StartsWith("*."))
            {
                suffixes.Add(item[2..]);
            }
            else
            {
                domains.Add(item);
                suffixes.Add(item);
            }
        }

        if (domains.Count > 0)
        {
            routeRules.Add(new JsonObject { ["domain"] = domains, ["outbound"] = "direct" });
        }

        if (suffixes.Count > 0)
        {
            routeRules.Add(new JsonObject { ["domain_suffix"] = suffixes, ["outbound"] = "direct" });
        }

        if (cidrs.Count > 0)
        {
            routeRules.Add(new JsonObject { ["ip_cidr"] = cidrs, ["outbound"] = "direct" });
        }
    }

    private static bool LooksLikeCidrOrIp(string value)
    {
        var host = value.Contains('/') ? value.Split('/')[0] : value;
        return System.Net.IPAddress.TryParse(host, out _);
    }

    private static string NormalizePath(string path)
    {
        var trimmed = path.Trim().Trim('"');
        try
        {
            return Path.GetFullPath(trimmed);
        }
        catch
        {
            return trimmed;
        }
    }

    private static string BuildFolderRegex(string folderPath)
    {
        var full = NormalizePath(folderPath).TrimEnd('\\', '/');
        var escaped = Regex.Escape(full);
        return $"(?i)^{escaped}\\\\.+\\.exe$";
    }
}
