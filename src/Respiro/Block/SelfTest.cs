#if PREVIEW
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Net;
using System.Net.Http;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Respiro.Block;

/// <summary>
/// Solo en la vista previa: prueba la redirección de punta a punta sin instalar nada.
/// CA en memoria limitada a example.org, servidor en 127.0.0.1:8443, verificación de cadena como un navegador.
/// </summary>
public static class SelfTest
{
    public static async Task<bool> Redirect(string outFile)
    {
        var log = new StringBuilder();
        bool allOk = true;
        void Check(string name, bool ok, string detail = "") { allOk &= ok; log.AppendLine($"{(ok ? "OK  " : "FAIL")} {name} {detail}"); }

        using var ca = LocalCa.Create(new[] { "example.org" }, persistKeyName: null);
        using var server = new RedirectServer(ca, h => h == "example.org" || h.EndsWith(".example.org") ? "https://es.wikipedia.org/wiki/Concentraci%C3%B3n" : null);
        server.Start(httpsPort: 8443, httpPort: 0);
        Check("servidor escuchando en 8443", server.HttpsListening);

        string? chainStatus = null;
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            ConnectCallback = async (ctx, ct) =>
            {
                var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                await s.ConnectAsync(new IPEndPoint(IPAddress.Loopback, 8443), ct);
                return new NetworkStream(s, true);
            },
            SslOptions = new SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = (_, cert, _, errors) =>
                {
                    using var chain = new X509Chain();
                    chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
                    chain.ChainPolicy.CustomTrustStore.Add(ca.Cert);
                    chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
                    var ok = chain.Build(X509CertificateLoader.LoadCertificate(cert!.GetRawCertData()));
                    chainStatus = ok ? "cadena válida" : string.Join(",", chain.ChainStatus.Select(c => c.Status));
                    return ok && (errors & SslPolicyErrors.RemoteCertificateNameMismatch) == 0;
                },
            },
        };
        using var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) };

        async Task<HttpResponseMessage?> Get(string url, string dest)
        {
            try
            {
                var req = new HttpRequestMessage(HttpMethod.Get, url.Replace("https://", "https://") );
                req.RequestUri = new Uri(url.Replace(".org/", ".org:8443/"));
                req.Headers.Host = new Uri(url).Host;
                req.Headers.Add("Sec-Fetch-Dest", dest);
                return await http.SendAsync(req);
            }
            catch (Exception ex) { log.AppendLine("     excepción: " + ex.GetBaseException().Message); return null; }
        }

        var r1 = await Get("https://www.example.org/", "document");
        Check("navegación a www.example.org → 302", r1?.StatusCode == HttpStatusCode.Found, $"({(int?)r1?.StatusCode}, {chainStatus})");
        Check("Location apunta al destino", r1?.Headers.Location?.ToString().StartsWith("https://es.wikipedia.org/") == true, r1?.Headers.Location?.ToString());

        var r2 = await Get("https://example.org/embed/abc", "iframe");
        Check("contenido incrustado → 204 (no abre nada)", r2?.StatusCode == HttpStatusCode.NoContent, $"({(int?)r2?.StatusCode})");

        // Un certificado para otro dominio, aunque lo firme la misma CA, NO debe ser válido.
        var evil = ca.LeafFor("bank.com");
        using (var chain = new X509Chain())
        {
            chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
            chain.ChainPolicy.CustomTrustStore.Add(ca.Cert);
            chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
            var ok = chain.Build(evil);
            Check("la CA NO sirve para bank.com (Name Constraints)", !ok, string.Join(",", chain.ChainStatus.Select(c => c.Status)));
        }

        // Normalización y validación del destino
        var s = new BlockSettings { Sites = { new Site { Domain = "youtube.com", Enabled = true } } };
        Check("destino sin esquema se completa con https", Redirector.TryNormalizeTarget("es.wikipedia.org/wiki/Foco", s, out var u1) && u1.StartsWith("https://es.wikipedia.org/"), u1);
        Check("destino bloqueado se rechaza", !Redirector.TryNormalizeTarget("https://m.youtube.com/", s, out _));
        Check("destino con salto de línea se rechaza", !Redirector.TryNormalizeTarget("https://a.com/\r\nSet-Cookie: x", s, out var u3) || !u3.Contains('\n'), u3);

        // Redirección universal: la CA cubre toda la lista, incluidos los dominios hermanos (youtu.be)
        var roots = Redirector.CoveredRoots(new[] { "youtube.com", "reddit.com" });
        Check("cobertura incluye youtu.be y reddit.com", roots.Contains("youtu.be") && roots.Contains("reddit.com"), string.Join(" ", roots));
        Check("cobertura sin subdominios redundantes", !roots.Contains("www.youtube.com") && !roots.Contains("m.youtube.com"));
        Check("twitter.com ya no es predeterminado", !DefaultSites.All.Any(d => d.Domain == "twitter.com"));

        // Predeterminados: borrar uno no lo hace volver al reiniciar; restaurar lo devuelve
        var st = new BlockSettings();
        BlockData.MergeDefaults(st);
        st.Sites.RemoveAll(x => x.Domain == "reddit.com");
        st.RemovedDefaults.Add("reddit.com");
        BlockData.MergeDefaults(st); // lo que pasa al abrir la app
        Check("predeterminado borrado no reaparece al reiniciar", !st.Sites.Any(x => x.Domain == "reddit.com"));
        var tk = st.Sites.First(x => x.Domain == "tiktok.com");
        tk.Domain = "tiktok.es"; st.RemovedDefaults.Add("tiktok.com");
        BlockData.MergeDefaults(st);
        Check("predeterminado con dominio cambiado no se duplica", st.Sites.Count(x => x.Domain.StartsWith("tiktok")) == 1);
        st.RemovedDefaults.Clear(); BlockData.MergeDefaults(st);
        Check("restaurar devuelve los que faltan", st.Sites.Any(x => x.Domain == "reddit.com") && st.Sites.Any(x => x.Domain == "tiktok.com"));

        // hosts: el dominio redirigido apunta a 127.0.0.1, el resto a 0.0.0.0
        HostsBlocker.Apply(new[] { "youtube.com", "reddit.com" }, new HashSet<string> { "youtube.com" });
        var hosts = File.ReadAllText(HostsBlocker.HostsPath);
        Check("hosts: youtube.com → 127.0.0.1", hosts.Contains("127.0.0.1 youtube.com") && hosts.Contains("::1 www.youtube.com"));
        Check("hosts: reddit.com → 0.0.0.0", hosts.Contains("0.0.0.0 reddit.com"));

        log.AppendLine(allOk ? "TODO OK" : "HAY FALLOS");
        await File.WriteAllTextAsync(outFile, log.ToString());
        return allOk;
    }
}
#endif
