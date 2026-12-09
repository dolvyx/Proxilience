using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Proxilience.Services;

public sealed class SingBoxDownloader
{
    private const string ReleaseApi = "https://api.github.com/repos/SagerNet/sing-box/releases/latest";
    private const string WintunUrl = "https://www.wintun.net/builds/wintun-0.14.1.zip";

    private readonly HttpClient _http = new();

    public string EngineDirectory { get; }
    public string ExecutablePath => Path.Combine(EngineDirectory, "sing-box.exe");
    public string WintunPath => Path.Combine(EngineDirectory, "wintun.dll");

    public SingBoxDownloader()
    {
        EngineDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Proxilience",
            "engine");
        Directory.CreateDirectory(EngineDirectory);
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("Proxilience/1.0");
        _http.Timeout = TimeSpan.FromMinutes(5);
    }

    public bool IsInstalled() => File.Exists(ExecutablePath) && File.Exists(WintunPath);

    public async Task EnsureInstalledAsync(IProgress<string>? progress = null, bool force = false, CancellationToken ct = default)
    {
        if (force)
        {
            TryDelete(ExecutablePath);
            TryDelete(WintunPath);
        }

        if (!File.Exists(ExecutablePath))
        {
            await DownloadSingBoxAsync(progress, ct);
        }
        else
        {
            progress?.Report("Движок sing-box уже установлен.");
        }

        if (!File.Exists(WintunPath))
        {
            await DownloadWintunAsync(progress, ct);
        }
        else
        {
            progress?.Report("wintun.dll на месте.");
        }
    }

    private async Task DownloadSingBoxAsync(IProgress<string>? progress, CancellationToken ct)
    {
        progress?.Report("Ищу последний релиз sing-box…");
        using var releaseResponse = await _http.GetAsync(ReleaseApi, ct);
        releaseResponse.EnsureSuccessStatusCode();

        await using var releaseStream = await releaseResponse.Content.ReadAsStreamAsync(ct);
        using var releaseDoc = await JsonDocument.ParseAsync(releaseStream, cancellationToken: ct);
        var tag = releaseDoc.RootElement.GetProperty("tag_name").GetString()?.TrimStart('v')
                  ?? throw new InvalidOperationException("Не удалось определить версию sing-box.");

        var assetName = ResolveAssetName(tag);
        var assetUrl = releaseDoc.RootElement.GetProperty("assets")
            .EnumerateArray()
            .Select(a => new
            {
                Name = a.GetProperty("name").GetString(),
                Url = a.GetProperty("browser_download_url").GetString()
            })
            .FirstOrDefault(a => string.Equals(a.Name, assetName, StringComparison.OrdinalIgnoreCase))
            ?.Url;

        if (string.IsNullOrWhiteSpace(assetUrl))
        {
            throw new InvalidOperationException($"Не найден пакет {assetName} в релизе sing-box.");
        }

        var zipPath = Path.Combine(EngineDirectory, assetName);
        progress?.Report($"Скачиваю {assetName}…");
        await DownloadFileAsync(assetUrl, zipPath, ct);

        progress?.Report("Распаковываю sing-box…");
        var extractDir = Path.Combine(EngineDirectory, "extract-singbox");
        ResetDir(extractDir);
        ZipFile.ExtractToDirectory(zipPath, extractDir);

        var exe = Directory.EnumerateFiles(extractDir, "sing-box.exe", SearchOption.AllDirectories).FirstOrDefault()
                   ?? throw new InvalidOperationException("В архиве нет sing-box.exe.");
        var exeDir = Path.GetDirectoryName(exe)!;

        File.Copy(exe, ExecutablePath, overwrite: true);
        foreach (var name in new[] { "wintun.dll", "libcronet.dll" })
        {
            var src = Path.Combine(exeDir, name);
            if (File.Exists(src))
            {
                File.Copy(src, Path.Combine(EngineDirectory, name), overwrite: true);
            }
        }

        TryDelete(zipPath);
        TryDeleteDir(extractDir);
        progress?.Report("sing-box готов.");
    }

    private async Task DownloadWintunAsync(IProgress<string>? progress, CancellationToken ct)
    {
        progress?.Report("Скачиваю официальный wintun.dll (нужен для TUN)…");
        var zipPath = Path.Combine(EngineDirectory, "wintun.zip");
        await DownloadFileAsync(WintunUrl, zipPath, ct);

        var extractDir = Path.Combine(EngineDirectory, "extract-wintun");
        ResetDir(extractDir);
        ZipFile.ExtractToDirectory(zipPath, extractDir);

        var archFolder = RuntimeInformation.ProcessArchitecture switch
        {
            Architecture.X64 => "amd64",
            Architecture.Arm64 => "arm64",
            Architecture.X86 => "x86",
            _ => throw new PlatformNotSupportedException("Неподдерживаемая архитектура для wintun.")
        };

        var dll = Directory.EnumerateFiles(extractDir, "wintun.dll", SearchOption.AllDirectories)
                      .FirstOrDefault(p => p.Contains(Path.Combine("bin", archFolder), StringComparison.OrdinalIgnoreCase)
                                           || p.Contains($"\\{archFolder}\\", StringComparison.OrdinalIgnoreCase)
                                           || p.Contains($"/{archFolder}/", StringComparison.OrdinalIgnoreCase))
                  ?? Directory.EnumerateFiles(extractDir, "wintun.dll", SearchOption.AllDirectories).FirstOrDefault()
                  ?? throw new InvalidOperationException("В архиве wintun нет wintun.dll.");

        File.Copy(dll, WintunPath, overwrite: true);
        TryDelete(zipPath);
        TryDeleteDir(extractDir);
        progress?.Report("wintun.dll готов.");
    }

    private async Task DownloadFileAsync(string url, string path, CancellationToken ct)
    {
        await using var remote = await _http.GetStreamAsync(url, ct);
        await using var local = File.Create(path);
        await remote.CopyToAsync(local, ct);
    }

    private static string ResolveAssetName(string version)
    {
        var arch = RuntimeInformation.ProcessArchitecture switch
        {
            Architecture.X64 => "amd64",
            Architecture.Arm64 => "arm64",
            Architecture.X86 => "386",
            _ => throw new PlatformNotSupportedException("Неподдерживаемая архитектура процессора.")
        };

        return $"sing-box-{version}-windows-{arch}.zip";
    }

    private static void ResetDir(string path)
    {
        TryDeleteDir(path);
        Directory.CreateDirectory(path);
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // ignore
        }
    }

    private static void TryDeleteDir(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, true);
            }
        }
        catch
        {
            // ignore
        }
    }
}
