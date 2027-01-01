using System.Security.Cryptography;
using System.Text;

namespace DouyinParse.Infrastructure.Signing;

/// <summary>
/// X-Bogus signature ported from the v2 Python implementation
/// (based on Evil0ctal/Douyin_TikTok_Download_API).
/// </summary>
internal sealed class XBogus
{
    public const string DefaultUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 " +
        "(KHTML, like Gecko) Chrome/122.0.0.0 Safari/537.36 Edg/122.0.0.0";

    private const string Charset = "Dkdpgh4ZKsQB80/Mfvw36XI1R25-WUAlEi7NLboqYTOPuzmFjJnryx9HVGcaStCe=";
    private const uint Constant = 536919696;
    private static readonly byte[] UaKey = [0x00, 0x01, 0x0c];
    private static readonly byte[] Rc4Key = [0xff];

    private readonly int[] charMap = new int[128];
    private readonly Func<long> nowSeconds;
    private readonly string userAgent;

    public XBogus(string? userAgent = null, Func<long>? nowSeconds = null)
    {
        this.userAgent = string.IsNullOrEmpty(userAgent) ? DefaultUserAgent : userAgent;
        this.nowSeconds = nowSeconds ?? (() => DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        Array.Fill(charMap, -1);
        for (var i = 0; i < 10; i++)
            charMap[48 + i] = i;
        for (var i = 0; i < 6; i++)
            charMap[97 + i] = 10 + i;
    }

    public (string SignedPath, string XBogus, string UserAgent) GetXBogus(string urlPath)
    {
        var rc4Encrypted = Rc4Encrypt(UaKey, Encoding.Latin1.GetBytes(userAgent));
        var array1 = Md5StrToArray(Md5(Convert.ToBase64String(rc4Encrypted)));
        var array2 = Md5StrToArray(Md5(Md5StrToArray("d41d8cd98f00b204e9800998ecf8427e")));
        var urlPathArray = Md5Encrypt(urlPath);

        var timer = nowSeconds();
        // The Python reference stores 0.00390625 here; it is truncated to 0 before either use.
        var values = new List<int>
        {
            64, 0, 1, 12,
            urlPathArray[14], urlPathArray[15],
            array2[14], array2[15],
            array1[14], array1[15],
            (int)((timer >> 24) & 255), (int)((timer >> 16) & 255),
            (int)((timer >> 8) & 255), (int)(timer & 255),
            (int)((Constant >> 24) & 255), (int)((Constant >> 16) & 255),
            (int)((Constant >> 8) & 255), (int)(Constant & 255)
        };
        var xorResult = values[0];
        for (var i = 1; i < values.Count; i++)
            xorResult ^= values[i];
        values.Add(xorResult);

        var merged = new List<int>(values.Count);
        for (var i = 0; i < values.Count; i += 2)
            merged.Add(values[i]);
        for (var i = 1; i < values.Count; i += 2)
            merged.Add(values[i]);

        // _encoding_conversion(*merge_array) keeps this exact parameter order.
        var encoded = new byte[19];
        encoded[0] = (byte)merged[0];
        encoded[1] = (byte)merged[10];
        int[] order = [1, 11, 2, 12, 3, 13, 4, 14, 5, 15, 6, 16, 7, 17, 8, 18, 9];
        for (var i = 0; i < order.Length; i++)
            encoded[i + 2] = (byte)merged[order[i]];

        var encrypted = Rc4Encrypt(Rc4Key, encoded);
        var garbled = new List<int>(encrypted.Length + 2) { 2, 255 };
        foreach (var value in encrypted)
            garbled.Add(value);

        var builder = new StringBuilder();
        for (var i = 0; i + 2 < garbled.Count; i += 3)
        {
            var x = ((garbled[i] & 255) << 16) | ((garbled[i + 1] & 255) << 8) | garbled[i + 2];
            builder.Append(Charset[(x >> 18) & 63]);
            builder.Append(Charset[(x >> 12) & 63]);
            builder.Append(Charset[(x >> 6) & 63]);
            builder.Append(Charset[x & 63]);
        }

        var xb = builder.ToString();
        return ($"{urlPath}&X-Bogus={xb}", xb, userAgent);
    }

    private static string Md5(string text)
    {
        // Mirrors Python's [ord(c) for c in data] -> bytes(arr).
        var bytes = new byte[text.Length];
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] > 255)
                throw new ArgumentException("X-Bogus input must be ISO-8859-1.", nameof(text));
            bytes[i] = (byte)text[i];
        }
        return Md5(bytes);
    }

    private static string Md5(byte[] data) =>
        Convert.ToHexString(MD5.HashData(data)).ToLowerInvariant();

    private byte[] Md5StrToArray(string md5)
    {
        var result = new byte[md5.Length / 2];
        for (var i = 0; i < result.Length; i++)
        {
            var high = HexValue(md5[i * 2]);
            var low = HexValue(md5[i * 2 + 1]);
            result[i] = (byte)((high << 4) | low);
        }
        return result;
    }

    private int HexValue(char c)
    {
        var value = c < charMap.Length ? charMap[c] : -1;
        return value >= 0 ? value : throw new FormatException("Invalid hex digit in MD5 string.");
    }

    private byte[] Md5Encrypt(string urlPath)
    {
        var first = Md5(urlPath);
        var second = Md5(Md5StrToArray(first));
        return Md5StrToArray(second);
    }

    private static byte[] Rc4Encrypt(byte[] key, byte[] data)
    {
        var s = new byte[256];
        for (var i = 0; i < s.Length; i++)
            s[i] = (byte)i;
        var j = 0;
        for (var i = 0; i < s.Length; i++)
        {
            j = (j + s[i] + key[i % key.Length]) % 256;
            (s[i], s[j]) = (s[j], s[i]);
        }

        var iStream = 0;
        j = 0;
        var result = new byte[data.Length];
        for (var k = 0; k < data.Length; k++)
        {
            iStream = (iStream + 1) % 256;
            j = (j + s[iStream]) % 256;
            (s[iStream], s[j]) = (s[j], s[iStream]);
            result[k] = (byte)(data[k] ^ s[(s[iStream] + s[j]) % 256]);
        }
        return result;
    }
}
