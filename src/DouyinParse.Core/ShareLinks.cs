using System.Text.RegularExpressions;

namespace DouyinParse.Core;

/// <summary>Extracts links and identifiers locally, without following redirects.</summary>
public static partial class ShareLinks
{
    public static bool IsAllowedUri(Uri uri)
    {
        if (!uri.IsAbsoluteUri || uri.Scheme is not ("http" or "https") ||
            !uri.IsDefaultPort || uri.UserInfo.Length != 0 || uri.HostNameType != UriHostNameType.Dns)
            return false;

        var host = uri.IdnHost;
        return host.Equals("douyin.com", StringComparison.OrdinalIgnoreCase) ||
               host.EndsWith(".douyin.com", StringComparison.OrdinalIgnoreCase) ||
               host.Equals("iesdouyin.com", StringComparison.OrdinalIgnoreCase) ||
               host.Equals("www.iesdouyin.com", StringComparison.OrdinalIgnoreCase);
    }

    public static Uri? ExtractUri(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;

        foreach (Match match in Link().Matches(input))
        {
            var text = match.Value.TrimEnd('.', ',', ';', '!', ')', ']', '}');
            if (!text.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
                !text.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                text = "https://" + text;
            if (Uri.TryCreate(text, UriKind.Absolute, out var uri) && IsAllowedUri(uri))
                return uri;
        }
        return null;
    }

    public static string? GetVideoId(string? input) => GetField(input, WorkPath(), WorkQuery());

    public static string? GetSecUid(string? input) => GetField(input, UserPath(), UserQuery());

    private static string? GetField(string? input, Regex pathPattern, Regex queryPattern)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;

        var uri = ExtractUri(input);
        var text = uri?.PathAndQuery ?? input.Trim();
        // Also accept bare paths and query fields, but never parse an unrelated URL as a path.
        if (uri is null && !BareInput().IsMatch(text)) return null;
        var path = pathPattern.Match(text);
        if (path.Success) return path.Groups[1].Value;
        var query = queryPattern.Match(text);
        return query.Success ? query.Groups[1].Value : null;
    }

    public static string? GetVideoIdFromHtml(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return null;

        // Prefer explicit metadata over incidental links. HTML contains many unrelated short IDs.
        var match = HtmlField().Match(html);
        if (!match.Success) match = HtmlLink().Match(html);
        return match.Success ? match.Groups[1].Value : null;
    }

    // Require a host boundary before trimming the punctuation or prose after a link.
    [GeneratedRegex(@"(?<![a-z0-9_./\\@%+=-])(?:https?://)?" +
        @"(?:(?:[a-z0-9-]{1,63}\.)*douyin\.com|(?:www\.)?iesdouyin\.com)(?=[/?#:\s]|$)" +
        """[^\s<>"'“”‘’（）【】《》，。；！？、：\u4e00-\u9fff]*""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Link();

    [GeneratedRegex(@"^(?:/?(?:share/)?(?:video|note|aweme/detail|user)/|[?&]|(?:video_id|aweme_id|note_id|sec_uid)=)")]
    private static partial Regex BareInput();

    [GeneratedRegex(@"^/?(?:share/)?(?:video|note|aweme/detail)/([0-9]+)(?=[/?#]|$)")]
    private static partial Regex WorkPath();

    [GeneratedRegex(@"(?:^|[?&])(?:video_id|aweme_id|note_id)=([0-9]+)(?=[&#]|$)")]
    private static partial Regex WorkQuery();

    [GeneratedRegex(@"^/?(?:share/)?user/([a-zA-Z0-9_-]+={0,2})(?=[/?#]|$)")]
    private static partial Regex UserPath();

    [GeneratedRegex(@"(?:^|[?&])sec_uid=([a-zA-Z0-9_-]+={0,2})(?=[&#]|$)")]
    private static partial Regex UserQuery();

    [GeneratedRegex(@"""(?:aweme_id|itemId|video_id|note_id)""\s*:\s*""?([0-9]{15,})(?=[""\s,}]|$)")]
    private static partial Regex HtmlField();

    [GeneratedRegex(@"(?:/(?:video|note|aweme/detail)/|(?:aweme_id|video_id|note_id)=)([0-9]{15,})(?![a-zA-Z0-9_])")]
    private static partial Regex HtmlLink();
}
