using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Respiro.Block;

/// <summary>
/// Autoridad de certificación local para la redirección en la misma pestaña.
/// Está LIMITADA con "Name Constraints" a los dominios redirigidos (no sirve para ningún otro sitio
/// ni para direcciones IP), su clave privada no se puede exportar y se borra al quitar la última redirección.
/// </summary>
public sealed class LocalCa : IDisposable
{
    public const string Subject = "CN=Umbral local redirect (limited), O=Umbral";
    const string Provider = "Microsoft Software Key Storage Provider";

    public X509Certificate2 Cert { get; }
    readonly RSA _key;
    readonly Dictionary<string, X509Certificate2> _leaves = new(StringComparer.OrdinalIgnoreCase);

    LocalCa(X509Certificate2 cert, RSA key) { Cert = cert; _key = key; }

    /// <summary>Crea una CA nueva, limitada a <paramref name="domains"/>.</summary>
    public static LocalCa Create(IReadOnlyCollection<string> domains, string? persistKeyName)
    {
        RSA key;
        if (persistKeyName != null)
        {
            var p = new CngKeyCreationParameters
            {
                ExportPolicy = CngExportPolicies.None,
                KeyCreationOptions = CngKeyCreationOptions.MachineKey | CngKeyCreationOptions.OverwriteExistingKey,
                Provider = new CngProvider(Provider),
            };
            p.Parameters.Add(new CngProperty("Length", BitConverter.GetBytes(2048), CngPropertyOptions.None));
            key = new RSACng(CngKey.Create(CngAlgorithm.Rsa, persistKeyName, p));
        }
        else key = RSA.Create(2048); // vista previa y pruebas: solo en memoria

        var req = new CertificateRequest(Subject, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, true, 0, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        req.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(req.PublicKey, false));
        req.CertificateExtensions.Add(NameConstraints(domains));
        var now = DateTimeOffset.UtcNow;
        var cert = req.CreateSelfSigned(now.AddDays(-1), now.AddYears(3));
        return new LocalCa(cert, key);
    }

    /// <summary>Abre una CA ya instalada (certificado del almacén raíz + clave CNG de la máquina).</summary>
    public static LocalCa? Open(string thumbprint, string keyName)
    {
        try
        {
            using var store = new X509Store(StoreName.Root, StoreLocation.LocalMachine);
            store.Open(OpenFlags.ReadOnly);
            var found = store.Certificates.Find(X509FindType.FindByThumbprint, thumbprint, false);
            if (found.Count == 0) return null;
            var key = new RSACng(CngKey.Open(keyName, new CngProvider(Provider), CngKeyOpenOptions.MachineKey));
            return new LocalCa(found[0], key);
        }
        catch { return null; }
    }

    public void InstallTrusted()
    {
        using var store = new X509Store(StoreName.Root, StoreLocation.LocalMachine);
        store.Open(OpenFlags.ReadWrite);
        store.Add(X509CertificateLoader.LoadCertificate(Cert.RawData));
    }

    /// <summary>Quita del almacén raíz cualquier CA de Umbral y borra su clave.</summary>
    public static void Uninstall(string? keyName)
    {
        try
        {
            using var store = new X509Store(StoreName.Root, StoreLocation.LocalMachine);
            store.Open(OpenFlags.ReadWrite);
            foreach (var c in store.Certificates.Find(X509FindType.FindBySubjectDistinguishedName, Subject, false))
                store.Remove(c);
        }
        catch { }
        if (keyName != null)
            try { CngKey.Open(keyName, new CngProvider(Provider), CngKeyOpenOptions.MachineKey).Delete(); } catch { }
    }

    /// <summary>Certificado de servidor para un nombre concreto, firmado por esta CA (se guarda en caché).</summary>
    public X509Certificate2 LeafFor(string host)
    {
        lock (_leaves)
        {
            if (_leaves.TryGetValue(host, out var c) && c.NotAfter > DateTime.Now.AddDays(1)) return c;
            using var leafKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var req = new CertificateRequest("CN=" + host, leafKey, HashAlgorithmName.SHA256);
            req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
            req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
            req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection { new Oid("1.3.6.1.5.5.7.3.1") }, false));
            var san = new SubjectAlternativeNameBuilder();
            san.AddDnsName(host);
            req.CertificateExtensions.Add(san.Build());
            req.CertificateExtensions.Add(X509AuthorityKeyIdentifierExtension.CreateFromCertificate(Cert, true, false));
            var serial = RandomNumberGenerator.GetBytes(16);
            serial[0] &= 0x7F;
            var now = DateTimeOffset.UtcNow;
            var gen = X509SignatureGenerator.CreateForRSA(_key, RSASignaturePadding.Pkcs1);
            using var signed = req.Create(Cert.SubjectName, gen, now.AddDays(-1), now.AddDays(60), serial);
            using var withKey = signed.CopyWithPrivateKey(leafKey);
            // Schannel no acepta claves efímeras: se reimporta desde PFX.
            c = X509CertificateLoader.LoadPkcs12(withKey.Export(X509ContentType.Pfx), null);
            _leaves[host] = c;
            return c;
        }
    }

    // NameConstraints: permitidos solo los dominios (y sus subdominios); excluidas todas las IP v4 y v6.
    static X509Extension NameConstraints(IEnumerable<string> domains)
    {
        var w = new AsnWriter(AsnEncodingRules.DER);
        using (w.PushSequence())
        {
            using (w.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 0)))
                foreach (var d in domains)
                    using (w.PushSequence())
                        w.WriteCharacterString(UniversalTagNumber.IA5String, d, new Asn1Tag(TagClass.ContextSpecific, 2));
            using (w.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 1)))
            {
                using (w.PushSequence()) w.WriteOctetString(new byte[8], new Asn1Tag(TagClass.ContextSpecific, 7));
                using (w.PushSequence()) w.WriteOctetString(new byte[32], new Asn1Tag(TagClass.ContextSpecific, 7));
            }
        }
        return new X509Extension("2.5.29.30", w.Encode(), true);
    }

    public void Dispose()
    {
        _key.Dispose();
        lock (_leaves) { foreach (var c in _leaves.Values) c.Dispose(); _leaves.Clear(); }
    }
}
