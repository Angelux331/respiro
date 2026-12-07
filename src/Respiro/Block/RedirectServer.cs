using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Text;

namespace Respiro.Block;

/// <summary>
/// Servidor local (127.0.0.1 y ::1) que recibe las visitas a los dominios redirigidos.
/// A la navegación principal de la pestaña le responde con una redirección 302; a todo lo demás
/// (vídeos incrustados, imágenes, scripts) con 204 vacío, así que nunca abre nada por su cuenta.
/// </summary>
public sealed class RedirectServer : IDisposable
{
    readonly LocalCa _ca;
    readonly Func<string, string?> _targetFor;
    readonly List<TcpListener> _listeners = new();
    readonly CancellationTokenSource _cts = new();

    public bool HttpsListening { get; private set; }

    public RedirectServer(LocalCa ca, Func<string, string?> targetFor) { _ca = ca; _targetFor = targetFor; }

    public void Start(int httpsPort = 443, int httpPort = 80)
    {
        foreach (var ip in new[] { IPAddress.Loopback, IPAddress.IPv6Loopback })
        {
            if (TryListen(ip, httpsPort, tls: true)) HttpsListening = true;
            if (httpPort > 0) TryListen(ip, httpPort, tls: false);
        }
    }

    bool TryListen(IPAddress ip, int port, bool tls)
    {
        try
        {
            var l = new TcpListener(ip, port);
            l.Start(64);
            _listeners.Add(l);
            _ = AcceptLoop(l, tls);
            return true;
        }
        catch (SocketException) { return false; } // puerto ocupado: el sitio sigue bloqueado igualmente
    }

    async Task AcceptLoop(TcpListener l, bool tls)
    {
        while (!_cts.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await l.AcceptTcpClientAsync(_cts.Token); }
            catch { return; }
            _ = Handle(client, tls);
        }
    }

    async Task Handle(TcpClient client, bool tls)
    {
        using var _ = client;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            Stream stream = client.GetStream();
            if (tls)
            {
                var ssl = new SslStream(stream, false);
                stream = ssl;
                await ssl.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
                {
                    ServerCertificateSelectionCallback = (_, host) => _ca.LeafFor(string.IsNullOrEmpty(host) ? "localhost" : host),
                    ApplicationProtocols = new List<SslApplicationProtocol> { SslApplicationProtocol.Http11 },
                    ClientCertificateRequired = false,
                }, timeout.Token);
            }
            var head = await ReadHead(stream, timeout.Token);
            if (head == null) return;
            var headers = ParseHeaders(head, out var hostHeader);
            var host = (hostHeader ?? "").Split(':')[0];
            var target = _targetFor(host);
            headers.TryGetValue("sec-fetch-dest", out var dest);
            headers.TryGetValue("accept", out var accept);
            bool isPage = dest != null ? dest == "document" : (accept ?? "").Contains("text/html");

            string response = target != null && isPage
                ? $"HTTP/1.1 302 Found\r\nLocation: {target}\r\nCache-Control: no-store\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"
                : "HTTP/1.1 204 No Content\r\nCache-Control: no-store\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(response), timeout.Token);
            await stream.FlushAsync(timeout.Token);
        }
        catch { }
    }

    static async Task<string?> ReadHead(Stream s, CancellationToken ct)
    {
        var buf = new byte[16384];
        int len = 0;
        while (len < buf.Length)
        {
            int n = await s.ReadAsync(buf.AsMemory(len), ct);
            if (n == 0) return null;
            len += n;
            var text = Encoding.ASCII.GetString(buf, 0, len);
            if (text.Contains("\r\n\r\n")) return text;
        }
        return null;
    }

    static Dictionary<string, string> ParseHeaders(string head, out string? host)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in head.Split("\r\n").Skip(1))
        {
            var i = line.IndexOf(':');
            if (i > 0) d[line[..i].Trim()] = line[(i + 1)..].Trim().ToLowerInvariant();
        }
        host = head.Split("\r\n").Skip(1).Select(l => l.Split(':', 2)).Where(p => p.Length == 2 && p[0].Trim().Equals("host", StringComparison.OrdinalIgnoreCase))
                   .Select(p => p[1].Trim()).FirstOrDefault();
        return d;
    }

    public void Dispose()
    {
        _cts.Cancel();
        foreach (var l in _listeners) try { l.Stop(); } catch { }
        _listeners.Clear();
    }
}
