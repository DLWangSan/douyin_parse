using System.Text.Json;
using Xunit;

namespace DouyinParse.Core.Tests;

public sealed class BitRateTests
{
    [Fact]
    public void HigherRateCanExistOutsideTheLegacyList()
    {
        var data = JsonSerializer.Deserialize<JsonElement>("""
            {"aweme_detail":{"aweme_id":"123","video":{
              "duration":100000,
              "bit_rate":[{"bit_rate":2100000,"gear_name":"avc_1080p",
                "play_addr":{"url_list":["https://media.example/low"]}}],
              "play_addr":{"data_size":50000000,"url_list":["https://media.example/main"]},
              "play_addr_h264":{"data_size":147537500,"width":1920,"height":1080,
                "url_list":["https://media.example/high","https://media.example/mirror"]},
              "play_addr_265":{"bit_rate":5400000,"url_list":["https://media.example/265"]}
            }}}
            """);
        Assert.Equal("https://media.example/low", MediaParser.Parse(data)?.NwmUrl);
        var result = Assert.IsType<VideoSelection>(MediaParser.SelectHighestBitRate(data));
        Assert.Equal("https://media.example/high", result.BestUrl);
        Assert.Equal(new long?[] { 11803000, 5400000, 4000000, 2100000 },
            result.Variants.Select(v => v.RankingBitRate));
        var high = result.Variants[0];
        Assert.Null(high.DeclaredBitRate);
        Assert.Equal(11803000, high.EstimatedBitRate);
        Assert.Equal("play_addr_h264", high.Source);
        Assert.Equal(1920, high.Width);
        Assert.Equal(1080, high.Height);
        Assert.Equal(2, high.Urls.Count);
    }

    [Fact]
    public void SameResolutionAndRepeatedUrlUseHighestDeclaredRate()
    {
        var result = Select("""
            {"video":{"duration":10000,"bit_rate":[
              {"bit_rate":2000000,"gear_name":"1080p","play_addr":{"url_list":["https://m.example/a","https://m.example/b"]}},
              {"bit_rate":"8000000","gear_name":"1080p","play_addr":{"data_size":12000000,"url_list":["https://m.example/b"]}}
            ]}}
            """);
        Assert.Equal("https://m.example/b", result.BestUrl);
        Assert.Equal(8000000, result.Variants[0].RankingBitRate);
        Assert.Equal(9600000, result.Variants[0].EstimatedBitRate);
        Assert.Equal("https://m.example/a", Assert.Single(result.Variants[1].Urls));
    }

    [Fact]
    public void DuplicateEstimateDoesNotOverrideTheReportedRateForTheSameUrl()
    {
        var result = Select("""
            {"video":{"duration":10000,
              "play_addr":{"data_size":12000000,"url_list":["https://m.example/a"]},
              "bit_rate":[
                {"bit_rate":8000000,"play_addr":{"url_list":["https://m.example/a"]}},
                {"bit_rate":9000000,"play_addr":{"url_list":["https://m.example/b"]}}
              ]}}
            """);
        Assert.Equal("https://m.example/b", result.BestUrl);
        Assert.Equal(2, result.Variants.Count);
        Assert.Equal(8000000, result.Variants[1].DeclaredBitRate);
    }

    [Fact]
    public void FileSizeAboveTwoGigabytesDoesNotOverflow()
    {
        var result = Select("""
            {"video":{"duration":1800000,"play_addr_h265":{"data_size":"2700000000","url_list":["https://m.example/video"]}}}
            """);
        Assert.Equal(12000000, result.Variants[0].EstimatedBitRate);
    }

    [Theory]
    [InlineData(0, 100000)]
    [InlineData(1, long.MaxValue)]
    [InlineData(10000, -1)]
    public void InvalidMetadataDoesNotInventABitrate(long duration, long size)
    {
        var result = Select($$$"""
            {"video":{"duration":{{{duration}}},"play_addr":{"data_size":{{{size}}},"url_list":["https://m.example/video?br=90000"]} }}
            """);
        Assert.Null(result.BestUrl);
        Assert.Null(Assert.Single(result.Variants).RankingBitRate);
    }

    [Theory]
    [InlineData("""{"video":{"play_addr":{"uri":"only-an-id"}}}""")]
    [InlineData("""{"video":{"play_addr":{"url_list":["file:///invalid",""]}}}""")]
    [InlineData("""{"aweme_type":68,"video":{"play_addr":{"url_list":["https://m.example/preview"]}}}""")]
    public void AnalysisOnlyUsesSuppliedVideoPlaybackUrls(string json) =>
        Assert.Null(MediaParser.SelectHighestBitRate(JsonSerializer.Deserialize<JsonElement>(json)));

    private static VideoSelection Select(string json) =>
        Assert.IsType<VideoSelection>(MediaParser.SelectHighestBitRate(JsonSerializer.Deserialize<JsonElement>(json)));
}
