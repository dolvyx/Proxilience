using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using Proxilience.Models;
using Proxilience.Shared;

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

            if (proxy.Protocol is not (ProxyProtocol.Http or ProxyProtocol.Socks5))
            {
                sw.Stop();
                return new Result(true,
                    string.Format(Loc.T("svc.test.endpointOk"), proxy.Protocol, tcpMs),
                    sw.ElapsedMilliseconds);
            }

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
                    CheckCertificateRevocationList = false
                };

                using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(12) };
                using var response = await client.GetAsync("https://api.ipify.org?format=text", ct);
                var body = (await response.Content.ReadAsStringAsync(ct)).Trim();
                sw.Stop();

                if (!response.IsSuccessStatusCode)
                {
                    return new Result(false,
                        string.Format(Loc.T("svc.test.proxyHttp"), (int)response.StatusCode, tcpMs),
                        sw.ElapsedMilliseconds);
                }

                return new Result(true,
                    string.Format(Loc.T("svc.test.okIp"), body, sw.ElapsedMilliseconds, tcpMs),
                    sw.ElapsedMilliseconds);
            }

            await using var stream = tcp.GetStream();
            stream.ReadTimeout = 5000;
            stream.WriteTimeout = 5000;
            var greeting = new byte[] { 0x05, 0x02, 0x00, 0x02 };
            await stream.WriteAsync(greeting, ct);
            var buf = new byte[2];
            var read = await stream.ReadAsync(buf.AsMemory(0, 2), ct);
            sw.Stop();
            if (read < 2 || buf[0] != 0x05)
            {
                return new Result(false, string.Format(Loc.T("svc.test.socksBad"), tcpMs), sw.ElapsedMilliseconds);
            }

            if (buf[1] == 0xFF)
            {
                return new Result(false, string.Format(Loc.T("svc.test.socksAuth"), tcpMs), sw.ElapsedMilliseconds);
            }

            var method = buf[1] switch
            {
                0x00 => Loc.T("svc.test.methodNone"),
                0x02 => Loc.T("svc.test.methodUser"),
                _ => string.Format(Loc.T("svc.test.methodOther"), buf[1])
            };
            return new Result(true,
                string.Format(Loc.T("svc.test.okSocks"), method, sw.ElapsedMilliseconds),
                sw.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            sw.Stop();
            var msg = ex is OperationCanceledException
                ? Loc.T("svc.test.timeout")
                : ex.Message;
            return new Result(false, msg, sw.ElapsedMilliseconds);
        }
    }
}
