using System.Text.Json.Serialization;

namespace DouyinParse.Core;

public record WorkMeta(
    string? AwemeId, string? Desc, long? CreateTime,
    string? AuthorNickname, string? AuthorSecUid, string? CoverUrl, string ContentType)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? ImageUrls { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ImageCount => ImageUrls?.Count;
}

public sealed record WorkInfo : WorkMeta
{
    internal WorkInfo(WorkMeta meta, IReadOnlyList<VideoQuality> qualities, AlbumData? album) : base(meta)
    {
        Qualities = qualities.Count > 0 ? qualities : null;
        ImageData = album;
    }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<VideoQuality>? Qualities { get; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? NwmUrl => Qualities?.FirstOrDefault()?.Url;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AlbumData? ImageData { get; }
}

public sealed record VideoQuality(string Url, string Ratio, long BitRate, string QualityLabel, string GearName);

public sealed record AlbumItem(string Url, bool IsLive);

public sealed record AlbumData(IReadOnlyList<AlbumItem> Items, IReadOnlyList<string> ImageUrlsWatermark)
{
    public IReadOnlyList<string> ImageUrls { get; } = Items.Select(i => i.Url).ToArray();
    public int ImageCount => Items.Count;
    public string? PreviewUrl => Items.FirstOrDefault()?.Url;
    public bool IsLive => Items.Any(i => i.IsLive);
}

public sealed record ShareTarget(string? VideoId, string? SecUid)
{
    public static ShareTarget FromText(string input) => new(ShareLinks.GetVideoId(input), ShareLinks.GetSecUid(input));
}
