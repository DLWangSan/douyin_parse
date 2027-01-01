using System.Net;
using System.Text;
using System.Text.Json;
using DouyinParse.Infrastructure;
using Xunit;

namespace DouyinParse.Core.Tests;

public sealed class TransportTests
{
    private const string SampleCookie = "display_name=offline_user; theme=dark";
    private const string Detail = """
        {"status_code":0,"aweme_detail":{
          "aweme_id":"123","author":{"sec_uid":"Author"},
          "video":{"play_addr":{"url_list":["https://media.example/video.mp4"]}}
        }}
        """;

    [Fact]
    public async Task ShareTextFollowsRedirectOnlyUntilAnIdIsAvailable()
    {
        var handler = new ReplayHandler(
            Redirect("https://www.iesdouyin.com/share/video/123/"), Json(Detail));
        using var web = new DouyinWebSource(handler);
        var url = await new DouyinParser(web).ParseToNwmUrlAsync("点开 v.douyin.com/abc/复制此链接");
        Assert.Equal("https://media.example/video.mp4", url);
        Assert.Equal(["https://v.douyin.com/abc/",
            "https://www.douyin.com/aweme/v1/web/aweme/detail/?aweme_id=123"], handler.Requests);
    }

    [Fact]
    public async Task HtmlFallbackAndRelativeRedirect()
    {
        using var web = new DouyinWebSource(new ReplayHandler(
            Redirect("/next/"), Json("""<a href="/note/7596624498590326201">test</a>""")));
        var target = await new DouyinParser(web).ResolveAsync("http://v.douyin.com/abc");
        Assert.Equal("7596624498590326201", target.VideoId);
    }

    [Fact]
    public async Task RedirectCannotLeaveTrustedDomains()
    {
        var handler = new ReplayHandler(Redirect("https://unrelated.example/video/123"));
        using var web = new DouyinWebSource(handler);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            new DouyinParser(web).ResolveAsync("https://v.douyin.com/test/"));
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task NoteResolvesAuthorAndPaginatesWithoutDuplicatesOrCursorLoops()
    {
        var handler = new ReplayHandler(Json(Detail),
            Json("""{"aweme_list":[{"aweme_id":"123"},null,{"aweme_id":456}],"has_more":1,"max_cursor":"99"}"""),
            Json("""{"aweme_list":[{"aweme_id":"456"},{"aweme_id":"789"}],"has_more":true,"max_cursor":99}"""));
        using var web = new DouyinWebSource(handler);
        var urls = await new DouyinParser(web).GetUserAwemeUrlsAsync("/note/123", count: 5).ToListAsync();
        Assert.Equal(["https://www.douyin.com/video/123", "https://www.douyin.com/video/456",
            "https://www.douyin.com/video/789"], urls);
        Assert.Equal(3, handler.Requests.Count);
        Assert.EndsWith("post/?sec_user_id=Author&max_cursor=0&count=5", handler.Requests[1]);
        Assert.EndsWith("post/?sec_user_id=Author&max_cursor=99&count=5", handler.Requests[2]);
    }

    [Fact]
    public async Task ShortProfileGoesDirectlyToFirstPageAndHonorsPageLimit()
    {
        var handler = new ReplayHandler(Redirect("https://www.douyin.com/user/Author"),
            Json("""{"aweme_list":[{"aweme_id":"123"}],"has_more":1,"max_cursor":99}"""));
        using var web = new DouyinWebSource(handler);
        var urls = await new DouyinParser(web).GetUserAwemeUrlsAsync("v.douyin.com/short/", 1).ToListAsync();
        Assert.Single(urls);
        Assert.Equal(2, handler.Requests.Count);
        Assert.EndsWith("post/?sec_user_id=Author&max_cursor=0&count=20", handler.Requests[1]);
    }

    [Fact]
    public async Task AccessDeniedIsNotAnEmptyWorkList()
    {
        using var web = new DouyinWebSource(new ReplayHandler(new HttpResponseMessage(HttpStatusCode.Forbidden)));
        var ex = await Assert.ThrowsAsync<HttpRequestException>(() =>
            new DouyinParser(web).GetUserAwemeUrlsAsync("user/test").ToListAsync().AsTask());
        Assert.Equal(HttpStatusCode.Forbidden, ex.StatusCode);
    }

    [Fact]
    public void EnvironmentOverridesLocalFileAndMissingFileAllowsGuestAccess()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "  theme=light\r\n", new UTF8Encoding(true));
            Assert.Equal("theme=light", DouyinWebSource.LoadCookie("  ", path));
            Assert.Equal(SampleCookie, DouyinWebSource.LoadCookie("\uFEFF " + SampleCookie, path));
        }
        finally { File.Delete(path); }
        Assert.Empty(DouyinWebSource.LoadCookie(null, path));
    }

    [Fact]
    public async Task MalformedCookieDoesNotLeakOrAffectShareResolution()
    {
        var handler = new ReplayHandler(Redirect("https://www.douyin.com/video/123"));
        using var web = new DouyinWebSource(handler, SampleCookie + "\r\nX-Test: value");
        var target = await web.ResolveAsync(new Uri("https://v.douyin.com/share/"), default);
        Assert.Equal("123", target.VideoId);
        var error = await Assert.ThrowsAsync<InvalidDataException>(() => web.GetDetailAsync("123", default));
        Assert.DoesNotContain("offline_user", error.ToString());
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task CookieIsSentOnlyToHttpsDetailAndPostsNotShareRedirects()
    {
        var handler = new ReplayHandler(
            Redirect("https://www.douyin.com/share/landing/"),
            Redirect("https://www.iesdouyin.com/share/"),
            Redirect("https://www.iesdouyin.com/share/video/123/"),
            Json(Detail), Json("""{"aweme_list":[{"aweme_id":"123"}],"has_more":0}"""))
        {
            ExpectedCookies = [null, null, null, SampleCookie, SampleCookie]
        };
        using var web = new DouyinWebSource(handler, SampleCookie);
        var urls = await new DouyinParser(web).GetUserAwemeUrlsAsync("http://v.douyin.com/abc/").ToListAsync();

        Assert.Single(urls);
        Assert.Equal([
            "https://v.douyin.com/abc/",
            "https://www.douyin.com/share/landing/",
            "https://www.iesdouyin.com/share/",
            "https://www.douyin.com/aweme/v1/web/aweme/detail/?aweme_id=123",
            "https://www.douyin.com/aweme/v1/web/aweme/post/?sec_user_id=Author&max_cursor=0&count=20"
        ], handler.Requests);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task EmptySessionOmitsCookieHeaderOnBothApis(string? cookie)
    {
        var handler = new ReplayHandler(Json(Detail), Json("""{"aweme_list":[]}"""));
        using var web = new DouyinWebSource(handler, cookie);
        await web.GetDetailAsync("123", CancellationToken.None);
        await web.GetPostsAsync("Author", 0, 20, CancellationToken.None);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.Found)]
    public async Task SessionRequestNeverRetriesDenialOrFollowsExternalRedirect(HttpStatusCode status)
    {
        var reply = status == HttpStatusCode.Found
            ? Redirect("https://unrelated.example/landing/") : new HttpResponseMessage(status);
        var handler = new ReplayHandler(reply) { ExpectedCookies = [SampleCookie] };
        using var web = new DouyinWebSource(handler, SampleCookie);

        var error = await Assert.ThrowsAsync<HttpRequestException>(() =>
            web.GetDetailAsync("123", CancellationToken.None));

        Assert.Equal(status, error.StatusCode);
        Assert.Equal("https://www.douyin.com/aweme/v1/web/aweme/detail/?aweme_id=123",
            Assert.Single(handler.Requests));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  \t\r\n")]
    [InlineData("""{"status_code":1}""")]
    [InlineData("""{"aweme_list":[],"has_more":1}""")]
    [InlineData("""{"aweme_list":null}""")]
    public async Task BadListResponseDoesNotMasqueradeAsSuccess(string response)
    {
        using var web = new DouyinWebSource(new ReplayHandler(Json(response)));
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            new DouyinParser(web).GetUserAwemeUrlsAsync("user/test").ToListAsync().AsTask());
    }

    [Fact]
    public async Task CancellationStopsBeforeAnotherRequest()
    {
        using var stop = new CancellationTokenSource();
        var handler = new ReplayHandler(Json("""{"aweme_list":[{"aweme_id":"1"}],"has_more":1,"max_cursor":12}"""));
        using var web = new DouyinWebSource(handler);
        var urls = new DouyinParser(web).GetUserAwemeUrlsAsync("user/test");
        await using var stream = urls.GetAsyncEnumerator(stop.Token);
        Assert.True(await stream.MoveNextAsync());
        stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => stream.MoveNextAsync().AsTask());
        Assert.Single(handler.Requests);
    }

    private static HttpResponseMessage Json(string text) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(text, Encoding.UTF8, "application/json")
    };

    private static HttpResponseMessage Redirect(string url) => new(HttpStatusCode.Found)
    {
        Headers = { Location = new Uri(url, UriKind.RelativeOrAbsolute) }
    };

    private sealed class ReplayHandler(params HttpResponseMessage[] replies) : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];
        public IReadOnlyList<string?>? ExpectedCookies { get; init; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Assert.Equal(HttpMethod.Get, request.Method);
            Requests.Add(request.RequestUri!.AbsoluteUri);
            Assert.True(Requests.Count <= replies.Length, "Unexpected HTTP request.");
            if (ExpectedCookies?[Requests.Count - 1] is { } expected)
                Assert.Equal(expected, Assert.Single(request.Headers.GetValues("Cookie")));
            else
                Assert.False(request.Headers.Contains("Cookie"));
            return Task.FromResult(replies[Requests.Count - 1]);
        }
    }
}
