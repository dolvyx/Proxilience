using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using Proxilience.Models;

namespace Proxilience.Services;

public static class ProxyTester
{
    public sealed record Result(bool Ok, string Message, long LatencyMs);

    public static async Task<Result> TestAsync(ProxySettings proxy, CancellationToken ct = default)
    {
        ProxyEndpointParser.Normalize(proxy);
        ProxyEndpointParser.Validate(proxy);

        var sw = Stopwatch.StartNew();
        try
        {
            using var tcp = new TcpClient();
            using var connectCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            connectCts.CancelAfter(TimeSpan.FromSeconds(8));
            await tcp.ConnectAsync(proxy.Host.Trim(), proxy.Port, connectCts.Token);
            var tcpMs = sw.ElapsedMilliseconds;

            if (proxy.Protocol == ProxyProtocol.Http)
            {
                var handler = new HttpClientHandler
                {
                    Proxy = new WebProxy($"http://{proxy.Host.Trim()}:{proxy.Port}")
                    {
                        Credentials = string.IsNullOrWhiteSpace(proxy.Username)
                            ? null
                            : new NetworkCredential(proxy.Username, proxy.Password ?? string.Empty)
                    },
                    UseProxy = true,
                    // Ordinary CONNECT tunnels; leave false unless TLS-to-proxy is set.
                    CheckCertificateRevocationList = false
                };

                using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(12) };
                using var response = await client.GetAsync("https://api.ipify.org?format=text", ct);
                var body = (await response.Content.ReadAsStringAsync(ct)).Trim();
                sw.Stop();

                if (!response.IsSuccessStatusCode)
                {
                    return new Result(false,
                        $"Прокси ответил {(int)response.StatusCode}. TCP {tcpMs} мс.",
                        sw.ElapsedMilliseconds);
                }

                return new Result(true,
                    $"OK · IP {body} · {sw.ElapsedMilliseconds} мс (TCP {tcpMs} мс)",
                    sw.ElapsedMilliseconds);
            }

            // SOCKS5: TCP reachability + greeting. Full auth/IP check needs a SOCKS client;
            // connectivity + greeting is enough to catch dead host / wrong port / auth banner.
            await using var stream = tcp.GetStream();
            stream.ReadTimeout = 5000;
            stream.WriteTimeout = 5000;
            var greeting = new byte[] { 0x05, 0x02, 0x00, 0x02 }; // no-auth + user/pass
            await stream.WriteAsync(greeting, ct);
            var buf = new byte[2];
            var read = await stream.ReadAsync(buf.AsMemory(0, 2), ct);
            sw.Stop();
            if (read < 2 || buf[0] != 0x05)
            {
                return new Result(false, $"SOCKS5 не ответил корректно. TCP {tcpMs} мс.", sw.ElapsedMilliseconds);
            }

            if (buf[1] == 0xFF)
            {
                return new Result(false, $"SOCKS5 отклонил методы auth. TCP {tcpMs} мс.", sw.ElapsedMilliseconds);
            }

            var method = buf[1] switch
            {
                0x00 => "без auth",
                0x02 => "логин/пароль",
                _ => $"метод 0x{buf[1]:X2}"
            };
            return new Result(true, $"OK · SOCKS5 ({method}) · {sw.ElapsedMilliseconds} мс", sw.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            sw.Stop();
            var msg = ex is OperationCanceledException
                ? "Таймаут соединения"
                : ex.Message;
            return new Result(false, msg, sw.ElapsedMilliseconds);
        }
    }
}
