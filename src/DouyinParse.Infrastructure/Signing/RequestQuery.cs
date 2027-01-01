namespace DouyinParse.Infrastructure.Signing;

/// <summary>Query encoding compatible with Python's <c>urlencode</c> (quote_plus, safe='').</summary>
internal static class RequestQuery
{
    public static string Encode(IEnumerable<KeyValuePair<string, string>> parameters) =>
        string.Join("&", parameters.Select(p => Escape(p.Key) + "=" + Escape(p.Value)));

    public static string Escape(string text) =>
        Uri.EscapeDataString(text).Replace("%20", "+", StringComparison.Ordinal);
}
