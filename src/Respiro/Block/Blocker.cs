using System;
using System.Linq;
using System.Windows;
using Respiro.Core;

namespace Respiro.Block;

/// <summary>
/// Website blocking, as one service inside Respiro: the switch, the list, the optional redirect,
/// and keeping the hosts file and the browser extension in step. Ported from Umbral's App.
/// </summary>
public static class Blocker
{
    private static Settings _root = null!;

    /// <summary>Screenshot mode: change the settings but never touch the hosts file, certificates or the extension.</summary>
    public static bool DryRun { get; set; }

    public static BlockSettings S => _root.Block;
    public static event Action? Changed;

    public static void Init(Settings root, bool sync = true)
    {
        _root = root;
        bool save = false;
        if (!root.Block.UmbralChecked)
        {
            if (!DryRun) BlockData.TryImportUmbral(root.Block);
            root.Block.UmbralChecked = true;
            save = true;
        }
        BlockData.Prepare(root.Block);
        if (save && !DryRun) root.Save();
        if (sync && !DryRun) SyncHosts(showError: false);
    }

    // ---------- state ----------

    public static void SetProtection(bool on)
    {
        if (S.ProtectionOn == on) return;
        S.ProtectionOn = on;
        S.ProtectedSince = on ? DateTime.Now : null;
        Commit();
    }

    public static void SetSiteEnabled(Site site, bool enabled)
    {
        if (site.Enabled == enabled) return;
        site.Enabled = enabled;
        Commit();
    }

    public static bool AddSite(string domain, string? path = null)
    {
        var key = path == null ? domain : domain + path;
        if (S.Sites.Any(s => s.Key.Equals(key, StringComparison.OrdinalIgnoreCase))) return false;
        S.Sites.Add(new Site { Domain = domain, Path = path, Name = domain, Enabled = true });
        Commit();
        return true;
    }

    public static void SetRedirect(string? url)
    {
        S.RedirectUrl = string.IsNullOrWhiteSpace(url) ? null : url;
        Commit();
    }

    public static void RemoveSite(Site site)
    {
        S.Sites.Remove(site);
        RememberRemovedDefault(site.Key);
        Commit();
    }

    /// <summary>Changes name and domain. Returns the error key, or null when saved.</summary>
    public static string? UpdateSite(Site site, string name, string domainInput)
    {
        if (!HostsBlocker.TryParseRule(domainInput, out var domain, out var path)) return "blk.invalid";
        var key = path == null ? domain : domain + path;
        bool changes = !key.Equals(site.Key, StringComparison.OrdinalIgnoreCase);
        if (changes && S.Sites.Any(x => x != site && x.Key.Equals(key, StringComparison.OrdinalIgnoreCase))) return "blk.exists";
        if (changes) RememberRemovedDefault(site.Key);
        site.Domain = domain;
        site.Path = path;
        site.Name = string.IsNullOrWhiteSpace(name) ? domain : name.Trim();
        Commit();
        return null;
    }

    /// <summary>Defaults not on the list now (removed, or their domain changed).</summary>
    public static int MissingDefaults => DefaultSites.Keys.Count(k => !S.Sites.Any(x => x.Key.Equals(k, StringComparison.OrdinalIgnoreCase)));

    public static void RestoreDefaults()
    {
        S.RemovedDefaults.Clear();
        BlockData.MergeDefaults(S);
        Commit();
    }

    private static void RememberRemovedDefault(string key)
    {
        if (DefaultSites.Keys.Contains(key, StringComparer.OrdinalIgnoreCase) &&
            !S.RemovedDefaults.Contains(key, StringComparer.OrdinalIgnoreCase))
            S.RemovedDefaults.Add(key);
    }

    private static void Commit()
    {
        if (!DryRun) _root.Save();
        if (!DryRun) SyncHosts(showError: true);
        Changed?.Invoke();
    }

    /// <summary>The extension reads rules.json from its folder; this keeps it (and its files) current.</summary>
    public static void SyncExtension()
    {
        if (DryRun) return;
        try
        {
            BrowserExtension.EnsureFiles();
            BrowserExtension.WriteRules(S);
        }
        catch { } // no extension installed: whole sites are still in hosts
    }

    private static void SyncHosts(bool showError)
    {
        try
        {
            // The redirect first (CA and local server): hosts only points at 127.0.0.1 when something answers there.
            try { if (Redirector.Update(S)) _root.Save(); }
            catch (Exception ex) when (showError) { Warn(Loc.I["err.redirect"], ex); }
            catch { }
            // The hosts file only blocks whole sites; specific pages go to the extension.
            if (S.ProtectionOn) HostsBlocker.Apply(S.ActiveSites.Where(s => s.Path == null).Select(s => s.Domain), Redirector.ActiveDomains);
            else HostsBlocker.Clear();
            SyncExtension();
        }
        catch (Exception ex) when (showError) { Warn(Loc.I["err.hosts"], ex); }
        catch { }
    }

    private static void Warn(string text, Exception ex) =>
        MessageBox.Show(text + "\n\n" + ex.Message, "Respiro", MessageBoxButton.OK, MessageBoxImage.Warning);

    public static void Shutdown() => Redirector.Shutdown();
}
