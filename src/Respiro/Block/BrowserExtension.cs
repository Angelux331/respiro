using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace Respiro.Block;

/// <summary>
/// Extensión de navegador para bloquear páginas concretas (dominio + ruta), que el archivo hosts no puede.
/// Va incrustada en el exe; se copia a una carpeta fija para cargarla como "descomprimida" en Chrome, Edge,
/// Brave, Opera o Vivaldi. La app le pasa las reglas escribiendo rules.json en esa carpeta.
/// </summary>
public static class BrowserExtension
{
    public static string Dir { get; } =
#if PREVIEW
        Path.Combine(Path.GetTempPath(), "respiro-preview-extension");
#else
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Umbral", "extension");
#endif

    const string Prefix = "ext/";

    /// <summary>Copia los archivos de la extensión si faltan o si la versión incrustada es distinta.</summary>
    public static void EnsureFiles()
    {
        var asm = Assembly.GetExecutingAssembly();
        var names = asm.GetManifestResourceNames().Where(n => n.StartsWith(Prefix)).ToList();
        Directory.CreateDirectory(Dir);
        var manifestOnDisk = Path.Combine(Dir, "manifest.json");
        string embeddedManifest = ReadResource(asm, Prefix + "manifest.json");
        bool upToDate = File.Exists(manifestOnDisk) && File.ReadAllText(manifestOnDisk) == embeddedManifest &&
                        names.All(n => File.Exists(Path.Combine(Dir, n[Prefix.Length..])));
        if (upToDate) return;
        foreach (var n in names)
        {
            using var src = asm.GetManifestResourceStream(n)!;
            using var dst = File.Create(Path.Combine(Dir, n[Prefix.Length..]));
            src.CopyTo(dst);
        }
    }

    static string ReadResource(Assembly asm, string name)
    {
        using var s = asm.GetManifestResourceStream(name);
        if (s == null) return "";
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }

    /// <summary>
    /// Writes the rules the extension reads, into the official folder and into every other folder a
    /// browser has the extension loaded from (for example the project's source folder): a copy without
    /// rules.json would block nothing. Atomic: the extension never reads a half-written file.
    /// </summary>
    public static void WriteRules(BlockSettings s)
    {
        var rules = s.ProtectionOn
            ? s.PathRules.Where(x => x.Enabled).Select(x => new { host = x.Domain, path = x.Path }).ToArray()
            : Array.Empty<object>();
        var json = JsonSerializer.Serialize(new
        {
            on = s.ProtectionOn,
            lang = Respiro.Core.Loc.I.Spanish ? "es" : "en",
            redirect = s.RedirectUrl,
            rules,
            updated = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        });
        Directory.CreateDirectory(Dir);
        var targets = new List<string> { Dir };
        if (DateTime.UtcNow - _loadedAt > TimeSpan.FromSeconds(30)) Detect();
        targets.AddRange(_loadedDirs.Where(d => !d.Equals(Dir, StringComparison.OrdinalIgnoreCase)));
        foreach (var dir in targets)
        {
            try
            {
                var file = Path.Combine(dir, "rules.json");
                var tmp = file + ".tmp";
                File.WriteAllText(tmp, json, new UTF8Encoding(false));
                File.Move(tmp, file, overwrite: true);
            }
            catch { } // a copy we can't write to keeps its last rules
        }
    }

    public sealed record BrowserStatus(string Name, string Page, bool Installed);

    private static List<string> _loadedDirs = new();
    private static DateTime _loadedAt = DateTime.MinValue;

    /// <summary>Folders any browser has this extension loaded from (unpacked).</summary>
    public static IReadOnlyList<string> LoadedDirs => _loadedDirs;

    /// <summary>
    /// Chromium browsers found for this user, and whether they have the extension loaded, from the
    /// official folder or any other copy of it.
    /// </summary>
    public static List<BrowserStatus> Detect()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var browsers = new (string Name, string Page, string UserData)[]
        {
            ("Chrome", "chrome://extensions", Path.Combine(local, "Google", "Chrome", "User Data")),
            ("Edge", "edge://extensions", Path.Combine(local, "Microsoft", "Edge", "User Data")),
            ("Brave", "brave://extensions", Path.Combine(local, "BraveSoftware", "Brave-Browser", "User Data")),
            ("Vivaldi", "vivaldi://extensions", Path.Combine(local, "Vivaldi", "User Data")),
            ("Opera", "opera://extensions", Path.Combine(roaming, "Opera Software", "Opera Stable")),
            ("Opera GX", "opera://extensions", Path.Combine(roaming, "Opera Software", "Opera GX Stable")),
        };
        var loaded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<BrowserStatus>();
        foreach (var b in browsers)
        {
            if (!Directory.Exists(b.UserData)) continue;
            // Profiles are subfolders (Default, Profile 1…); older Opera keeps one profile in the root.
            var profiles = new[] { b.UserData }.Concat(SafeDirs(b.UserData));
            bool found = false;
            foreach (var profile in profiles)
            {
                foreach (var name in new[] { "Secure Preferences", "Preferences" })
                {
                    var f = Path.Combine(profile, name);
                    if (!File.Exists(f)) continue;
                    try
                    {
                        using var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                        using var r = new StreamReader(fs);
                        var text = r.ReadToEnd();
                        // Unpacked extensions keep their folder in "path", with escaped backslashes.
                        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text, "\"path\":\"((?:[^\"\\\\]|\\\\.)*)\""))
                        {
                            string? path;
                            try { path = JsonSerializer.Deserialize<string>("\"" + m.Groups[1].Value + "\""); } catch { continue; }
                            if (path != null && IsOurs(path)) { loaded.Add(path.TrimEnd('\\')); found = true; }
                        }
                    }
                    catch { }
                }
            }
            result.Add(new BrowserStatus(b.Name, b.Page, found));
        }
        _loadedDirs = loaded.ToList();
        _loadedAt = DateTime.UtcNow;
        return result;
    }

    private static IEnumerable<string> SafeDirs(string dir)
    {
        try { return Directory.GetDirectories(dir); } catch { return Array.Empty<string>(); }
    }

    /// <summary>True for a folder holding this extension (Respiro's, or Umbral's before the merge).</summary>
    private static bool IsOurs(string dir)
    {
        try
        {
            var manifest = Path.Combine(dir, "manifest.json");
            if (!File.Exists(manifest)) return false;
            var text = File.ReadAllText(manifest);
            return text.Contains("\"name\": \"Respiro") || text.Contains("\"name\": \"Umbral\"");
        }
        catch { return false; }
    }
}