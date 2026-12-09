using System.Diagnostics;
using System.IO;
using System.Text;
using Proxilience.Models;

namespace Proxilience.Services;

public sealed class ProxyEngine : IDisposable
{
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    private readonly SingBoxDownloader _downloader = new();
    private Process? _process;
    private readonly string _runtimeDir;
    private readonly string _logPath;

    public ProxyEngine()
    {
        _runtimeDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Proxilience",
            "runtime");
        Directory.CreateDirectory(_runtimeDir);
        _logPath = Path.Combine(_runtimeDir, "sing-box.log");
    }

    public bool IsRunning => _process is { HasExited: false };
    public string ConfigPath => Path.Combine(_runtimeDir, "config.json");
    public string EnginePath => _downloader.ExecutablePath;
    public string LogPath => _logPath;

    public event Action<string>? LogReceived;
    public event Action? StateChanged;

    public async Task StartAsync(AppConfig config, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        if (IsRunning)
        {
            throw new InvalidOperationException("Прокси уже запущен.");
        }

        if (!Elevation.IsElevated())
        {
            throw new InvalidOperationException("Для TUN нужны права администратора.");
        }

        progress?.Report("Чищу старые процессы sing-box / TUN…");
        await CleanupOrphansAsync(progress, ct);

        await _downloader.EnsureInstalledAsync(progress, force: false, ct);

        ProxyEndpointParser.Normalize(config.Proxy);
        var json = SingBoxConfigBuilder.Build(config);
        WriteConfigNoBom(json);
        StripBomIfPresent(ConfigPath);

        var enabledCount = config.Rules.Count(r => r.Enabled && !string.IsNullOrWhiteSpace(r.Path));
        var global = config.ProxyAllTraffic || enabledCount == 0;
        progress?.Report($"{config.Proxy.Protocol} → {config.Proxy.Host}:{config.Proxy.Port}");
        progress?.Report(global ? "Режим: весь трафик" : $"Режим: {enabledCount} правил");

        await CheckConfigAsync(ct);

        TryDelete(_logPath);

        var startInfo = new ProcessStartInfo
        {
            FileName = _downloader.ExecutablePath,
            WorkingDirectory = _downloader.EngineDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        startInfo.ArgumentList.Add("run");
        startInfo.ArgumentList.Add("-c");
        startInfo.ArgumentList.Add(ConfigPath);
        startInfo.ArgumentList.Add("-D");
        startInfo.ArgumentList.Add(_downloader.EngineDirectory);

        _process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        _process.OutputDataReceived += (_, e) =>
        {
            if (!string.IsNullOrWhiteSpace(e.Data))
            {
                AppendEngineLog(e.Data);
            }
        };
        _process.ErrorDataReceived += (_, e) =>
        {
            if (!string.IsNullOrWhiteSpace(e.Data))
            {
                AppendEngineLog(e.Data);
            }
        };
        _process.Exited += (_, _) =>
        {
            LogReceived?.Invoke("Движок остановлен");
            StateChanged?.Invoke();
        };

        if (!_process.Start())
        {
            _process.Dispose();
            _process = null;
            throw new InvalidOperationException("Не удалось запустить sing-box.");
        }

        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();
        LogReceived?.Invoke("TUN запущен");
        StateChanged?.Invoke();

        await Task.Delay(1500, ct);
        if (_process.HasExited)
        {
            var code = _process.ExitCode;
            var tail = ReadLogTail();
            _process.Dispose();
            _process = null;
            StateChanged?.Invoke();

            // One retry after another cleanup — classic stuck wintun adapter.
            if (tail.Contains("already exists", StringComparison.OrdinalIgnoreCase)
                || tail.Contains("Cannot create a file", StringComparison.OrdinalIgnoreCase))
            {
                progress?.Report("TUN занят — повторная очистка…");
                await CleanupOrphansAsync(progress, ct);
                await Task.Delay(2000, ct);
                await StartFreshAsync(ct);
                return;
            }

            throw new InvalidOperationException(
                $"sing-box завершился (код {code}).{(string.IsNullOrWhiteSpace(tail) ? "" : "\n" + StripAnsi(tail))}");
        }
    }

    public void Stop()
    {
        try
        {
            if (_process is { HasExited: false })
            {
                _process.Kill(entireProcessTree: true);
                _process.WaitForExit(5000);
            }
        }
        catch (Exception ex)
        {
            LogReceived?.Invoke($"Стоп: {ex.Message}");
        }
        finally
        {
            _process?.Dispose();
            _process = null;
            KillOrphanSingBox();
            StateChanged?.Invoke();
        }
    }

    public void Dispose() => Stop();

    private async Task StartFreshAsync(CancellationToken ct)
    {
        TryDelete(_logPath);

        var startInfo = new ProcessStartInfo
        {
            FileName = _downloader.ExecutablePath,
            WorkingDirectory = _downloader.EngineDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        startInfo.ArgumentList.Add("run");
        startInfo.ArgumentList.Add("-c");
        startInfo.ArgumentList.Add(ConfigPath);
        startInfo.ArgumentList.Add("-D");
        startInfo.ArgumentList.Add(_downloader.EngineDirectory);

        _process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        _process.OutputDataReceived += (_, e) =>
        {
            if (!string.IsNullOrWhiteSpace(e.Data))
            {
                AppendEngineLog(e.Data);
            }
        };
        _process.ErrorDataReceived += (_, e) =>
        {
            if (!string.IsNullOrWhiteSpace(e.Data))
            {
                AppendEngineLog(e.Data);
            }
        };
        _process.Exited += (_, _) =>
        {
            LogReceived?.Invoke("Движок остановлен");
            StateChanged?.Invoke();
        };

        if (!_process.Start())
        {
            _process.Dispose();
            _process = null;
            throw new InvalidOperationException("Не удалось перезапустить sing-box.");
        }

        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();
        LogReceived?.Invoke("TUN запущен (повтор)");
        StateChanged?.Invoke();

        await Task.Delay(2000, ct);
        if (_process.HasExited)
        {
            var code = _process.ExitCode;
            var tail = StripAnsi(ReadLogTail());
            _process.Dispose();
            _process = null;
            StateChanged?.Invoke();
            throw new InvalidOperationException(
                $"sing-box снова упал (код {code}).{(string.IsNullOrWhiteSpace(tail) ? "" : "\n" + tail)}\n" +
                "Открой Диспетчер устройств → Сетевые адаптеры и удали «Wintun» / «Proxilience», затем Старт.");
        }
    }

    private async Task CleanupOrphansAsync(IProgress<string>? progress, CancellationToken ct)
    {
        KillOrphanSingBox();
        await Task.Delay(1200, ct);
        progress?.Report("Очистка завершена");
    }

    private void KillOrphanSingBox()
    {
        try
        {
            foreach (var p in Process.GetProcessesByName("sing-box"))
            {
                try
                {
                    var path = p.MainModule?.FileName;
                    if (path is null
                        || path.StartsWith(_downloader.EngineDirectory, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(path, _downloader.ExecutablePath, StringComparison.OrdinalIgnoreCase))
                    {
                        p.Kill(entireProcessTree: true);
                        p.WaitForExit(3000);
                    }
                }
                catch
                {
                    try
                    {
                        p.Kill(entireProcessTree: true);
                    }
                    catch
                    {
                        // ignore
                    }
                }
                finally
                {
                    p.Dispose();
                }
            }
        }
        catch
        {
            // ignore
        }
    }

    private async Task CheckConfigAsync(CancellationToken ct)
    {
        var check = new ProcessStartInfo
        {
            FileName = _downloader.ExecutablePath,
            WorkingDirectory = _downloader.EngineDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        check.ArgumentList.Add("check");
        check.ArgumentList.Add("-c");
        check.ArgumentList.Add(ConfigPath);

        using var process = Process.Start(check)
                            ?? throw new InvalidOperationException("Не удалось запустить sing-box check.");
        var stdout = await process.StandardOutput.ReadToEndAsync(ct);
        var stderr = await process.StandardError.ReadToEndAsync(ct);
        await process.WaitForExitAsync(ct);

        if (process.ExitCode != 0)
        {
            var detail = StripAnsi(string.Join("\n", new[] { stdout, stderr }.Where(s => !string.IsNullOrWhiteSpace(s))));
            throw new InvalidOperationException(
                "Конфиг невалиден:\n" +
                (string.IsNullOrWhiteSpace(detail) ? $"код {process.ExitCode}" : detail.Trim()));
        }

        LogReceived?.Invoke("Конфиг OK");
    }

    private void WriteConfigNoBom(string json)
    {
        var bytes = Utf8NoBom.GetBytes(json);
        using var fs = new FileStream(ConfigPath, FileMode.Create, FileAccess.Write, FileShare.None);
        fs.Write(bytes, 0, bytes.Length);
        fs.Flush(true);
    }

    private static void StripBomIfPresent(string path)
    {
        var bytes = File.ReadAllBytes(path);
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            File.WriteAllBytes(path, bytes.AsSpan(3).ToArray());
        }
    }

    private void AppendEngineLog(string line)
    {
        var clean = StripAnsi(line);
        try
        {
            File.AppendAllText(_logPath, clean + Environment.NewLine, Utf8NoBom);
        }
        catch
        {
            // ignore
        }

        LogReceived?.Invoke(clean);
    }

    private string ReadLogTail()
    {
        try
        {
            if (!File.Exists(_logPath))
            {
                return string.Empty;
            }

            return string.Join("\n", File.ReadAllLines(_logPath).TakeLast(16));
        }
        catch
        {
            return string.Empty;
        }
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

    private static string StripAnsi(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        return System.Text.RegularExpressions.Regex.Replace(text, @"\x1B\[[0-9;]*[A-Za-z]", string.Empty);
    }
}
