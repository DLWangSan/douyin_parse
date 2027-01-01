using System.Net;
using System.Text;
using System.Text.Json;
using DouyinParse.Core;

namespace DouyinParse.Infrastructure;

/// <summary>Ordinary HTTPS requests. Only the fixed API endpoints receive the local session.</summary>
public sealed class DouyinWebSource : IDouyinSource, IDisposable
{
    private const string Api = "https://www.douyin.com/aweme/v1/web/aweme/";
    private const int MaxRedirects = 5;
    private readonly HttpClient client;
    private readonly Lazy<string> cookie;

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
            using var response = await client.GetAsync(uri, cancellationToken).ConfigureAwait(false);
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

    public Task<JsonElement> GetDetailAsync(string videoId, CancellationToken cancellationToken) =>
        ReadAsync($"detail/?aweme_id={Uri.EscapeDataString(videoId)}", cancellationToken);

    public Task<JsonElement> GetPostsAsync(string secUid, long cursor, int count, CancellationToken cancellationToken) =>
        ReadAsync($"post/?sec_user_id={Uri.EscapeDataString(secUid)}&max_cursor={cursor}&count={count}", cancellationToken);

    private async Task<JsonElement> ReadAsync(string path, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        using var request = new HttpRequestMessage(HttpMethod.Get, Api + path);
        var session = cookie.Value;
        if (session.Length > 0)
            request.Headers.Add("Cookie", session);
        using var response = await client.SendAsync(request, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(json))
            throw new InvalidDataException("接口返回了空响应。");
        var data = JsonSerializer.Deserialize<JsonElement>(json);
        if (data.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("接口未返回 JSON 对象。");
        if (data.TryGetProperty("status_code", out var code) && code.ToString() != "0")
            throw new InvalidDataException("接口返回非成功状态。");
        return data;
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

    private const int MaxCookieBytes = 64 * 1024;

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
}
