using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;

namespace UrlShortener.ServiceDefaults.Services;

/// <summary>
/// Single source of truth for turning a PEM file into an RsaSecurityKey with a stable
/// key id. Both the signer and every verifier go through it, so the `kid` in an issued
/// token's header is guaranteed to match the `kid` a verifier computes for the same key
/// pair — the kid is derived from the SubjectPublicKeyInfo, which is byte-identical
/// whether it is exported from the private key or read from the public PEM. Loading the
/// two independently (as the previous DI wiring did — reading the public PEM only to
/// name the private key) works purely by convention and breaks silently if the files
/// ever drift apart.
/// </summary>
public static class RsaKeyLoader
{
    public static RsaSecurityKey LoadPrivate(string pemPath) => Load(pemPath);

    public static RsaSecurityKey LoadPublic(string pemPath) => Load(pemPath);

    private static RsaSecurityKey Load(string pemPath)
    {
        // Fail fast at startup with the path in the message. A missing key file is a
        // deployment fault, not a request-time condition, so this is an exception, not
        // a Result<T>.
        if (!File.Exists(pemPath))
        {
            throw new FileNotFoundException($"JWT key file not found at '{pemPath}'.", pemPath);
        }

        var rsa = RSA.Create();
        rsa.ImportFromPem(File.ReadAllText(pemPath));

        return new RsaSecurityKey(rsa) { KeyId = ComputeKeyId(rsa) };
    }

    /// <summary>RFC 7638-flavoured thumbprint: base64url(SHA-256(SubjectPublicKeyInfo)).</summary>
    public static string ComputeKeyId(RSA rsa)
        => Base64UrlEncoder.Encode(SHA256.HashData(rsa.ExportSubjectPublicKeyInfo()));
}
