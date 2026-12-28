using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using MembershipManager.Data;
using MembershipManager.Services;

namespace MembershipManager.Web;

internal static class LocalHttpsCertificate
{
    private const string Password = "vfw-local-https";

    public static string CertificateFile =>
        Path.Combine(DatabasePaths.DirectoryPath, "web-https.pfx");

    public static string PublicCertificateFile =>
        Path.Combine(DatabasePaths.DirectoryPath, "web-https.cer");

    public static X509Certificate2 GetOrCreate(NetworkSettings settings)
    {
        Directory.CreateDirectory(DatabasePaths.DirectoryPath);
        var needed = RequiredNames(settings);
        if (TryLoad(out var existing) && Covers(existing, needed) && existing.NotAfter > DateTime.Now.AddDays(14))
        {
            Trust(existing);
            return existing;
        }

        existing?.Dispose();
        var created = Create(needed);
        File.WriteAllBytes(CertificateFile, created.Export(X509ContentType.Pfx, Password));
        File.WriteAllBytes(PublicCertificateFile, created.Export(X509ContentType.Cert));
        Trust(created);
        return created;
    }

    private static bool TryLoad(out X509Certificate2 certificate)
    {
        certificate = null!;
        if (!File.Exists(CertificateFile))
        {
            return false;
        }

        try
        {
            certificate = LoadPfx(File.ReadAllBytes(CertificateFile));
            return certificate.HasPrivateKey;
        }
        catch
        {
            return false;
        }
    }

    private static X509Certificate2 Create(IReadOnlyList<string> names)
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest(
            "CN=VFW Membership Manager",
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, false));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(
            X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment,
            true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(
            new OidCollection { new Oid("1.3.6.1.5.5.7.3.1") },
            false));

        var san = new SubjectAlternativeNameBuilder();
        foreach (var name in names)
        {
            if (IPAddress.TryParse(name, out var address))
            {
                san.AddIpAddress(address);
            }
            else
            {
                san.AddDnsName(name);
            }
        }

        request.CertificateExtensions.Add(san.Build());
        using var created = request.CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddYears(5));
        return LoadPfx(created.Export(X509ContentType.Pfx, Password));
    }

    private static X509Certificate2 LoadPfx(byte[] bytes)
    {
        var flags = X509KeyStorageFlags.Exportable;
        flags |= OperatingSystem.IsWindows()
            ? X509KeyStorageFlags.UserKeySet | X509KeyStorageFlags.PersistKeySet
            : X509KeyStorageFlags.EphemeralKeySet;
        return new X509Certificate2(bytes, Password, flags);
    }

    private static IReadOnlyList<string> RequiredNames(NetworkSettings settings)
    {
        var names = new List<string> { "localhost", "127.0.0.1" };
        names.AddRange(NetworkSettings.LanAddresses());
        var host = Dns.GetHostName();
        if (!string.IsNullOrWhiteSpace(host))
        {
            names.Add(host);
        }

        return names.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static bool Covers(X509Certificate2 certificate, IReadOnlyList<string> names)
    {
        var san = certificate.Extensions["Subject Alternative Name"]?.Format(false) ?? string.Empty;
        return names.All(name => san.Contains(name, StringComparison.OrdinalIgnoreCase));
    }

    private static void Trust(X509Certificate2 certificate)
    {
        try
        {
            var publicBytes = certificate.Export(X509ContentType.Cert);
            _ = Task.Run(() => TrustCore(publicBytes));
        }
        catch
        {
            // The browser can still open the site after the officer accepts the local certificate.
        }
    }

    private static void TrustCore(byte[] publicBytes)
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                using var publicCert = new X509Certificate2(publicBytes);
                using var store = new X509Store(StoreName.Root, StoreLocation.CurrentUser);
                store.Open(OpenFlags.ReadWrite);
                if (!store.Certificates.Cast<X509Certificate2>().Any(item => item.Thumbprint == publicCert.Thumbprint))
                {
                    store.Add(publicCert);
                }

                return;
            }

            if (OperatingSystem.IsMacOS())
            {
                RunTrustTool("security", $"add-trusted-cert -d -r trustRoot -k \"{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library/Keychains/login.keychain-db")}\" \"{PublicCertificateFile}\"");
                return;
            }

            var nss = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".pki", "nssdb");
            Directory.CreateDirectory(nss);
            RunTrustTool("certutil", $"-d sql:{nss} -A -t \"C,,\" -n \"VFW Membership Manager\" -i \"{PublicCertificateFile}\"");
        }
        catch
        {
        }
    }

    private static void RunTrustTool(string fileName, string arguments)
    {
        try
        {
            using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            });
            process?.WaitForExit(8000);
        }
        catch
        {
        }
    }
}
