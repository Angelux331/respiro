using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Respiro.Block;

/// <summary>
/// Icono propio de cada web: lo busca en la página (apple-touch-icon, &lt;link rel="icon"&gt;, /favicon.ico),
/// lo guarda en disco y lo sirve ya reducido. Los SVG se descartan porque WPF no los dibuja.
/// </summary>
public static partial class Favicons
{
    const int Px = 64; // se dibuja a 20 px; 64 da nitidez en pantallas con escala alta

    // Kept in Respiro's data folder (it follows RESPIRO_DATA too).
    static string Dir => Path.Combine(Respiro.Core.Settings.DataDir, "icons");

    static readonly Dictionary<string, ImageSource?> Memory = new(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, Task<ImageSource?>> Pending = new(StringComparer.OrdinalIgnoreCase);
    static readonly SemaphoreSlim Gate = new(4);

    /// <summary>Devuelve el icono en memoria, o null si aún no está (y lo pide en segundo plano).</summary>
    public static ImageSource? TryGet(string domain, Action<ImageSource> ready)
    {
        if (Memory.TryGetValue(domain, out var img)) return img;
        if (!Pending.TryGetValue(domain, out var task))
            Pending[domain] = task = LoadAsync(domain);
        var ui = System.Windows.Threading.Dispatcher.CurrentDispatcher;
        task.ContinueWith(t =>
        {
            if (t.Result is { } r) ui.BeginInvoke(() => ready(r));
        }, TaskScheduler.Default);
        return null;
    }

    static async Task<ImageSource?> LoadAsync(string domain)
    {
        var file = Path.Combine(Dir, domain + ".img");
        var miss = Path.Combine(Dir, domain + ".none");
        ImageSource? result = null;
        try
        {
            if (File.Exists(file)) result = Decode(await File.ReadAllBytesAsync(file));
            else if (!File.Exists(miss) || File.GetLastWriteTimeUtc(miss) < DateTime.UtcNow.AddDays(-7))
            {
                await Gate.WaitAsync();
                try
                {
                    var bytes = await FetchAsync(domain);
                    Directory.CreateDirectory(Dir);
                    if (bytes != null && (result = Decode(bytes)) != null)
                    {
                        await File.WriteAllBytesAsync(file, bytes);
                        if (File.Exists(miss)) File.Delete(miss);
                    }
                    else await File.WriteAllTextAsync(miss, "");
                }
                finally { Gate.Release(); }
            }
        }
        catch { }
        await System.Windows.Application.Current.Dispatcher.InvokeAsync(() => { Memory[domain] = result; Pending.Remove(domain); });
        return result;
    }

    static async Task<byte[]?> FetchAsync(string domain)
    {
        var candidates = new List<Uri>();
        try
        {
            using var res = await Net.Client.GetAsync("https://" + domain + "/", System.Net.Http.HttpCompletionOption.ResponseHeadersRead);
            var baseUri = res.RequestMessage?.RequestUri ?? new Uri("https://" + domain + "/");
            var html = await ReadLimited(res, 600_000);
            candidates.AddRange(ParseIcons(System.Text.Encoding.UTF8.GetString(html), baseUri));
        }
        catch { }
        candidates.Add(new Uri("https://" + domain + "/favicon.ico"));
        candidates.Add(new Uri("https://www." + domain + "/favicon.ico"));

        foreach (var uri in candidates.Distinct())
        {
            try
            {
                using var res = await Net.Client.GetAsync(uri, System.Net.Http.HttpCompletionOption.ResponseHeadersRead);
                if (!res.IsSuccessStatusCode) continue;
                var type = res.Content.Headers.ContentType?.MediaType ?? "";
                if (type.Contains("svg") || type.Contains("html")) continue;
                var bytes = await ReadLimited(res, 1_000_000);
                if (Decode(bytes) != null) return bytes;
            }
            catch { }
        }
        return null;
    }

    static async Task<byte[]> ReadLimited(System.Net.Http.HttpResponseMessage res, int max)
    {
        await using var s = await res.Content.ReadAsStreamAsync();
        using var ms = new MemoryStream();
        var buf = new byte[16384];
        int n;
        while (ms.Length < max && (n = await s.ReadAsync(buf)) > 0) ms.Write(buf, 0, n);
        return ms.ToArray();
    }

    // Ordena por calidad: apple-touch-icon y los iconos más grandes primero; descarta SVG.
    static IEnumerable<Uri> ParseIcons(string html, Uri baseUri)
    {
        var found = new List<(Uri uri, int score)>();
        foreach (Match m in LinkTag().Matches(html))
        {
            var tag = m.Value;
            var rel = Attr(tag, "rel")?.ToLowerInvariant() ?? "";
            if (!rel.Contains("icon")) continue;
            var href = Attr(tag, "href");
            if (string.IsNullOrWhiteSpace(href) || href.StartsWith("data:")) continue;
            var type = Attr(tag, "type") ?? "";
            if (type.Contains("svg") || href.Split('?')[0].EndsWith(".svg", StringComparison.OrdinalIgnoreCase)) continue;
            if (!Uri.TryCreate(baseUri, System.Net.WebUtility.HtmlDecode(href), out var uri)) continue;
            int size = 0;
            var sizes = Attr(tag, "sizes");
            if (sizes != null && Regex.Match(sizes, @"(\d+)x") is { Success: true } sm) size = int.Parse(sm.Groups[1].Value);
            int score = rel.Contains("apple-touch") ? 1000 : Math.Min(size, 512) + (size == 0 ? 16 : 0);
            found.Add((uri, score));
        }
        return found.OrderByDescending(f => f.score).Select(f => f.uri);
    }

    static string? Attr(string tag, string name)
    {
        var m = Regex.Match(tag, name + @"\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>]+))", RegexOptions.IgnoreCase);
        return m.Success ? (m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value) : null;
    }

    static ImageSource? Decode(byte[] bytes)
    {
        try
        {
            using var ms = new MemoryStream(bytes);
            var dec = BitmapDecoder.Create(ms, BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
            var frame = dec.Frames.OrderByDescending(f => f.PixelWidth).First();
            if (frame.PixelWidth < 8) return null;
            BitmapSource src = frame;
            if (frame.PixelWidth > Px)
            {
                double k = (double)Px / frame.PixelWidth;
                src = new TransformedBitmap(frame, new ScaleTransform(k, k));
            }
            // Copia compacta, para no retener el archivo original en memoria.
            var final = new WriteableBitmap(new FormatConvertedBitmap(src, PixelFormats.Pbgra32, null, 0));
            final.Freeze();
            return final;
        }
        catch { return null; }
    }

    [GeneratedRegex(@"<link\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex LinkTag();
}
