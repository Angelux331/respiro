using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Respiro.Block;

/// <summary>
/// Blocks domains in every browser by writing its own section in the Windows hosts file.
/// It never touches lines outside its markers. The markers keep Umbral's name on purpose,
/// so the merged app takes over a section Umbral wrote instead of adding a second one.
/// </summary>
public static partial class HostsBlocker
{
    const string Begin = "# >>> Umbral (Respiro) — no editar este bloque";
    const string End = "# <<< Umbral";

#if PREVIEW
    // Preview build: never touches the real hosts file.
    public static string HostsPath
    {
        get
        {
            var p = Path.Combine(Path.GetTempPath(), "respiro-preview-hosts");
            if (!File.Exists(p)) File.WriteAllText(p, "# hosts de prueba\r\n");
            return p;
        }
    }
#else
    public static string HostsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.System), "drivers", "etc", "hosts");
#endif

    // Common subdomains some sites use to serve the main site.
    static readonly Dictionary<string, string[]> Extra = new(StringComparer.OrdinalIgnoreCase)
    {
        ["youtube.com"] = new[] { "m.youtube.com", "youtu.be", "youtube-nocookie.com", "www.youtube-nocookie.com" },
        ["tiktok.com"] = new[] { "m.tiktok.com", "vm.tiktok.com" },
        ["facebook.com"] = new[] { "m.facebook.com", "web.facebook.com", "fb.com" },
        ["reddit.com"] = new[] { "old.reddit.com", "new.reddit.com", "m.reddit.com" },
        ["x.com"] = new[] { "mobile.x.com" },
        ["twitch.tv"] = new[] { "m.twitch.tv" },
    };

    /// <param name="redirect">Domains sent to the local redirect server (127.0.0.1) instead of nowhere.</param>
    public static void Apply(IEnumerable<string> domains, ISet<string>? redirect = null)
    {
        var body = new StringBuilder();
        foreach (var d in domains.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
        {
            bool local = redirect?.Contains(d) == true;
            foreach (var host in Expand(new[] { d }))
            {
                body.Append(local ? "127.0.0.1 " : "0.0.0.0 ").AppendLine(host);
                body.Append(local ? "::1 " : "::0 ").AppendLine(host);
            }
        }
        Write(body.Length == 0 ? null : body.ToString());
    }

    public static void Clear() => Write(null);

    public static IEnumerable<string> Expand(IEnumerable<string> domains)
    {
        var set = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var d in domains)
        {
            set.Add(d);
            if (!d.StartsWith("www.", StringComparison.OrdinalIgnoreCase)) set.Add("www." + d);
            if (Extra.TryGetValue(d, out var more)) foreach (var m in more) set.Add(m);
        }
        return set;
    }

    static void Write(string? block)
    {
        var path = HostsPath;
        var original = File.Exists(path) ? File.ReadAllText(path) : "";
        var cleaned = SectionRegex().Replace(original, "").TrimEnd('\r', '\n');
        var result = block is null
            ? cleaned + "\r\n"
            : cleaned + "\r\n\r\n" + Begin + "\r\n" + block.Replace("\r\n", "\n").Replace("\n", "\r\n") + End + "\r\n";
        if (result == original) { FlushDns(); return; }

        var attrs = File.GetAttributes(path);
        if ((attrs & FileAttributes.ReadOnly) != 0) File.SetAttributes(path, attrs & ~FileAttributes.ReadOnly);

        // Retries: the antivirus or the DNS service can hold the file open for a moment.
        for (int i = 0; ; i++)
        {
            try { File.WriteAllText(path, result, new UTF8Encoding(false)); break; }
            catch (IOException) when (i < 5) { Thread.Sleep(150); }
        }
        FlushDns();
    }

    public static bool IsValidDomain(string input, out string domain)
    {
        domain = Normalize(input);
        return DomainRegex().IsMatch(domain);
    }

    /// <summary>
    /// Reads "domain" or "domain/path" (with or without https://). The path is stored lower-case, with no
    /// query or trailing slash; an empty path or "/" means the whole site.
    /// </summary>
    public static bool TryParseRule(string input, out string domain, out string? path)
    {
        path = null;
        var s = input.Trim();
        var scheme = s.IndexOf("://", StringComparison.Ordinal);
        if (scheme >= 0) s = s[(scheme + 3)..];
        var slash = s.IndexOf('/');
        if (slash >= 0)
        {
            var rest = s[slash..];
            var cut = rest.IndexOfAny(new[] { '?', '#' });
            if (cut >= 0) rest = rest[..cut];
            rest = rest.TrimEnd('/').ToLowerInvariant();
            if (rest.Length > 1) path = rest;
            s = s[..slash];
        }
        return IsValidDomain(s, out domain);
    }

    public static string Normalize(string input)
    {
        var s = input.Trim().ToLowerInvariant();
        var scheme = s.IndexOf("://", StringComparison.Ordinal);
        if (scheme >= 0) s = s[(scheme + 3)..];
        var cut = s.IndexOfAny(new[] { '/', '?', '#', ':' });
        if (cut >= 0) s = s[..cut];
        if (s.StartsWith("www.")) s = s[4..];
        return s.Trim('.');
    }

    [DllImport("dnsapi.dll", EntryPoint = "DnsFlushResolverCache")]
    static extern bool DnsFlushResolverCache();

    static void FlushDns() { try { DnsFlushResolverCache(); } catch { } }

    [GeneratedRegex(@"\r?\n?# >>> Umbral[^\n]*\n[\s\S]*?# <<< Umbral[^\n]*\n?")]
    private static partial Regex SectionRegex();

    [GeneratedRegex(@"^(?=.{3,253}$)([a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,63}$")]
    private static partial Regex DomainRegex();
}
