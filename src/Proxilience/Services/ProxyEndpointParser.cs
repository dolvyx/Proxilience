using System.Net;
using System.Text.RegularExpressions;
using Proxilience.Models;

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

    /// <summary>
    /// Normalizes pasted proxy strings like ip:port:user:pass into discrete fields.
    /// </summary>
    public static void Normalize(ProxySettings settings)
    {
        var raw = (settings.Host ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(raw))
        {
            return;
        }

        // Strip scheme if present.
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
            throw new InvalidOperationException("Укажите хост прокси.");
        }

        // Still looks like an unparsed ip:port:user:pass blob.
        if (settings.Host.Count(c => c == ':') >= 2 && !IPAddress.TryParse(settings.Host, out _))
        {
            throw new InvalidOperationException(
                "Хост выглядит неверно. Вставьте либо host, либо строку вида ip:port:user:pass.");
        }

        if (settings.Port is < 1 or > 65535)
        {
            throw new InvalidOperationException("Порт прокси должен быть в диапазоне 1–65535.");
        }
    }

    private static void Apply(ProxySettings settings, string host, string portText, string? user, string? pass)
    {
        if (!int.TryParse(portText, out var port) || port is < 1 or > 65535)
        {
            throw new InvalidOperationException($"Некорректный порт в строке прокси: {portText}");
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
