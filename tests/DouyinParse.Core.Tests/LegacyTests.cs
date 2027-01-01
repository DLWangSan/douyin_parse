using System.Text.Json;
using System.Text.Json.Nodes;
using DouyinParse.Core;
using Xunit;

namespace DouyinParse.Core.Tests;

public sealed class LegacyTests
{
    // Captured from v2.0.6 using synthetic responses with HTTP disabled.
    private static readonly JsonElement Baseline = JsonSerializer.Deserialize<JsonElement>(
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "legacy.json")));

    private static readonly JsonSerializerOptions LegacyNames = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    public static TheoryData<string> Works
    {
        get
        {
            var rows = new TheoryData<string>();
            foreach (var work in Baseline.GetProperty("works").EnumerateArray())
                rows.Add(work.GetProperty("name").GetString()!);
            return rows;
        }
    }

    [Theory]
    [MemberData(nameof(Works))]
    public void ParseMatchesLegacyOutput(string name)
    {
        var sample = Baseline.GetProperty("works").EnumerateArray()
            .Single(w => w.GetProperty("name").GetString() == name);
        var input = sample.GetProperty("input");
        var expected = JsonNode.Parse(sample.GetProperty("expected").GetRawText());
        var work = MediaParser.Parse(input);
        var actual = JsonSerializer.SerializeToNode(work, LegacyNames);
        actual?["image_data"]?.AsObject().Remove("items"); // Per-item media type was added in v3.

        if (name == "static-images")
            CheckAlbumOrder(input, expected!, Assert.IsType<AlbumData>(work?.ImageData));

        Assert.True(JsonNode.DeepEquals(expected, actual),
            $"{name}\nExpected: {expected}\nActual: {actual}");
    }

    private static void CheckAlbumOrder(JsonElement input, JsonNode expected, AlbumData album)
    {
        // v2 used an unordered set. Keep its exact membership but require the original order in v3.
        var ordered = input.GetProperty("aweme_detail").GetProperty("images").EnumerateArray()
            .Select(image => image.TryGetProperty("url_list", out var urls)
                ? urls[0].GetString()! : image.GetProperty("origin_url").GetString()!)
            .Distinct(StringComparer.Ordinal).ToArray();
        Assert.Equal(ordered, album.ImageUrls);
        Assert.Equal(ordered[0], album.PreviewUrl);

        var data = expected["image_data"]!;
        Assert.Equal(data["image_urls"]![0]!.GetValue<string>(), data["preview_url"]!.GetValue<string>());
        foreach (var node in new[] { expected, data })
        {
            var old = node["image_urls"]!.Deserialize<string[]>()!;
            Assert.Equal(ordered.Order(StringComparer.Ordinal), old.Order(StringComparer.Ordinal));
            node["image_urls"] = JsonSerializer.SerializeToNode(ordered);
        }
        data["preview_url"] = ordered[0];
    }

    public static TheoryData<string, string?, string?> Links
    {
        get
        {
            var rows = new TheoryData<string, string?, string?>();
            foreach (var link in Baseline.GetProperty("links").EnumerateArray())
                rows.Add(link.GetProperty("input").GetString()!,
                    link.GetProperty("videoId").GetString(), link.GetProperty("secUid").GetString());
            return rows;
        }
    }

    [Theory]
    [MemberData(nameof(Links))]
    public void ShareTextMatchesLegacyIdentifiers(string input, string? videoId, string? secUid)
    {
        Assert.Equal(new ShareTarget(videoId, secUid), ShareTarget.FromText(input));
    }
}
