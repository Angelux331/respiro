using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Net.Http;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;

namespace Respiro.Block;

/// <summary>
/// Cliente HTTP que puede llegar a sitios bloqueados por el propio archivo hosts (para descargar su icono):
/// si el DNS del sistema devuelve la dirección de bloqueo, resuelve con DNS sobre HTTPS (Cloudflare, luego Google).
/// </summary>
public static class Net
{
    static HttpClient? _client;
    static readonly HttpClient Doh = new(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(2) })
    {
        Timeout = TimeSpan.FromSeconds(5),
    };

    public static HttpClient Client => _client ??= Create();

    static HttpClient Create()
    {
        var handler = new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            ConnectCallback = async (ctx, ct) =>
            {
                var ip = await ResolveAsync(ctx.DnsEndPoint.Host, ct);
                var socket = new Socket(ip.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                try
                {
                    await socket.ConnectAsync(new IPEndPoint(ip, ctx.DnsEndPoint.Port), ct);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch { socket.Dispose(); throw; }
            },
        };
        var c = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(8) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0 Safari/537.36");
        c.DefaultRequestHeaders.Accept.ParseAdd("text/html,image/avif,image/webp,image/png,image/*;q=0.9,*/*;q=0.8");
        return c;
    }

    static bool IsSinkhole(IPAddress a) =>
        IPAddress.IsLoopback(a) || a.Equals(IPAddress.Any) || a.Equals(IPAddress.IPv6Any) || a.Equals(IPAddress.IPv6None);

    public static async Task<IPAddress> ResolveAsync(string host, CancellationToken ct)
    {
        try
        {
            var sys = await Dns.GetHostAddressesAsync(host, AddressFamily.InterNetwork, ct);
            var real = sys.FirstOrDefault(a => !IsSinkhole(a));
            if (real != null) return real;
        }
        catch (SocketException) { }

        foreach (var url in new[] { "https://1.1.1.1/dns-query?type=A&name=", "https://8.8.8.8/resolve?type=A&name=" })
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, url + Uri.EscapeDataString(host));
                req.Headers.Accept.ParseAdd("application/dns-json");
                using var res = await Doh.SendAsync(req, ct);
                using var doc = JsonDocument.Parse(await res.Content.ReadAsStreamAsync(ct));
                if (doc.RootElement.TryGetProperty("Answer", out var answers))
                    foreach (var a in answers.EnumerateArray())
                        if (a.GetProperty("type").GetInt32() == 1 && IPAddress.TryParse(a.GetProperty("data").GetString(), out var ip))
                            return ip;
            }
            catch when (!ct.IsCancellationRequested) { }
        }
        throw new HttpRequestException("No se pudo resolver " + host);
    }
}
