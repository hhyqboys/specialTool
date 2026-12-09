using System.Security.Cryptography;
using System.Text;

namespace Sumarte.MotorStudio.Models;

/// <summary>
/// JSON 头部混淆 / 反混淆器。
/// 算法：随机盐(4字节) + 与固定密钥派生的哈希流逐字节异或 + 整体反转。
/// 效果：混淆后的二进制不可直接阅读，且每次混淆结果因随机盐而不同。
/// 输出格式：[4字节随机盐][混淆载荷]，为可逆变换，解密时按逆序还原。
/// </summary>
public static class JsonObfuscator
{
    private static readonly byte[] FixedKey =
        Encoding.UTF8.GetBytes("BinEncryptor::Obfuscate::2026");

    /// <summary>混淆：返回 [4字节随机盐][混淆载荷]</summary>
    public static byte[] Obfuscate(byte[] data)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(4);
        byte[] stream = DeriveStream(salt);

        byte[] xored = new byte[data.Length];
        for (int i = 0; i < data.Length; i++)
            xored[i] = (byte)(data[i] ^ stream[i % stream.Length]);

        Array.Reverse(xored);

        byte[] result = new byte[4 + xored.Length];
        Buffer.BlockCopy(salt, 0, result, 0, 4);
        Buffer.BlockCopy(xored, 0, result, 4, xored.Length);
        return result;
    }

    /// <summary>反混淆：输入 [4字节随机盐][混淆载荷]，还原原始字节</summary>
    public static byte[] Deobfuscate(byte[] input)
    {
        if (input.Length < 5)
            throw new ArgumentException("混淆数据长度非法", nameof(input));

        byte[] salt = input.AsSpan(0, 4).ToArray();
        byte[] payload = input.AsSpan(4).ToArray();
        Array.Reverse(payload);

        byte[] stream = DeriveStream(salt);
        byte[] result = new byte[payload.Length];
        for (int i = 0; i < payload.Length; i++)
            result[i] = (byte)(payload[i] ^ stream[i % stream.Length]);
        return result;
    }

    /// <summary>由固定密钥 + 随机盐派生 32 字节异或流（循环使用）</summary>
    private static byte[] DeriveStream(byte[] salt)
    {
        using var sha = SHA256.Create();
        byte[] key = new byte[FixedKey.Length + salt.Length];
        Buffer.BlockCopy(FixedKey, 0, key, 0, FixedKey.Length);
        Buffer.BlockCopy(salt, 0, key, FixedKey.Length, salt.Length);
        return sha.ComputeHash(key);
    }
}
