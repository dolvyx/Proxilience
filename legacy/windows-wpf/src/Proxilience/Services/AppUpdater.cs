using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using Proxilience.Shared;

namespace Proxilience.Services;

public static class AppUpdater
{
    public sealed record UpdateInfo(bool HasUpdate, string Current, string Latest, string? Url, string Message);

    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(15)
    };

    static AppUpdater()
    {
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("Proxilience/1.6.3");
    }

    public static string CurrentVersion
    {
        get
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            return v is null ? "0.0.0" : $"{v.Major}.{v.Minor}.{v.Build}";
        }
    }

    public static async Task<UpdateInfo> CheckAsync(CancellationToken ct = default)
    {
        var current = CurrentVersion;
        try
        {
            using var response = await Http.GetAsync(
                "https://api.github.com/repos/dolvyx/Proxilience/releases/latest", ct);
            if (!response.IsSuccessStatusCode)
            {
                return new UpdateInfo(false, current, current, null,
                    string.Format(Loc.T("svc.upd.github"), (int)response.StatusCode, current));
            }

            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            var tag = doc.RootElement.GetProperty("tag_name").GetString()?.TrimStart('v') ?? current;
            var url = doc.RootElement.TryGetProperty("html_url", out var html)
                ? html.GetString()
                : "https://github.com/dolvyx/Proxilience/releases";

            if (IsNewer(tag, current))
            {
                return new UpdateInfo(true, current, tag, url,
                    string.Format(Loc.T("svc.upd.available"), tag, current));
            }

            return new UpdateInfo(false, current, tag, url, string.Format(Loc.T("svc.upd.current"), current));
        }
        catch (Exception ex)
        {
            return new UpdateInfo(false, current, current, null,
                string.Format(Loc.T("svc.upd.fail"), ex.Message));
        }
    }

    private static bool IsNewer(string remote, string local)
    {
        if (!Version.TryParse(Normalize(remote), out var r))
        {
            return false;
        }

        if (!Version.TryParse(Normalize(local), out var l))
        {
            return true;
        }

        return r > l;
    }

    private static string Normalize(string v)
    {
        var parts = v.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        while (parts.Length < 3)
        {
            parts = parts.Append("0").ToArray();
        }

        return string.Join('.', parts.Take(3));
    }
}
