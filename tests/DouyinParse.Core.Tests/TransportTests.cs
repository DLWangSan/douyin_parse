using System.Net;
using System.Text;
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
    private const string DetailUrl = "https://www.douyin.com/aweme/v1/web/aweme/detail/";
    private const string PostUrl = "https://www.douyin.com/aweme/v1/web/aweme/post/";

    [Fact]
    public async Task ShareTextFollowsRedirectOnlyUntilAnIdIsAvailable()
    {
        var handler = new ReplayHandler(
            Redirect("https://www.iesdouyin.com/share/video/123/"), Json(Detail));
        using var web = new DouyinWebSource(handler);
        var url = await new DouyinParser(web).ParseToNwmUrlAsync("点开 v.douyin.com/abc/复制此链接");
        Assert.Equal("https://media.example/video.mp4", url);
        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal("https://v.douyin.com/abc/", handler.Requests[0]);
        Assert.StartsWith(DetailUrl + "?device_platform=webapp&aid=6383&channel=channel_pc_web", handler.Requests[1]);
        Assert.Contains("&aweme_id=123&", handler.Requests[1]);
        Assert.NotEqual("", QueryValue(handler.Requests[1], "a_bogus"));
        Assert.Equal("https://www.douyin.com/video/123", handler.Headers[1]["Referer"]);
        Assert.Equal("https://www.douyin.com", handler.Headers[1]["Origin"]);
        Assert.Equal("1", handler.Headers[1]["x-tt-argus"]);
        Assert.StartsWith("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36", handler.Headers[1]["User-Agent"]);
        Assert.False(handler.Headers[1].ContainsKey("Cookie"));
        Assert.False(handler.Headers[1].ContainsKey("uifid"));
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
        Assert.StartsWith(DetailUrl + "?", handler.Requests[0]);
        Assert.StartsWith(PostUrl + "?", handler.Requests[1]);
        Assert.Contains("&sec_user_id=Author&max_cursor=0&count=5&locate_query=false", handler.Requests[1]);
        Assert.Contains("&sec_user_id=Author&max_cursor=99&count=5&locate_query=false", handler.Requests[2]);
        Assert.NotEqual("", QueryValue(handler.Requests[1], "a_bogus"));
        Assert.NotEqual("", QueryValue(handler.Requests[2], "a_bogus"));
        Assert.Equal("https://www.douyin.com/", handler.Headers[1]["Referer"]);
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
        Assert.Contains("&sec_user_id=Author&max_cursor=0&count=20&locate_query=false", handler.Requests[1]);
    }

    [Fact]
    public async Task CookieContextIsInjectedIntoParametersAndHeaders()
    {
        var handler = new ReplayHandler(Json(Detail))
        {
            ExpectedCookies = ["UIFID=uifid-test-123; s_v_web_id=verify_test_fp; sessionid=s"]
        };
        using var web = new DouyinWebSource(handler,
            "UIFID=uifid-test-123; s_v_web_id=verify_test_fp; sessionid=s");
        await new DouyinParser(web).ParseVideoAsync("https://www.douyin.com/video/123");

        var request = handler.Requests.Single();
        Assert.StartsWith(DetailUrl + "?device_platform=webapp&aid=6383&channel=channel_pc_web", request);
        Assert.Contains("&aweme_id=123&uifid=uifid-test-123&verifyFp=verify_test_fp&fp=verify_test_fp&a_bogus=", request);
        // a_bogus must be encoded exactly once.
        Assert.DoesNotContain("%25", request);
        var aBogus = QueryValue(request, "a_bogus");
        Assert.False(string.IsNullOrEmpty(aBogus));
        Assert.DoesNotContain("%", aBogus);
        Assert.Equal("UIFID=uifid-test-123; s_v_web_id=verify_test_fp; sessionid=s", handler.Headers[0]["Cookie"]);
        Assert.Equal("uifid-test-123", handler.Headers[0]["uifid"]);
        Assert.Equal("1", handler.Headers[0]["x-tt-argus"]);
    }

    [Fact]
    public async Task CookieUsesUifidTempAndEncodesValues()
    {
        var handler = new ReplayHandler(Json("""{"aweme_list":[{"aweme_id":"123"}],"has_more":false}"""))
        {
            ExpectedCookies = ["UIFID=; UIFID_TEMP=a b+c; s_v_web_id=fp"]
        };
        using var web = new DouyinWebSource(handler, "UIFID=; UIFID_TEMP=a b+c; s_v_web_id=fp");
        await new DouyinParser(web).GetUserAwemeUrlsAsync("user/Author", 1).ToListAsync().AsTask();
        Assert.Contains("&locate_query=false", handler.Requests[0]);
        var aBogus = QueryValue(handler.Requests[0], "a_bogus")!;
        Assert.EndsWith(
            "&whale_cut_token=&cut_version=1&publish_video_strategy_type=2&uifid=a+b%2Bc&verifyFp=fp&fp=fp&a_bogus=" +
            Uri.EscapeDataString(aBogus),
            handler.Requests[0]);
        Assert.Equal("a b+c", handler.Headers[0]["uifid"]);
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
        Assert.Equal(5, handler.Requests.Count);
        Assert.Equal([
            "https://v.douyin.com/abc/",
            "https://www.douyin.com/share/landing/",
            "https://www.iesdouyin.com/share/"
        ], handler.Requests.Take(3));
        Assert.StartsWith(DetailUrl + "?", handler.Requests[3]);
        Assert.Contains("&aweme_id=123&", handler.Requests[3]);
        Assert.NotEqual("", QueryValue(handler.Requests[3], "a_bogus"));
        Assert.StartsWith(PostUrl + "?", handler.Requests[4]);
        Assert.Contains("&sec_user_id=Author&max_cursor=0&count=20", handler.Requests[4]);
        Assert.NotEqual("", QueryValue(handler.Requests[4], "a_bogus"));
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

    [Fact]
    public async Task AccessDeniedIsNotAnEmptyWorkList()
    {
        using var web = new DouyinWebSource(new ReplayHandler(
            new HttpResponseMessage(HttpStatusCode.Forbidden), new HttpResponseMessage(HttpStatusCode.Forbidden)));
        var ex = await Assert.ThrowsAsync<HttpRequestException>(() =>
            new DouyinParser(web).GetUserAwemeUrlsAsync("user/test").ToListAsync().AsTask());
        Assert.Equal(HttpStatusCode.Forbidden, ex.StatusCode);
    }

    [Fact]
    public async Task FallsBackToXBogusWhenABogusFails()
    {
        var handler = new ReplayHandler(
            new HttpResponseMessage(HttpStatusCode.Forbidden), Json(Detail));
        using var web = new DouyinWebSource(handler);
        var url = await new DouyinParser(web).ParseToNwmUrlAsync("https://www.douyin.com/video/123");
        Assert.Equal("https://media.example/video.mp4", url);
        Assert.Equal(2, handler.Requests.Count);
        Assert.NotEqual("", QueryValue(handler.Requests[0], "a_bogus"));
        Assert.Null(QueryValue(handler.Requests[0], "X-Bogus"));
        Assert.Null(QueryValue(handler.Requests[1], "a_bogus"));
        Assert.NotEqual("", QueryValue(handler.Requests[1], "X-Bogus"));
        Assert.StartsWith(DetailUrl + "?device_platform=webapp&aid=6383", handler.Requests[1]);
        Assert.Contains("&aweme_id=123&X-Bogus=", handler.Requests[1]);
        Assert.Equal("https://www.douyin.com/video/123", handler.Headers[1]["Referer"]);
    }

    [Fact]
    public async Task UifidNotFoundStopsWithoutXBogusAndRetriesNoteReferer()
    {
        var handler = new ReplayHandler(
            new HttpResponseMessage(HttpStatusCode.Forbidden)
            {
                Content = new StringContent("""{"status_code":403,"status_msg":"ArgusSecurityPlugin Uifid Not Found"}""")
            },
            new HttpResponseMessage(HttpStatusCode.Forbidden)
            {
                Content = new StringContent("""{"status_code":403,"status_msg":"ArgusSecurityPlugin Uifid Not Found"}""")
            });
        using var web = new DouyinWebSource(handler);
        var ex = await Assert.ThrowsAsync<HttpRequestException>(() =>
            new DouyinParser(web).ParseVideoAsync("https://www.douyin.com/video/123"));
        Assert.Equal(HttpStatusCode.Forbidden, ex.StatusCode);
        Assert.Equal(2, handler.Requests.Count);
        Assert.All(handler.Requests, url =>
        {
            Assert.NotEqual("", QueryValue(url, "a_bogus"));
            Assert.Null(QueryValue(url, "X-Bogus"));
        });
        Assert.Equal("https://www.douyin.com/video/123", handler.Headers[0]["Referer"]);
        Assert.Equal("https://www.douyin.com/note/123", handler.Headers[1]["Referer"]);
    }

    [Fact]
    public async Task SessionRequestNeverFollowsExternalRedirect()
    {
        var handler = new ReplayHandler(Redirect("https://unrelated.example/landing/"))
        {
            ExpectedCookies = [SampleCookie]
        };
        using var web = new DouyinWebSource(handler, SampleCookie);

        var error = await Assert.ThrowsAsync<HttpRequestException>(() =>
            web.GetDetailAsync("123", CancellationToken.None));

        Assert.Equal(HttpStatusCode.Found, error.StatusCode);
        var request = Assert.Single(handler.Requests);
        Assert.StartsWith(DetailUrl + "?device_platform=webapp", request);
        Assert.Contains("&aweme_id=123&", request);
        Assert.NotEqual("", QueryValue(request, "a_bogus"));
    }

    [Fact]
    public async Task ForbiddenDetailTriesOtherSignatureAndNoteReferer()
    {
        var handler = new ReplayHandler(
            new HttpResponseMessage(HttpStatusCode.Forbidden),
            new HttpResponseMessage(HttpStatusCode.Forbidden),
            new HttpResponseMessage(HttpStatusCode.Forbidden),
            new HttpResponseMessage(HttpStatusCode.Forbidden))
        {
            ExpectedCookies = [SampleCookie, SampleCookie, SampleCookie, SampleCookie]
        };
        using var web = new DouyinWebSource(handler, SampleCookie);

        var error = await Assert.ThrowsAsync<HttpRequestException>(() =>
            web.GetDetailAsync("123", CancellationToken.None));

        Assert.Equal(HttpStatusCode.Forbidden, error.StatusCode);
        Assert.Equal(4, handler.Requests.Count);
        Assert.All(handler.Requests, request => Assert.StartsWith(DetailUrl + "?", request));
        Assert.NotEqual("", QueryValue(handler.Requests[0], "a_bogus"));
        Assert.NotEqual("", QueryValue(handler.Requests[1], "X-Bogus"));
        Assert.NotEqual("", QueryValue(handler.Requests[2], "a_bogus"));
        Assert.NotEqual("", QueryValue(handler.Requests[3], "X-Bogus"));
        Assert.Equal("https://www.douyin.com/video/123", handler.Headers[0]["Referer"]);
        Assert.Equal("https://www.douyin.com/video/123", handler.Headers[1]["Referer"]);
        Assert.Equal("https://www.douyin.com/note/123", handler.Headers[2]["Referer"]);
        Assert.Equal("https://www.douyin.com/note/123", handler.Headers[3]["Referer"]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  \t\r\n")]
    [InlineData("""{"status_code":1}""")]
    [InlineData("""{"aweme_list":[],"has_more":1}""")]
    [InlineData("""{"aweme_list":null}""")]
    public async Task BadListResponseDoesNotMasqueradeAsSuccess(string response)
    {
        using var web = new DouyinWebSource(new ReplayHandler(Json(response), Json(response)));
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            new DouyinParser(web).GetUserAwemeUrlsAsync("user/test").ToListAsync().AsTask());
    }

    [Fact]
    public async Task UpdateCookieAppliesToSubsequentRequestsWithoutRestart()
    {
        var handler = new ReplayHandler(Json(Detail), Json(Detail), Json(Detail))
        {
            ExpectedCookies = [null, "sessionid=abc; UIFID=u-new; s_v_web_id=fp-new", null]
        };
        using var web = new DouyinWebSource(handler);

        await web.GetDetailAsync("123", default);
        Assert.False(handler.Headers[0].ContainsKey("uifid"));
        Assert.DoesNotContain("uifid=", handler.Requests[0]);

        web.UpdateCookie("sessionid=abc; UIFID=u-new; s_v_web_id=fp-new");
        await web.GetDetailAsync("123", default);
        Assert.Equal("u-new", handler.Headers[1]["uifid"]);
        Assert.Contains("&aweme_id=123&uifid=u-new&verifyFp=fp-new&fp=fp-new&a_bogus=", handler.Requests[1]);

        web.UpdateCookie("");
        await web.GetDetailAsync("123", default);
        Assert.False(handler.Headers[2].ContainsKey("uifid"));
        Assert.DoesNotContain("uifid=", handler.Requests[2]);
    }

    [Fact]
    public void UpdateCookieRejectsInvalidCookie()
    {
        using var web = new DouyinWebSource(new ReplayHandler());
        Assert.Throws<InvalidDataException>(() => web.UpdateCookie("sessionid=abc\r\nX-Test: value"));
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, null, true)]
    [InlineData(HttpStatusCode.Forbidden, SampleCookie, true)]
    [InlineData(HttpStatusCode.Unauthorized, "sessionid=offline", false)]
    [InlineData(HttpStatusCode.Forbidden, "sessionid=offline", false)]
    [InlineData(HttpStatusCode.NotFound, null, false)]
    [InlineData(HttpStatusCode.InternalServerError, null, false)]
    public async Task LoginHintPreservesHttpErrorAndRequiresMissingSession(
        HttpStatusCode status, string? cookie, bool expected)
    {
        var handler = new ReplayHandler(new HttpResponseMessage(status), new HttpResponseMessage(status))
        {
            ExpectedCookies = [cookie, cookie]
        };
        using var web = new DouyinWebSource(handler, cookie);
        var error = await Assert.ThrowsAsync<HttpRequestException>(() => web.GetPostsAsync("Author", 0, 20, default));
        Assert.Equal(status, error.StatusCode);
        Assert.Equal(expected, DouyinSession.IsLoginMissing(error));
    }

    [Fact]
    public async Task BlankResponseHintReflectsSessionAtRequestTimeAndAllowsAnonymousSuccess()
    {
        const string loggedIn = "sessionid=offline";
        var handler = new ReplayHandler(Json(""), Json(" \t"), Json(""), Json(" \t"), Json(Detail))
        {
            ExpectedCookies = [null, null, loggedIn, loggedIn, null]
        };
        using var web = new DouyinWebSource(handler);
        var guestError = await Assert.ThrowsAsync<InvalidDataException>(() => web.GetPostsAsync("Author", 0, 20, default));
        web.UpdateCookie(loggedIn);
        var sessionError = await Assert.ThrowsAsync<InvalidDataException>(() => web.GetPostsAsync("Author", 0, 20, default));
        web.UpdateCookie("");

        Assert.True(DouyinSession.IsLoginMissing(guestError));
        Assert.False(DouyinSession.IsLoginMissing(sessionError));
        var detail = await web.GetDetailAsync("123", default);
        Assert.Equal("123", detail.GetProperty("aweme_detail").GetProperty("aweme_id").GetString());
    }

    [Fact]
    public async Task NonblankApiErrorDoesNotSuggestLogin()
    {
        const string failure = """{"status_code":1}""";
        using var web = new DouyinWebSource(new ReplayHandler(Json(failure), Json(failure)));
        var error = await Assert.ThrowsAsync<InvalidDataException>(() => web.GetPostsAsync("Author", 0, 20, default));
        Assert.False(DouyinSession.IsLoginMissing(error));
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

    private static string? QueryValue(string url, string key)
    {
        var query = new Uri(url).Query.TrimStart('?');
        foreach (var part in query.Split('&'))
        {
            var separator = part.IndexOf('=');
            if (separator < 0 || part[..separator] != key)
                continue;
            return Uri.UnescapeDataString(part[(separator + 1)..].Replace('+', ' '));
        }
        return null;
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
        public List<Dictionary<string, string>> Headers { get; } = [];
        public IReadOnlyList<string?>? ExpectedCookies { get; init; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Assert.Equal(HttpMethod.Get, request.Method);
            Requests.Add(request.RequestUri!.AbsoluteUri);
            Headers.Add(request.Headers.ToDictionary(
                header => header.Key, header => string.Join(" ", header.Value), StringComparer.OrdinalIgnoreCase));
            Assert.True(Requests.Count <= replies.Length, "Unexpected HTTP request.");
            if (ExpectedCookies?[Requests.Count - 1] is { } expected)
                Assert.Equal(expected, Assert.Single(request.Headers.GetValues("Cookie")));
            else
                Assert.False(request.Headers.Contains("Cookie"));
            return Task.FromResult(replies[Requests.Count - 1]);
        }
    }
}
