using System.Text.Json;

namespace DouyinParse.Core;

/// <summary>One playback rendition and its mirrors. Rates use bits/s, sizes use bytes.</summary>
public sealed record VideoVariant(
    string Source,
    IReadOnlyList<string> Urls,
    long? DeclaredBitRate,
    long? EstimatedBitRate,
    long? SizeBytes,
    long? Width,
    long? Height,
    string? GearName)
{
    public long? RankingBitRate => DeclaredBitRate ?? EstimatedBitRate;
}

public sealed record VideoSelection(string? AwemeId, IReadOnlyList<VideoVariant> Variants)
{
    // An address without rate information cannot be advertised as the highest bitrate.
    public string? BestUrl => Variants.FirstOrDefault() is { RankingBitRate: > 0 } top ? top.Urls[0] : null;
}

public static partial class MediaParser
{
    private static readonly string[] PlaybackFields =
        ["play_addr", "play_addr_h264", "play_addr_265", "play_addr_h265"];

    /// <summary>Compare only URLs present in this response. Never fabricate a higher tier.</summary>
    public static VideoSelection? SelectHighestBitRate(JsonElement response)
    {
        var item = Unwrap(response);
        var video = item.Field("video");
        if (video.ValueKind != JsonValueKind.Object || IsAlbum(item))
            return null;

        var durationMs = Positive(video.Field("duration")) ?? Positive(item.Field("duration"));
        var candidates = new List<VideoVariant>();

        void Add(JsonElement address, string source, JsonElement stream = default)
        {
            var urls = address.Field("url_list").Urls().Where(IsPlaybackUrl).ToArray();
            if (urls.Length == 0)
                return;

            var declared = Positive(stream.Field("bit_rate")) ?? Positive(address.Field("bit_rate"));
            var bytes = Positive(address.Field("data_size")) ?? Positive(stream.Field("data_size"));
            var primary = source == "play_addr";
            candidates.Add(new VideoVariant(source, urls, declared,
                EstimateAverageRate(bytes, durationMs), bytes,
                Positive(address.Field("width")) ?? (primary ? Positive(video.Field("width")) : null),
                Positive(address.Field("height")) ?? (primary ? Positive(video.Field("height")) : null),
                stream.Field("gear_name").Text()));
        }

        foreach (var stream in video.Field("bit_rate").Elements())
            Add(stream.Field("play_addr"), "bit_rate", stream);
        foreach (var field in PlaybackFields)
            Add(video.Field(field), field);

        // For a repeated URL keep a declared rate over a file-size estimate.
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var variants = new List<VideoVariant>();
        foreach (var candidate in candidates.OrderByDescending(v => v.DeclaredBitRate)
                     .ThenByDescending(v => v.EstimatedBitRate).ThenByDescending(v => v.SizeBytes))
        {
            var unique = candidate.Urls.Where(seen.Add).ToArray();
            if (unique.Length > 0)
                variants.Add(candidate with { Urls = unique });
        }
        var id = item.Field("aweme_id");
        if (variants.Count == 0)
            return null;
        var ranked = variants.OrderByDescending(v => v.RankingBitRate).ToArray();
        return new VideoSelection(id.ValueKind == JsonValueKind.Number ? id.GetRawText() : id.Text(), ranked);
    }

    private static bool IsPlaybackUrl(string text) =>
        Uri.TryCreate(text, UriKind.Absolute, out var uri) &&
        uri.Scheme is "http" or "https" && uri.UserInfo.Length == 0;

    private static long? Positive(JsonElement value)
    {
        var number = value.Number();
        return number > 0 ? number : null;
    }

    private static long? EstimateAverageRate(long? bytes, long? durationMs)
    {
        if (bytes is null || durationMs is null)
            return null;
        // File size includes audio and container overhead. Keep it distinct from the declared video rate.
        var average = decimal.Round(bytes.Value * 8000m / durationMs.Value);
        return average is > 0 and <= long.MaxValue ? (long)average : null;
    }
}
