using System.Security.Cryptography;
using System.Text;

namespace NexShell.Core;

public static class UpdateAuthenticity
{
    // User-scoped CNG signing key. Only the public half is embedded in NexShell.
    private const string PublicKey = "MIIBojANBgkqhkiG9w0BAQEFAAOCAY8AMIIBigKCAYEA8rw40qOiVCr2HnNFPSBNTxBCO6X42Up81BBMIY2iF0hUD9tErKc7C7NjTBWUE4gfjxtOYa/xsXhQyK14/YuPbwCVwPoRYhb7B5VVfKeSbA7pvux9O9Z8prMyICu+uqjdcd859ZXwSkDB81RqntNuBfFFl3obA6qnIB64I1/4X6AJ1l9B4AJ+9neq4VQgntzlFWNYBoKmAI96wGoe34FoA/1u4QpWtqT1/4tqdIRGVVM+NmgZ4/f771qORhZ8EbeT/2eWOLfQgAvgg3CpnH3JyofzZjdYakqmO0ocI2OxtQWhNFLaaIeF9XLBLYRcH29XGEJ9EV4tTuOe/MKPq9Dr/X36Sb4PmRY6Oj8Le71yG2hspFUr8xbs8rQf4VfMwGkAuEHEhY7tyW2LUt/laGagk2nCpDjsJIsGrX8za1zTtN9ux2Hkesm/kxtJH3aTYDceMX12qZrzQ/1jbrCyDsk37TUXI5tqKTfbWD7+uzFGhyWsXKS7TKSbIJTKBvb9tpnJAgMBAAE=";
    public const int SignatureBytes = 384;

    public static byte[] Payload(string tag, UpdatePackage package) =>
        Encoding.UTF8.GetBytes(FormattableString.Invariant(
            $"NexShell update v1\nPhantom-35/NexShell\n{tag}\n{package.Name}\n{package.Bytes}\n{package.Sha256.ToLowerInvariant()}\n"));

    public static bool Verify(string tag, UpdatePackage package, ReadOnlySpan<byte> signature)
    {
        if (signature.Length != SignatureBytes) return false;
        using var rsa = RSA.Create();
        rsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(PublicKey), out _);
        return rsa.VerifyData(Payload(tag, package), signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
    }
}
