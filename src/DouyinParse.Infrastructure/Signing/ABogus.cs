using System.Text;

namespace DouyinParse.Infrastructure.Signing;

/// <summary>
/// A-Bogus signature ported from the v2 Python implementation
/// (originally derived from Evil0ctal/Douyin_TikTok_Download_API and JoeanAmier/TikTokDownloader).
/// </summary>
internal sealed class ABogus
{
    private const string EndString = "cus";
    private const string DefaultBrowser = "1536|742|1536|864|0|0|0|0|1536|864|1536|864|1536|742|24|24|MacIntel";
    private const string CharsetS4 = "Dkdpgh2ZmsQB80/MfvV36XI1R45-WUAlEixNLwoqYTOPuzKFjJnry79HbGcaStCe=";
    private static readonly int[] UaCode =
    [
        76, 98, 15, 131, 97, 245, 224, 133, 122, 199,
        241, 166, 79, 34, 90, 191, 128, 126, 122, 98,
        66, 11, 14, 40, 49, 110, 110, 173, 67, 96, 138, 252
    ];

    private readonly Random random;
    private readonly Func<long> nowMilliseconds;
    private readonly int[] browserCode;
    private readonly int browserLength;

    public ABogus(Random? random = null, Func<long>? nowMilliseconds = null, string? platform = null)
    {
        this.random = random ?? Random.Shared;
        this.nowMilliseconds = nowMilliseconds ?? (() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        var browser = platform is null ? DefaultBrowser : GenerateBrowserInfo(platform);
        browserLength = browser.Length;
        browserCode = browser.Select(static c => (int)c).ToArray();
    }

    public string GetValue(string urlParams, string method = "GET", long startTime = 0, long endTime = 0,
        double? randomNum1 = null, double? randomNum2 = null, double? randomNum3 = null)
    {
        var string1 = GenerateString1(randomNum1, randomNum2, randomNum3);
        var string2 = GenerateString2(urlParams, method, startTime, endTime);
        return GenerateResult(string1 + string2);
    }

    private string GenerateString1(double? randomNum1, double? randomNum2, double? randomNum3) =>
        FromCharCode(RandomList1(randomNum1)) +
        FromCharCode(RandomList2(randomNum2)) +
        FromCharCode(RandomList3(randomNum3));

    private int[] RandomList1(double? randomNum) => RandomList(randomNum, 170, 85, 1, 2, 5, 45 & 170);
    private int[] RandomList2(double? randomNum) => RandomList(randomNum, 170, 85, 1, 0, 0, 0);
    private int[] RandomList3(double? randomNum) => RandomList(randomNum, 170, 85, 1, 0, 5, 0);

    private int[] RandomList(double? randomNum, int b, int c, int d, int e, int f, int g)
    {
        var r = randomNum ?? random.NextDouble() * 10000;
        var value = (int)r;
        var low = value & 255;
        var high = value >> 8;
        return
        [
            low & b | d,
            low & c | e,
            high & b | f,
            high & c | g
        ];
    }

    private string GenerateString2(string urlParams, string method, long startTime, long endTime)
    {
        var a = List4List(urlParams, method, startTime, endTime).ToList();
        var check = EndCheckNum(a);
        a.AddRange(browserCode);
        a.Add(check);
        return Rc4Encrypt(FromCharCode(a), "y");
    }

    private int[] List4List(string urlParams, string method, long startTime, long endTime)
    {
        if (startTime == 0)
            startTime = nowMilliseconds();
        if (endTime == 0)
            endTime = startTime + random.Next(4, 9);
        var paramsArr = GenerateCode(urlParams);
        var methodArr = GenerateCode(method);
        return List4(
            (int)((endTime >> 24) & 255), paramsArr[21], UaCode[23],
            (int)((endTime >> 16) & 255), paramsArr[22], UaCode[24],
            (int)((endTime >> 8) & 255), (int)(endTime & 255),
            (int)((startTime >> 24) & 255), (int)((startTime >> 16) & 255),
            (int)((startTime >> 8) & 255), (int)(startTime & 255),
            methodArr[21], methodArr[22],
            (int)((endTime >> 32) & 0xFF),
            (int)((startTime >> 32) & 0xFF),
            browserLength);
    }

    private static int[] List4(int a, int b, int c, int d, int e, int f, int g, int h, int i, int j,
        int k, int m, int n, int o, int p, int q, int r) =>
    [
        44, a, 0, 0, 0, 0, 24, b, n, 0, c, d, 0, 0, 0, 1, 0, 239,
        e, o, f, g, 0, 0, 0, 0, h, 0, 0, 14, i, j, 0, k, m, 3, p, 1,
        q, 1, r, 0, 0, 0
    ];

    private static int[] GenerateCode(string text) =>
        Sm3.Hash(Sm3.Hash(text + EndString)).Select(static b => (int)b).ToArray();

    private static int EndCheckNum(IEnumerable<int> values)
    {
        var result = 0;
        foreach (var value in values)
            result ^= value;
        return result;
    }

    private static string FromCharCode(IEnumerable<int> codes)
    {
        var builder = new StringBuilder();
        foreach (var code in codes)
            builder.Append((char)code);
        return builder.ToString();
    }

    private static string Rc4Encrypt(string plaintext, string key)
    {
        var s = new int[256];
        for (var i = 0; i < s.Length; i++)
            s[i] = i;
        var j = 0;
        for (var i = 0; i < s.Length; i++)
        {
            j = (j + s[i] + key[i % key.Length]) % 256;
            (s[i], s[j]) = (s[j], s[i]);
        }

        var iStream = 0;
        j = 0;
        var result = new char[plaintext.Length];
        for (var k = 0; k < plaintext.Length; k++)
        {
            iStream = (iStream + 1) % 256;
            j = (j + s[iStream]) % 256;
            (s[iStream], s[j]) = (s[j], s[iStream]);
            var t = (s[iStream] + s[j]) % 256;
            result[k] = (char)(s[t] ^ plaintext[k]);
        }
        return new string(result);
    }

    private static string GenerateResult(string value)
    {
        var builder = new StringBuilder();
        for (var i = 0; i < value.Length; i += 3)
        {
            var remaining = value.Length - i;
            if (remaining >= 3)
            {
                var n = (value[i] << 16) | (value[i + 1] << 8) | value[i + 2];
                builder.Append(CharsetS4[(n >> 18) & 63]);
                builder.Append(CharsetS4[(n >> 12) & 63]);
                builder.Append(CharsetS4[(n >> 6) & 63]);
                builder.Append(CharsetS4[n & 63]);
            }
            else if (remaining == 2)
            {
                var n = (value[i] << 16) | (value[i + 1] << 8);
                builder.Append(CharsetS4[(n >> 18) & 63]);
                builder.Append(CharsetS4[(n >> 12) & 63]);
                builder.Append(CharsetS4[(n >> 6) & 63]);
            }
            else
            {
                var n = value[i] << 16;
                builder.Append(CharsetS4[(n >> 18) & 63]);
                builder.Append(CharsetS4[(n >> 12) & 63]);
            }
        }

        var padding = (4 - builder.Length % 4) % 4;
        builder.Append('=', padding);
        return builder.ToString();
    }

    private string GenerateBrowserInfo(string platform)
    {
        var innerWidth = random.Next(1280, 1921);
        var innerHeight = random.Next(720, 1081);
        var outerWidth = random.Next(innerWidth, 1921);
        var outerHeight = random.Next(innerHeight, 1081);
        int[] values =
        [
            innerWidth, innerHeight, outerWidth, outerHeight,
            0, random.Next(2) * 30, 0, 0,
            outerWidth, outerHeight, outerWidth, outerHeight,
            innerWidth, innerHeight, 24, 24
        ];
        return string.Join('|', values) + "|" + platform;
    }
}
