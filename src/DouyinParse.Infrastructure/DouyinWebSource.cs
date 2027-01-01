using System.Net;
using System.Text.Json;
using DouyinParse.Core;

namespace DouyinParse.Infrastructure;

/// <summary>Ordinary HTTPS requests only. Does not import any browser or v2 login state.</summary>
public sealed class DouyinWebSource : IDouyinSource, IDisposable
{
    private const string Api = "https://www.douyin.com/aweme/v1/web/aweme/";
    private const int MaxRedirects = 5;
    private readonly HttpClient client;

    public DouyinWebSource() : this(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        AutomaticDecompression = DecompressionMethods.All
    }) { }

    internal DouyinWebSource(HttpMessageHandler handler)
    {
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
            using var response = await client.GetAsync(uri, cancellationToken);
            if (response.StatusCode is HttpStatusCode.Moved or HttpStatusCode.Found or HttpStatusCode.SeeOther
                or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect)
            {
                if (response.Headers.Location is not { } location || !Uri.TryCreate(uri, location, out var next))
                    throw new InvalidDataException("分享链接跳转缺少有效地址。");
                uri = next;
                continue;
            }

            response.EnsureSuccessStatusCode();
            var html = await response.Content.ReadAsStringAsync(cancellationToken);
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
        using var response = await client.GetAsync(Api + path, ct);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsByteArrayAsync(ct);
        if (json.Length == 0)
            throw new InvalidDataException("接口返回了空响应。");
        var data = JsonSerializer.Deserialize<JsonElement>(json);
        if (data.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("接口未返回 JSON 对象。");
        if (data.TryGetProperty("status_code", out var code) && code.ToString() != "0")
            throw new InvalidDataException("接口返回非成功状态。");
        return data;
    }

    public void Dispose() => client.Dispose();
}
