using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Respiro.Block;

/// <summary>One blocked site: a whole domain (hosts file) or a page of it (browser extension).</summary>
public sealed class Site
{
    public string Domain { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "custom";
    public bool Enabled { get; set; } = true;
    public bool BuiltIn { get; set; }
    /// <summary>When set, only this part of the site (e.g. "/reels") is blocked, through the browser extension.</summary>
    public string? Path { get; set; }

    [JsonIgnore] public string Key => Path == null ? Domain : Domain + Path;
    [JsonIgnore] public bool IsPathRule => Path != null;
}

/// <summary>Everything the website blocker keeps (merged from Umbral into Respiro's settings file).</summary>
public sealed class BlockSettings
{
    public bool ProtectionOn { get; set; }
    public DateTime? ProtectedSince { get; set; }
    public List<Site> Sites { get; set; } = new();
    /// <summary>Defaults the user removed or renamed: they are not added back on their own.</summary>
    public List<string> RemovedDefaults { get; set; } = new();
    /// <summary>Optional: where any blocked site goes instead of failing to load.</summary>
    public string? RedirectUrl { get; set; }
    public string? RedirectCaKey { get; set; }
    public string? RedirectCaThumb { get; set; }
    public List<string> RedirectCaDomains { get; set; } = new();
    /// <summary>True once Umbral's settings were looked for (imported or not), so it only happens once.</summary>
    public bool UmbralChecked { get; set; }
    /// <summary>Sections of the Blocking page the user folded away ("custom", "paths", "defaults").</summary>
    public List<string> Collapsed { get; set; } = new();

    [JsonIgnore] public IEnumerable<Site> ActiveSites => Sites.Where(s => s.Enabled);
    /// <summary>Whole sites (go to the hosts file).</summary>
    [JsonIgnore] public IEnumerable<Site> DomainSites => Sites.Where(s => s.Path == null);
    /// <summary>Specific pages (applied by the browser extension).</summary>
    [JsonIgnore] public IEnumerable<Site> PathRules => Sites.Where(s => s.Path != null);
}

public static class DefaultSites
{
    public static IEnumerable<string> Keys => All.Select(d => HostsBlocker.TryParseRule(d.Domain, out var dom, out var path) ? (path == null ? dom : dom + path) : d.Domain);

    public static readonly (string Domain, string Name, string Category)[] All =
    {
        ("youtube.com",   "YouTube",   "video"),
        ("tiktok.com",    "TikTok",    "social"),
        ("instagram.com/reels", "Instagram", "social"),
        ("facebook.com",  "Facebook",  "social"),
        ("x.com",         "X",         "social"),
        ("reddit.com",    "Reddit",    "social"),
        ("twitch.tv",     "Twitch",    "video"),
        ("netflix.com",   "Netflix",   "video"),
        ("pinterest.com", "Pinterest", "social"),
        ("9gag.com",      "9GAG",      "social"),
        ("tumblr.com",    "Tumblr",    "social"),
    };
}

public static class BlockData
{
    // Defaults Umbral used to ship and later retired.
    static readonly string[] Retired = { "twitter.com" };

    /// <summary>Cleans up a loaded block section and adds any missing defaults.</summary>
    public static void Prepare(BlockSettings s)
    {
        s.Sites ??= new();
        s.RemovedDefaults ??= new();
        s.RedirectCaDomains ??= new();
        s.Collapsed ??= new();
        s.Sites.RemoveAll(x => x.BuiltIn && Retired.Contains(x.Domain, StringComparer.OrdinalIgnoreCase));
        foreach (var site in s.Sites.Where(x => x.Domain.Contains('/')))
            if (HostsBlocker.TryParseRule(site.Domain, out var d, out var path)) { site.Domain = d; site.Path = path; }
        s.Sites.RemoveAll(x => !HostsBlocker.IsValidDomain(x.Domain, out _));
        MergeDefaults(s);
    }

    /// <summary>Adds the default sites that are missing, without touching the user's choices.</summary>
    public static void MergeDefaults(BlockSettings s)
    {
        foreach (var d in DefaultSites.All)
        {
            if (!HostsBlocker.TryParseRule(d.Domain, out var domain, out var path)) continue;
            var key = path == null ? domain : domain + path;
            if (!s.RemovedDefaults.Contains(key, StringComparer.OrdinalIgnoreCase) &&
                !s.Sites.Any(x => x.Key.Equals(key, StringComparison.OrdinalIgnoreCase)))
                s.Sites.Add(new Site { Domain = domain, Path = path, Name = d.Name, Category = d.Category, Enabled = true, BuiltIn = true });
        }
    }

    /// <summary>
    /// First run of the merged app: takes over Umbral's list, switch and redirect from
    /// %APPDATA%\Umbral\settings.json, so nothing has to be set up again. Umbral's file is only read.
    /// </summary>
    public static bool TryImportUmbral(BlockSettings target)
    {
        try
        {
            var file = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Umbral", "settings.json");
            if (!File.Exists(file)) return false;
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            var root = doc.RootElement;
            var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            if (root.TryGetProperty("Sites", out var sites))
            {
                var list = JsonSerializer.Deserialize<List<Site>>(sites.GetRawText(), opts);
                if (list is { Count: > 0 }) target.Sites = list;
            }
            if (root.TryGetProperty("RemovedDefaults", out var rem))
                target.RemovedDefaults = JsonSerializer.Deserialize<List<string>>(rem.GetRawText(), opts) ?? new();
            if (root.TryGetProperty("ProtectionOn", out var on) && on.ValueKind is JsonValueKind.True or JsonValueKind.False)
                target.ProtectionOn = on.GetBoolean();
            if (root.TryGetProperty("ProtectedSince", out var since) && since.ValueKind == JsonValueKind.String && since.TryGetDateTime(out var dt))
                target.ProtectedSince = dt;
            if (root.TryGetProperty("RedirectUrl", out var url) && url.ValueKind == JsonValueKind.String)
                target.RedirectUrl = url.GetString();
            if (root.TryGetProperty("RedirectCaKey", out var ck) && ck.ValueKind == JsonValueKind.String) target.RedirectCaKey = ck.GetString();
            if (root.TryGetProperty("RedirectCaThumb", out var ct) && ct.ValueKind == JsonValueKind.String) target.RedirectCaThumb = ct.GetString();
            if (root.TryGetProperty("RedirectCaDomains", out var cd))
                target.RedirectCaDomains = JsonSerializer.Deserialize<List<string>>(cd.GetRawText(), opts) ?? new();
            return true;
        }
        catch { return false; }
    }
}
