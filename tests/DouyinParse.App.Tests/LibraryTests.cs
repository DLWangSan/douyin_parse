using System.Text.Json;
using DouyinParse.Core;
using Xunit;

namespace DouyinParse.App.Tests;

public class LibraryTests
{
    [Fact]
    public void KeepsBothBitRatesAndUsesCompactPickerText()
    {
        using var doc = JsonDocument.Parse("""
            {"aweme_detail":{"aweme_id":"42","video":{"bit_rate":[
              {"bit_rate":2100000,"play_addr":{"width":3840,"height":2160,"url_list":["https://example.invalid/lo"]}},
              {"bit_rate":2160000,"play_addr":{"width":3840,"height":2160,"data_size":10485760,"url_list":["https://example.invalid/hi"]}}
            ]}}}
            """);
        var work = Assert.Single(LibraryService.ReadJson(doc.RootElement));
        Assert.Equal(2, work.Options.Count);
        Assert.Equal(2160000L, work.Chosen.BitRate);
        Assert.Equal("2160p", work.Chosen.Ratio);
        Assert.StartsWith("3840×2160", work.Chosen.ToString());
        Assert.DoesNotContain("MiB", work.Chosen.ToString());
        Assert.Contains("10 MiB", work.Summary);
        work.Chosen = work.Options[1];
        Assert.EndsWith("/lo", Assert.Single(work.Chosen.Files).Url);
    }

    [Fact]
    public async Task ResolvesOnlyMissingMediaAndSkipsRepeatedPosts()
    {
        var source = new Pages();
        var service = new LibraryService(source);
        var items = new List<string>();
        await foreach (var item in service.LoadLinkAsync("https://www.douyin.com/user/example", false, 3, default))
            items.Add(item.Id);
        Assert.Equal(["42", "43"], items);
        Assert.Equal(["43"], source.Details);
        Assert.Equal([0L, 20L], source.Cursors);
    }

    private sealed class Pages : IDouyinSource
    {
        public List<string> Details { get; } = [];
        public List<long> Cursors { get; } = [];
        public Task<ShareTarget> ResolveAsync(Uri uri, CancellationToken token) => throw new NotSupportedException();

        public Task<JsonElement> GetDetailAsync(string videoId, CancellationToken token)
        {
            Details.Add(videoId);
            return Task.FromResult(JsonSerializer.SerializeToElement(new
            {
                aweme_id = videoId,
                video = new { play_addr = new { url_list = new[] { "https://example.invalid/second.mp4" } } }
            }));
        }

        public Task<JsonElement> GetPostsAsync(string secUid, long cursor, int count, CancellationToken token)
        {
            Cursors.Add(cursor);
            return Task.FromResult(JsonSerializer.Deserialize<JsonElement>(cursor == 0 ? """
                {"aweme_list":[{"aweme_id":"42","video":{"play_addr":{"url_list":["https://example.invalid/first.mp4"]}}}],
                "has_more":1,"max_cursor":20}
                """ : """
                {"aweme_list":[{"aweme_id":"42"},{"aweme_id":"43"}],"has_more":0}
                """));
        }
    }
}
