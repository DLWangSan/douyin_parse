using DouyinParse.Infrastructure;
using Xunit;

namespace DouyinParse.Core.Tests;

public sealed class SessionTests
{
    [Fact]
    public void BuildsCookieHeaderFromCapturedBrowserCookies()
    {
        var cookies = new List<KeyValuePair<string, string>>
        {
            new("sessionid", "session-value"),
            new("", "ignored"),
            new("UIFID", "uifid-value"),
            new("s_v_web_id", "verify_fp")
        };

        var header = DouyinSession.BuildCookie(cookies);
        Assert.Equal("sessionid=session-value; UIFID=uifid-value; s_v_web_id=verify_fp", header);
        Assert.True(DouyinSession.IsLoggedIn(cookies));
        Assert.True(DouyinSession.HasGatewayFields(header));
    }

    [Theory]
    [InlineData("")]
    [InlineData("UIFID=value; s_v_web_id=fp")]
    [InlineData("sessionid=")]
    public void LoginRequiresNonEmptySessionid(string header)
    {
        var cookies = header.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Split('=', 2))
            .Select(pair => new KeyValuePair<string, string>(pair[0], pair.Length > 1 ? pair[1] : ""));
        Assert.False(DouyinSession.IsLoggedIn(cookies));
    }

    [Theory]
    [InlineData("UIFID=value", true)]
    [InlineData("UIFID_TEMP=value", true)]
    [InlineData("s_v_web_id=fp", true)]
    [InlineData("sessionid=value; theme=dark", false)]
    public void DetectsGatewayFieldsInCookieHeader(string header, bool expected) =>
        Assert.Equal(expected, DouyinSession.HasGatewayFields(header));

    [Fact]
    public void RejectsMultilineCookieValues()
    {
        var cookies = new List<KeyValuePair<string, string>>
        {
            new("sessionid", "value\r\nX-Test: injected")
        };
        Assert.Throws<InvalidDataException>(() => DouyinSession.BuildCookie(cookies));
    }

    [Theory]
    [InlineData("douyin.com", true)]
    [InlineData(".douyin.com", true)]
    [InlineData("www.douyin.com", true)]
    [InlineData("passport.douyin.com", false)]
    [InlineData("evil-douyin.com", false)]
    [InlineData("douyin.com.evil.example", false)]
    [InlineData("", false)]
    public void KeepsOnlyCookiesApplicableToTheApiHost(string domain, bool expected) =>
        Assert.Equal(expected, DouyinSession.IsDouyinDomain(domain));

    [Fact]
    public void SavesCookieFileAndNormalizesInput()
    {
        var directory = Path.Combine(Path.GetTempPath(), "douyin-session-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "douyin_cookie.txt");
        try
        {
            DouyinSession.Save(path, "\uFEFF  sessionid=abc; UIFID=u  \r\n");
            Assert.Equal("sessionid=abc; UIFID=u", File.ReadAllText(path));
            Assert.Equal("sessionid=abc; UIFID=u", DouyinWebSource.LoadCookie(null, path));
            Assert.Equal([path], Directory.GetFiles(directory));

            DouyinSession.Save(path, "sessionid=next");
            Assert.Equal("sessionid=next", File.ReadAllText(path));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }
}
