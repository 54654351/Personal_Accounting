using System.Security.Cryptography;
using System.Text;

namespace Personal_Accounting.Services;

/// <summary>
/// 口令加密核心（不依赖任何平台 API，可单元测试）。
/// AES-256-CBC + HMAC-SHA256（先加密后校验），密钥用 PBKDF2-SHA256 从口令派生。
/// 容器结构：Magic(8) | Salt(16) | IV(16) | Cipher(N) | HMAC(32)。
/// </summary>
public static class EncryptionCore
{
    public const int Iterations = 100_000;

    private const int SaltSize = 16;
    private const int IvSize = 16;
    private const int MacSize = 32;

    private static readonly byte[] Magic = "PAENC001"u8.ToArray();

    /// <summary>按文件头判断是否为加密容器。</summary>
    public static bool IsEncrypted(byte[] data) =>
        data.Length >= Magic.Length && data.AsSpan(0, Magic.Length).SequenceEqual(Magic);

    public static byte[] Encrypt(byte[] plain, string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var iv = RandomNumberGenerator.GetBytes(IvSize);
        var (encKey, macKey) = DeriveKeys(password, salt);

        byte[] cipher;
        using (var aes = Aes.Create())
        {
            aes.Key = encKey;
            aes.IV = iv;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            using var encryptor = aes.CreateEncryptor();
            cipher = encryptor.TransformFinalBlock(plain, 0, plain.Length);
        }

        var body = new byte[Magic.Length + SaltSize + IvSize + cipher.Length];
        Buffer.BlockCopy(Magic, 0, body, 0, Magic.Length);
        Buffer.BlockCopy(salt, 0, body, Magic.Length, SaltSize);
        Buffer.BlockCopy(iv, 0, body, Magic.Length + SaltSize, IvSize);
        Buffer.BlockCopy(cipher, 0, body, Magic.Length + SaltSize + IvSize, cipher.Length);

        var mac = HMACSHA256.HashData(macKey, body);
        var output = new byte[body.Length + MacSize];
        Buffer.BlockCopy(body, 0, output, 0, body.Length);
        Buffer.BlockCopy(mac, 0, output, body.Length, MacSize);
        return output;
    }

    /// <summary>解密；口令错误或文件损坏返回 null。</summary>
    public static byte[]? TryDecrypt(byte[] data, string password)
    {
        if (string.IsNullOrEmpty(password) || !IsEncrypted(data)) return null;

        try
        {
            var bodyLength = data.Length - MacSize;
            if (bodyLength <= Magic.Length + SaltSize + IvSize) return null;

            var salt = data.AsSpan(Magic.Length, SaltSize).ToArray();
            var iv = data.AsSpan(Magic.Length + SaltSize, IvSize).ToArray();
            var (encKey, macKey) = DeriveKeys(password, salt);

            var expected = HMACSHA256.HashData(macKey, data.AsSpan(0, bodyLength).ToArray());
            if (!CryptographicOperations.FixedTimeEquals(expected, data.AsSpan(bodyLength, MacSize)))
                return null;

            var cipherLength = bodyLength - Magic.Length - SaltSize - IvSize;
            using var aes = Aes.Create();
            aes.Key = encKey;
            aes.IV = iv;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            using var decryptor = aes.CreateDecryptor();
            return decryptor.TransformFinalBlock(data, bodyLength - cipherLength, cipherLength);
        }
        catch
        {
            return null;
        }
    }

    private static (byte[] EncKey, byte[] MacKey) DeriveKeys(string password, byte[] salt)
    {
        var material = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password), salt, Iterations, HashAlgorithmName.SHA256, 64);
        return (material[..32], material[32..]);
    }
}
