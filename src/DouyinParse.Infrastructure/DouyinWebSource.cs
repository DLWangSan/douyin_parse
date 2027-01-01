using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Text.Json;
using DouyinParse.Core;
using DouyinParse.Infrastructure.Signing;

namespace DouyinParse.Infrastructure;

/// <summary>
/// Ordinary HTTPS requests with the v2 A-Bogus / X-Bogus signatures.
/// Only the fixed API endpoints receive the local session and Cookie context.
/// </summary>
public sealed class DouyinWebSource : IDouyinSource, IDisposable
{
    private const string Api = "https://www.douyin.com/aweme/v1/web/aweme/";
    private const string HomeReferer = "https://www.douyin.com/";
    private const string UserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 " +
        "(KHTML, like Gecko) Chrome/130.0.0.0 Safari/537.36";
    private const int MaxRedirects = 5;
    private const int MaxCookieBytes = 64 * 1024;

    private static readonly (string Key, string Value)[] BaseParams =
    [
        ("device_platform", "webapp"),
        ("aid", "6383"),
        ("channel", "channel_pc_web"),
        ("pc_client_type", "1"),
        ("version_code", "190500"),
        ("version_name", "19.5.0"),
        ("cookie_enabled", "true"),
        ("browser_language", "zh-CN"),
        ("browser_platform", "Win32"),
        ("browser_name", "Edge"),
        ("browser_online", "true"),
        ("engine_name", "Blink"),
        ("os_name", "Windows"),
        ("os_version", "10"),
        ("platform", "PC"),
        ("screen_width", "1920"),
        ("screen_height", "1080")
    ];

    private readonly HttpClient client;
    private readonly Lazy<string> cookie;
    private readonly ABogus abogus = new();
    private readonly XBogus xbogus = new(UserAgent);

    public DouyinWebSource() : this(CreateHandler(), LocalSession()) { }

    public DouyinWebSource(string? cookie) : this(CreateHandler(), cookie) { }

    internal DouyinWebSource(HttpMessageHandler handler, string? cookie = null)
        : this(handler, new Lazy<string>(() => CleanCookie(cookie ?? ""))) { }

    private DouyinWebSource(HttpMessageHandler handler, Lazy<string> cookie)
    {
        this.cookie = cookie;
        client = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(15),
            MaxResponseContentBufferSize = 8 * 1024 * 1024
        };
    }

    public async Task<ShareTarget> ResolveAsync(Uri uri, CancellationToken cancellationToken)
    {
        for (var hop = 0; hop <= MaxRedirects; hop++)
        {
            if (!ShareLinks.IsAllowedUri(uri))
                throw new InvalidDataException("分享链接指向不受支持的地址。");

            var target = ShareTarget.FromText(uri.AbsoluteUri);
            if (target.VideoId is not null || target.SecUid is not null)
                return target;

            if (uri.Scheme == Uri.UriSchemeHttp)
                uri = new UriBuilder(uri) { Scheme = Uri.UriSchemeHttps, Port = -1 }.Uri;
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
            request.Headers.TryAddWithoutValidation("Referer", HomeReferer);
            using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode is HttpStatusCode.Moved or HttpStatusCode.Found or HttpStatusCode.SeeOther
                or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect)
            {
                if (response.Headers.Location is not { } location || !Uri.TryCreate(uri, location, out var next))
                    throw new InvalidDataException("分享链接跳转缺少有效地址。");
                uri = next;
                continue;
            }

            response.EnsureSuccessStatusCode();
            var html = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return new ShareTarget(ShareLinks.GetVideoIdFromHtml(html), null);
        }
        throw new InvalidDataException("分享链接重定向次数过多。");
    }

    public async Task<JsonElement> GetDetailAsync(string videoId, CancellationToken cancellationToken)
    {
        // Reading the lazy session here validates the Cookie before any request is attempted.
        var session = ParseSession(cookie.Value);
        var parameters = CreateBaseParams();
        parameters.Add(new("aweme_id", videoId));
        ApplyArgusContext(parameters, session);
        var escapedId = Uri.EscapeDataString(videoId);
        try
        {
            return await ReadAsync(Api + "detail/", parameters, session,
                $"https://www.douyin.com/video/{escapedId}", cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidDataException or JsonException)
        {
            if (ex is HttpRequestException { StatusCode: { } status } && IsRedirect(status))
                throw;
            // v2 retries detail requests with the note page as Referer when the first attempt fails.
            return await ReadAsync(Api + "detail/", parameters, session,
                $"https://www.douyin.com/note/{escapedId}", cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<JsonElement> GetPostsAsync(string secUid, long cursor, int count, CancellationToken cancellationToken)
    {
        var session = ParseSession(cookie.Value);
        var parameters = CreateBaseParams();
        parameters.Add(new("sec_user_id", secUid));
        parameters.Add(new("max_cursor", cursor.ToString(CultureInfo.InvariantCulture)));
        parameters.Add(new("count", count.ToString(CultureInfo.InvariantCulture)));
        parameters.Add(new("locate_query", "false"));
        parameters.Add(new("show_live_replay_strategy", "1"));
        parameters.Add(new("need_time_list", "1"));
        parameters.Add(new("time_list_query", "0"));
        parameters.Add(new("whale_cut_token", ""));
        parameters.Add(new("cut_version", "1"));
        parameters.Add(new("publish_video_strategy_type", "2"));
        ApplyArgusContext(parameters, session);
        return await ReadAsync(Api + "post/", parameters, session, HomeReferer, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<JsonElement> ReadAsync(string apiUrl, List<KeyValuePair<string, string>> parameters,
        SessionContext session, string referer, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var query = RequestQuery.Encode(parameters);

        var aBogus = abogus.GetValue(query);
        var aBogusUrl = $"{apiUrl}?{query}&a_bogus={Uri.EscapeDataString(aBogus)}";
        var first = await AttemptAsync(aBogusUrl, referer, session, ct).ConfigureAwait(false);
        if (first.Data is { } data)
            return data;
        // Never follow an external redirect from an API endpoint.
        if (first.Status is { } firstStatus && IsRedirect(firstStatus))
            throw first.Error!;
        // v2 stops immediately when the gateway reports the missing UIFID context.
        if (first.Status == HttpStatusCode.Forbidden &&
            first.Body?.Contains("Uifid Not Found", StringComparison.Ordinal) == true)
            throw first.Error!;

        var (signedQuery, _, _) = xbogus.GetXBogus(query);
        var xBogusUrl = $"{apiUrl}?{signedQuery}";
        var second = await AttemptAsync(xBogusUrl, referer, session, ct).ConfigureAwait(false);
        if (second.Data is { } fallback)
            return fallback;

        ExceptionDispatchInfo.Capture(second.Error!).Throw();
        throw new UnreachableException();
    }

    private async Task<AttemptResult> AttemptAsync(string url, string referer, SessionContext session,
        CancellationToken ct)
    {
        using var request = CreateRequest(url, referer, session);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
            .ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            var error = new HttpRequestException($"接口请求失败，HTTP {(int)response.StatusCode}。", null,
                response.StatusCode);
            return new AttemptResult(null, response.StatusCode, body, error);
        }
        if (string.IsNullOrWhiteSpace(body))
            return new AttemptResult(null, response.StatusCode, body, new InvalidDataException("接口返回了空响应。"));

        JsonElement data;
        try
        {
            data = JsonSerializer.Deserialize<JsonElement>(body);
        }
        catch (JsonException ex)
        {
            return new AttemptResult(null, response.StatusCode, body, ex);
        }
        if (data.ValueKind != JsonValueKind.Object)
            return new AttemptResult(null, response.StatusCode, body, new InvalidDataException("接口未返回 JSON 对象。"));
        if (data.TryGetProperty("status_code", out var code) && code.ToString() != "0")
            return new AttemptResult(null, response.StatusCode, body, new InvalidDataException("接口返回非成功状态。"));
        return new AttemptResult(data, response.StatusCode, body, null);
    }

    private static bool IsRedirect(HttpStatusCode status) =>
        status is HttpStatusCode.Moved or HttpStatusCode.Found or HttpStatusCode.SeeOther
            or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect;

    private static HttpRequestMessage CreateRequest(string url, string referer, SessionContext session)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, new Uri(url));
        request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
        request.Headers.TryAddWithoutValidation("Accept", "application/json, text/plain, */*");
        request.Headers.TryAddWithoutValidation("Accept-Language", "zh-CN,zh;q=0.9,en;q=0.8");
        request.Headers.TryAddWithoutValidation("Referer", referer);
        request.Headers.TryAddWithoutValidation("Origin", "https://www.douyin.com");
        request.Headers.TryAddWithoutValidation("Sec-Fetch-Site", "same-site");
        request.Headers.TryAddWithoutValidation("Sec-Fetch-Mode", "cors");
        request.Headers.TryAddWithoutValidation("Sec-Fetch-Dest", "empty");
        if (session.Cookie.Length > 0)
            request.Headers.TryAddWithoutValidation("Cookie", session.Cookie);
        if (session.Uifid.Length > 0)
            request.Headers.TryAddWithoutValidation("uifid", session.Uifid);
        request.Headers.TryAddWithoutValidation("x-tt-argus", "1");
        return request;
    }

    private static List<KeyValuePair<string, string>> CreateBaseParams()
    {
        var parameters = new List<KeyValuePair<string, string>>(BaseParams.Length + 10);
        foreach (var (key, value) in BaseParams)
            parameters.Add(new(key, value));
        return parameters;
    }

    private static void ApplyArgusContext(List<KeyValuePair<string, string>> parameters, SessionContext session)
    {
        if (session.Uifid.Length > 0)
            SetDefault(parameters, "uifid", session.Uifid);
        if (session.VerifyFp is not null)
        {
            SetDefault(parameters, "verifyFp", session.VerifyFp);
            SetDefault(parameters, "fp", session.VerifyFp);
        }
    }

    private static void SetDefault(List<KeyValuePair<string, string>> parameters, string key, string value)
    {
        foreach (var parameter in parameters)
            if (parameter.Key == key)
                return;
        parameters.Add(new(key, value));
    }

    private static SessionContext ParseSession(string cookie)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var part in cookie.Split(';'))
        {
            var segment = part.Trim();
            var separator = segment.IndexOf('=');
            if (separator <= 0)
                continue;
            values[segment[..separator].Trim()] = segment[(separator + 1)..].Trim();
        }

        if (!values.TryGetValue("UIFID", out var uifid) || uifid.Length == 0)
            values.TryGetValue("UIFID_TEMP", out uifid);
        values.TryGetValue("s_v_web_id", out var verifyFp);
        return new SessionContext(cookie, uifid ?? "",
            string.IsNullOrEmpty(verifyFp) ? null : verifyFp);
    }

    private static Lazy<string> LocalSession()
    {
        // Pin the startup directory, but don't read credentials on startup, import or link resolution.
        var path = Path.GetFullPath("douyin_cookie.txt");
        return new(() => LoadCookie(Environment.GetEnvironmentVariable("DOUYIN_COOKIE"), path));
    }

    internal static string LoadCookie(string? environment, string path)
    {
        if (!string.IsNullOrWhiteSpace(environment))
            return CleanCookie(environment);
        try
        {
            using var file = File.OpenRead(path);
            if (file.Length > MaxCookieBytes)
                throw new InvalidDataException("Cookie 文件过大，请检查文件内容。");
            using var reader = new StreamReader(file, Encoding.UTF8);
            return CleanCookie(reader.ReadToEnd());
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return "";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new InvalidDataException("无法读取 douyin_cookie.txt，请检查文件权限并重启程序。", ex);
        }
    }

    private static string CleanCookie(string text)
    {
        var value = text.TrimStart('\uFEFF').Trim();
        if (value.Length > MaxCookieBytes || value.Any(c => c is < ' ' or > '~'))
            throw new InvalidDataException("Cookie 必须是单行 ASCII 文本，请检查后重启程序。");
        return value;
    }

    private static SocketsHttpHandler CreateHandler() => new()
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        AutomaticDecompression = DecompressionMethods.All
    };

    public void Dispose() => client.Dispose();

    private sealed record SessionContext(string Cookie, string Uifid, string? VerifyFp);

    private sealed record AttemptResult(JsonElement? Data, HttpStatusCode? Status, string? Body, Exception? Error);
}
