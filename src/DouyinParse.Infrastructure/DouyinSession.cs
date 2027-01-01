using System.IO;
using System.Text;

namespace DouyinParse.Infrastructure;

/// <summary>Cookie helpers shared by the HTTP client and the desktop QR login flow.</summary>
public static class DouyinSession
{
    public const string UserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 " +
        "(KHTML, like Gecko) Chrome/130.0.0.0 Safari/537.36";
    public const string CookieFileName = "douyin_cookie.txt";
    public const int MaxCookieBytes = 64 * 1024;

    // Keep the transport exception and HTTP status intact. Only attach a flag, never the Cookie.
    private static readonly object MissingLoginKey = new();

    public static bool IsLoginMissing(Exception error) => error.Data[MissingLoginKey] is true;

    internal static T WithLoginHint<T>(T error, string cookie) where T : Exception
    {
        if (!IsLoggedIn(ParsePairs(cookie)))
            error.Data[MissingLoginKey] = true;
        return error;
    }

    public static bool IsLoggedIn(IEnumerable<KeyValuePair<string, string>> cookies) =>
        cookies.Any(c => string.Equals(c.Key, "sessionid", StringComparison.Ordinal) &&
                         !string.IsNullOrEmpty(c.Value));

    public static bool HasGatewayFields(string? cookie)
    {
        var names = ParsePairs(cookie ?? "").Select(pair => pair.Key).ToHashSet(StringComparer.Ordinal);
        return names.Contains("UIFID") || names.Contains("UIFID_TEMP") || names.Contains("s_v_web_id");
    }

    public static string BuildCookie(IEnumerable<KeyValuePair<string, string>> cookies)
    {
        var header = string.Join("; ", cookies
            .Where(cookie => !string.IsNullOrEmpty(cookie.Key) && cookie.Value is not null)
            .Select(cookie => $"{cookie.Key}={cookie.Value}"));
        return Normalize(header);
    }

    public static string Normalize(string? cookie)
    {
        var value = (cookie ?? "").TrimStart('\uFEFF').Trim();
        if (value.Length > MaxCookieBytes || value.Any(c => c is < ' ' or > '~'))
            throw new InvalidDataException("Cookie 必须是单行 ASCII 文本，请检查后重启程序。");
        return value;
    }

    public static void Save(string path, string cookie)
    {
        var value = Normalize(cookie);
        var fullPath = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
        var temp = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, value, new UTF8Encoding(false));
            File.Move(temp, fullPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    public static bool IsDouyinDomain(string? domain)
    {
        if (string.IsNullOrWhiteSpace(domain)) return false;
        var normalized = domain.Trim().TrimStart('.').ToLowerInvariant();
        return normalized is "douyin.com" or "www.douyin.com";
    }

    internal static IEnumerable<KeyValuePair<string, string>> ParsePairs(string cookie)
    {
        foreach (var part in cookie.Split(';'))
        {
            var segment = part.Trim();
            var separator = segment.IndexOf('=');
            if (separator <= 0) continue;
            yield return new(segment[..separator].Trim(), segment[(separator + 1)..].Trim());
        }
    }
}
