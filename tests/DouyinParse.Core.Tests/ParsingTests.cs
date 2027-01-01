using System.Text.Json;
using DouyinParse.Core;
using Xunit;

namespace DouyinParse.Core.Tests;

public sealed class ParsingTests
{
    [Fact]
    public void MixedAlbumsKeepOriginalPositionsAndDistinctQueries()
    {
        var item = JsonSerializer.Deserialize<JsonElement>("""
            {"aweme_type":68,"images":[
                {"url_list":["https://media.example/image?id=1"]},
                {"video":{"play_addr":{"url_list":["https://media.example/clip.mp4"]}},
                 "url_list":["https://media.example/preview.jpg"]},
                {"url_list":["https://media.example/image?id=2"]},
                {"url_list":["https://media.example/image?id=1"]}
            ]}
            """);
        var album = Assert.IsType<AlbumData>(MediaParser.Parse(item)?.ImageData);
        Assert.Collection(album.Items,
            i => Assert.Equal(new AlbumItem("https://media.example/image?id=1", false), i),
            i => Assert.Equal(new AlbumItem("https://media.example/clip.mp4", true), i),
            i => Assert.Equal(new AlbumItem("https://media.example/image?id=2", false), i));
        Assert.Equal(3, MediaParser.ParseMetadata(item)?.ImageCount);
    }

    [Fact]
    public void AuthorMetadataRemainsAvailableWithoutPlayableMedia()
    {
        var item = JsonSerializer.Deserialize<JsonElement>("""
            {"aweme_id":7596624498590326201,"author":{"sec_uid":"Author"}}
            """);
        Assert.Null(MediaParser.Parse(item));
        var meta = Assert.IsType<WorkMeta>(MediaParser.ParseMetadata(item));
        Assert.Equal("7596624498590326201", meta.AwemeId);
        Assert.Equal("Author", meta.AuthorSecUid);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("""{"status_code":1,"aweme_detail":{"images":[{"url":"x"}]}}""")]
    [InlineData("""{"video":{"bit_rate":[null,{"play_addr":{"url_list":[{},false,""]}}]}}""")]
    [InlineData("""{"aweme_type":68,"images":[null,42,{}]}""")]
    public void InvalidMediaDoesNotProduceDownloadCandidates(string json) =>
        Assert.Null(MediaParser.Parse(JsonSerializer.Deserialize<JsonElement>(json)));

    [Theory]
    [InlineData("https://douyin.com.evil.example/video/123")]
    [InlineData("https://www.douyin.com@elsewhere.example/video/123")]
    [InlineData("https://user@www.douyin.com/video/123")]
    [InlineData("https://foo.iesdouyin.com/video/123")]
    [InlineData("https://www.douyin.com:8080/video/123")]
    [InlineData("https://example.com/?url=https://v.douyin.com/video/123")]
    [InlineData("ftp://douyin.com/video/123")]
    public void RejectsUnrelatedAddresses(string text)
    {
        Assert.Null(ShareLinks.ExtractUri(text));
        Assert.Null(ShareLinks.GetVideoId(text));
    }

    [Theory]
    [InlineData("https://www.iesdouyin.com/share/note/123/", "123")]
    [InlineData("复制 https://www.douyin.com/video/45，打开", "45")]
    [InlineData("douyin.com/video/123oops", null)]
    [InlineData("https://www.douyin.com/video/0123", "0123")]
    public void ParsesSupportedPaths(string text, string? id) =>
        Assert.Equal(id, ShareLinks.GetVideoId(text));

    [Fact]
    public void HtmlFallbackPrefersEmbeddedMetadataAndRequiresLongIds()
    {
        Assert.Null(ShareLinks.GetVideoIdFromHtml("""{"itemId":"123"}"""));
        Assert.Equal("7596624498590326201",
            ShareLinks.GetVideoIdFromHtml("""/video/999999999999999 {"aweme_id": "7596624498590326201"}"""));
    }
}
