using System;
using System.Collections.Generic;
using System.Linq;

namespace Respiro.Block;

/// <summary>
/// The optional, universal redirect: the local CA exists only while a target is set, and the local
/// server only listens while protection is on. If the app closes or the port is busy, sites stay blocked.
/// </summary>
public static class Redirector
{
    static LocalCa? _ca;
    static RedirectServer? _server;
    static BlockSettings? _settings;

    /// <summary>True when another program holds port 443 and the redirect can't work.</summary>
    public static bool PortBusy { get; private set; }

    /// <summary>Domains redirected right now (written to hosts pointing at 127.0.0.1).</summary>
    public static HashSet<string> ActiveDomains { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Syncs the CA and the server with the settings. Returns true if something must be saved.</summary>
    public static bool Update(BlockSettings s)
    {
        _settings = s;
        ActiveDomains.Clear();
        var configured = string.IsNullOrEmpty(s.RedirectUrl) ? new List<string>() : CoveredRoots(s.DomainSites.Select(x => x.Domain));
        bool changed = false;
#if PREVIEW
        // The preview build installs no certificates and opens no privileged ports.
        return false;
#else
        if (configured.Count == 0)
        {
            StopServer();
            _ca?.Dispose(); _ca = null;
            if (s.RedirectCaKey != null || s.RedirectCaThumb != null)
            {
                LocalCa.Uninstall(s.RedirectCaKey);
                s.RedirectCaKey = null; s.RedirectCaThumb = null; s.RedirectCaDomains.Clear();
                changed = true;
            }
            return changed;
        }

        bool sameSet = s.RedirectCaDomains.SequenceEqual(configured);
        if (_ca == null && sameSet && s.RedirectCaThumb != null && s.RedirectCaKey != null)
            _ca = LocalCa.Open(s.RedirectCaThumb, s.RedirectCaKey);
        if (_ca == null || !sameSet)
        {
            // Name constraints live inside the certificate: a new list needs a new CA.
            StopServer();
            _ca?.Dispose();
            LocalCa.Uninstall(s.RedirectCaKey);
            var keyName = "Umbral-Redirect-" + Guid.NewGuid().ToString("N")[..12];
            _ca = LocalCa.Create(configured, keyName);
            _ca.InstallTrusted();
            s.RedirectCaKey = keyName;
            s.RedirectCaThumb = _ca.Cert.Thumbprint;
            s.RedirectCaDomains = configured;
            changed = true;
        }

        var active = s.ProtectionOn
            ? s.DomainSites.Where(x => x.Enabled).Select(x => x.Domain).ToList()
            : new List<string>();
        if (active.Count == 0) { StopServer(); return changed; }

        if (_server == null)
        {
            _server = new RedirectServer(_ca, TargetFor);
            _server.Start();
            PortBusy = !_server.HttpsListening;
        }
        if (!PortBusy) foreach (var d in active) ActiveDomains.Add(d);
        return changed;
#endif
    }

    static string? TargetFor(string host)
    {
        var s = _settings;
        if (s == null || !s.ProtectionOn || string.IsNullOrEmpty(s.RedirectUrl)) return null;
        host = host.ToLowerInvariant();
        var roots = CoveredRoots(s.DomainSites.Where(x => x.Enabled).Select(x => x.Domain));
        return roots.Any(r => host == r || host.EndsWith("." + r, StringComparison.Ordinal)) ? s.RedirectUrl : null;
    }

    /// <summary>Root domains covering a list: the expanded ones minus those already under another.</summary>
    public static List<string> CoveredRoots(IEnumerable<string> domains)
    {
        var all = HostsBlocker.Expand(domains).Select(d => d.ToLowerInvariant()).Distinct().ToList();
        return all.Where(d => !all.Any(o => o != d && d.EndsWith("." + o, StringComparison.Ordinal)))
                  .OrderBy(d => d, StringComparer.Ordinal).ToList();
    }

    static void StopServer()
    {
        _server?.Dispose();
        _server = null;
        PortBusy = false;
    }

    public static void Shutdown() => StopServer();

    /// <summary>Validates and normalises the target. It can't be a site on the list (a block loop).</summary>
    public static bool TryNormalizeTarget(string input, BlockSettings s, out string url)
    {
        url = "";
        var t = input.Trim();
        if (t.Length == 0) return false;
        if (!t.Contains("://")) t = "https://" + t;
        if (!Uri.TryCreate(t, UriKind.Absolute, out var uri) || (uri.Scheme != "https" && uri.Scheme != "http")) return false;
        if (!HostsBlocker.IsValidDomain(uri.Host, out _)) return false;
        var host = uri.Host.ToLowerInvariant();
        if (s.DomainSites.Any(x => host == x.Domain || host.EndsWith("." + x.Domain, StringComparison.Ordinal) ||
                             (x.Domain.StartsWith("www.") && host == x.Domain[4..]))) return false;
        url = uri.AbsoluteUri;
        return true;
    }
}
