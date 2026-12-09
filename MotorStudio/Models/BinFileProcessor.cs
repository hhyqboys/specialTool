using System.IO;
using System.Text.Json;
using Sumarte.MotorStudio.Services;

namespace Sumarte.MotorStudio.Models;

/// <summary>
/// 加密 bin 文件的整体处理，封装了文件二进制格式：
///
///     [0..5]      6 字节，混淆后 JSON 的二进制长度（小端序）
///     [6..6+L]    混淆后的 JSON（内含密钥 / IV / 版本号 / 日期 / 项目名 / 硬件版本号）
///     [6+L..]     AES-256 加密后的原始 bin 内容
/// </summary>
public static class BinFileProcessor
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
    };

    /// <summary>加密：构造头部 JSON → 混淆 → 按上述格式写入目标文件</summary>
    public static void EncryptToFile(byte[] sourceBin, BinHeaderInfo header, string outputPath)
    {
        byte[] encrypted = CryptoService.Encrypt(sourceBin, out string key, out string iv);
        header.Key = key;
        header.IV = iv;

        byte[] jsonBytes = JsonSerializer.SerializeToUtf8Bytes(header, JsonOptions);
        byte[] obfuscated = JsonObfuscator.Obfuscate(jsonBytes);

        using var fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write);
        WriteLength(fs, obfuscated.Length);            // 前 6 字节：混淆 JSON 长度
        fs.Write(obfuscated, 0, obfuscated.Length);    // 混淆后的 JSON
        fs.Write(encrypted, 0, encrypted.Length);      // 加密后的 bin 内容
    }

    /// <summary>解密：读取头部长度 → 反混淆 JSON → 取密钥解密剩余内容</summary>
    public static byte[] DecryptFromFile(string inputPath, out BinHeaderInfo header)
    {
        byte[] all = File.ReadAllBytes(inputPath);
        if (all.Length < 6)
            throw new InvalidDataException("文件过短，不是合法的加密 bin 文件");

        long jsonLen = ReadLength(all);
        if (jsonLen <= 0 || 6 + jsonLen > all.Length)
            throw new InvalidDataException("头部 JSON 长度非法，文件可能已损坏");

        byte[] obfuscated = all.AsSpan(6, (int)jsonLen).ToArray();
        byte[] jsonBytes = JsonObfuscator.Deobfuscate(obfuscated);

        header = JsonSerializer.Deserialize<BinHeaderInfo>(jsonBytes, JsonOptions)
                 ?? throw new InvalidDataException("头部 JSON 反序列化失败");

        byte[] encrypted = all.AsSpan(6 + (int)jsonLen).ToArray();
        return CryptoService.Decrypt(encrypted, header.Key, header.IV);
    }

    /// <summary>
    /// 仅解析头部元信息（不解密正文），用于导入加密文件时回填界面。
    /// 只读取文件头部区域，大文件也很快；非加密文件或文件损坏时返回 false。
    /// </summary>
    public static bool TryReadHeader(string inputPath, out BinHeaderInfo? header)
    {
        header = null;
        try
        {
            using var fs = new FileStream(inputPath, FileMode.Open, FileAccess.Read);

            byte[] lenBuf = new byte[6];
            if (fs.Read(lenBuf, 0, 6) < 6)
                return false;

            long jsonLen = ReadLength(lenBuf);
            if (jsonLen <= 0 || jsonLen > 4 * 1024 * 1024) // 头部 JSON 上限 4MB，防异常值
                return false;

            byte[] obfuscated = new byte[jsonLen];
            if (fs.Read(obfuscated, 0, (int)jsonLen) < jsonLen)
                return false;

            byte[] jsonBytes = JsonObfuscator.Deobfuscate(obfuscated);
            header = JsonSerializer.Deserialize<BinHeaderInfo>(jsonBytes, JsonOptions);
            return header != null;
        }
        catch
        {
            header = null;
            return false;
        }
    }

    /// <summary>将长度按小端序写入 6 字节</summary>
    private static void WriteLength(Stream s, long length)
    {
        byte[] buf = new byte[6];
        ulong v = (ulong)length;
        for (int i = 0; i < 6; i++)
            buf[i] = (byte)((v >> (8 * i)) & 0xFF);
        s.Write(buf, 0, 6);
    }

    /// <summary>从开头 6 字节按小端序读出长度</summary>
    private static long ReadLength(byte[] data)
    {
        ulong v = 0;
        for (int i = 0; i < 6; i++)
            v |= (ulong)data[i] << (8 * i);
        return (long)v;
    }
}
