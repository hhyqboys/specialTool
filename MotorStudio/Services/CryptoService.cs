using System.IO;
using System.Security.Cryptography;

namespace Sumarte.MotorStudio.Services;

/// <summary>
/// AES-256-CBC 加解密服务。
/// 每次加密随机生成密钥与 IV，并以外参形式返回其 Base64 编码，供写入头部 JSON。
/// </summary>
public static class CryptoService
{
    /// <summary>加密明文，返回密文，并输出密钥与 IV 的 Base64</summary>
    public static byte[] Encrypt(byte[] plain, out string keyBase64, out string ivBase64)
    {
        using var aes = Aes.Create();
        aes.KeySize = 256;
        aes.BlockSize = 128;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;
        aes.GenerateKey();
        aes.GenerateIV();

        keyBase64 = Convert.ToBase64String(aes.Key);
        ivBase64 = Convert.ToBase64String(aes.IV);

        using var ms = new MemoryStream();
        using (var cs = new CryptoStream(ms, aes.CreateEncryptor(), CryptoStreamMode.Write))
        {
            cs.Write(plain, 0, plain.Length);
        }
        return ms.ToArray();
    }

    /// <summary>用给定的密钥与 IV 解密密文</summary>
    public static byte[] Decrypt(byte[] cipher, string keyBase64, string ivBase64)
    {
        using var aes = Aes.Create();
        aes.KeySize = 256;
        aes.BlockSize = 128;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;
        aes.Key = Convert.FromBase64String(keyBase64);
        aes.IV = Convert.FromBase64String(ivBase64);

        using var ms = new MemoryStream(cipher);
        using var cs = new CryptoStream(ms, aes.CreateDecryptor(), CryptoStreamMode.Read);
        using var outMs = new MemoryStream();
        cs.CopyTo(outMs);
        return outMs.ToArray();
    }
}
