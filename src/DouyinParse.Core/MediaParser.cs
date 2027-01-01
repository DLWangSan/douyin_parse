using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DouyinParse.Core;

/// <summary>Reads either a detail response or a single item from an author's post list.</summary>
public static partial class MediaParser
{
    private static readonly string[] Ratios = ["360p", "480p", "540p", "720p", "1080p"];
    private static readonly Regex RatioPattern = new(@"[0-9]+p", RegexOptions.NonBacktracking);
    private static readonly Regex UrlRatioPattern = new(@"ratio=([0-9]+p)", RegexOptions.NonBacktracking);
    private static readonly string[] MotionFields =
    [
        "animated_url_list", "animated_url", "gif_url_list", "gif_url",
        "live_url_list", "live_url", "motion_url_list", "motion_url"
    ];

    public static WorkInfo? Parse(JsonElement response)
    {
        var item = Unwrap(response);
        if (item.ValueKind != JsonValueKind.Object)
            return null;

        var meta = ReadMetadata(item, out var album);
        if (meta.ContentType == "image")
            return album is null ? null : new WorkInfo(meta, [], album);

        var qualities = ReadQualities(item.Field("video"));
        return qualities.Count == 0 ? null : new WorkInfo(meta, qualities, null);
    }

    /// <summary>Metadata remains useful for resolving an author even without playable media.</summary>
    public static WorkMeta? ParseMetadata(JsonElement response)
    {
        var item = Unwrap(response);
        return item.ValueKind == JsonValueKind.Object ? ReadMetadata(item, out _) : null;
    }

    private static JsonElement Unwrap(JsonElement response)
    {
        if (response.ValueKind != JsonValueKind.Object ||
            (response.TryGetProperty("status_code", out var status) && status.Number() != 0))
            return default;

        var item = response.TryGetProperty("aweme_detail", out var detail) ? detail : response;
        if (item.ValueKind != JsonValueKind.Object)
            return default;

        return item.EnumerateObject().Any(p =>
            p.Name is "aweme_id" or "aweme_type" or "video" or "images" or "desc" or "author")
            ? item : default;
    }

    private static bool IsAlbum(JsonElement item)
    {
        var images = item.Field("images");
        return item.Field("aweme_type").Number() switch
        {
            0 or 4 => false,
            2 or 68 => true,
            _ => images.ValueKind == JsonValueKind.Array && images.GetArrayLength() > 0
        };
    }

    private static WorkMeta ReadMetadata(JsonElement item, out AlbumData? album)
    {
        var author = item.Field("author");
        var isAlbum = IsAlbum(item);
        album = isAlbum ? ReadAlbum(item.Field("images")) : null;
        var cover = item.Field("video").Field("cover").Field("url_list").FirstUrl();
        var id = item.Field("aweme_id");
        return new WorkMeta(
            id.ValueKind == JsonValueKind.Number ? id.GetRawText() : id.Text(),
            item.Field("desc").Text(), item.Field("create_time").Number(),
            author.Field("nickname").Text(), author.Field("sec_uid").Text(),
            cover ?? album?.PreviewUrl, isAlbum ? "image" : "video") { ImageUrls = album?.ImageUrls };
    }

    private static IReadOnlyList<VideoQuality> ReadQualities(JsonElement video)
    {
        var qualities = new List<VideoQuality>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        void Add(string url, string ratio, long rate = 0, string gear = "")
        {
            url = url.Replace("playwm", "play", StringComparison.Ordinal);
            if (!seen.Add(url))
                return;
            var label = rate == 0 ? ratio : FormattableString.Invariant($"{ratio} ({rate / 1000}Kbps)");
            qualities.Add(new VideoQuality(url, ratio, rate, label, gear));
        }

        foreach (var stream in video.Field("bit_rate").Elements())
        {
            var rate = Math.Max(0, stream.Field("bit_rate").Number() ?? 0);
            var gear = stream.Field("gear_name").Text() ?? "";
            var ratio = ReadRatio(stream.Field("quality_type"), gear, rate);
            foreach (var url in stream.Field("play_addr").Field("url_list").Urls())
                Add(url, ratio, rate, gear);
        }

        var address = video.Field("play_addr");
        if (qualities.Count == 0)
        {
            foreach (var url in address.Field("url_list").Urls())
            {
                var match = UrlRatioPattern.Match(url.ToLowerInvariant());
                Add(url, match.Success ? match.Groups[1].Value : "1080p");
            }
        }
        if (qualities.Count == 0 && address.Field("uri").Text() is { Length: > 0 } uri)
        {
            foreach (var ratio in Ratios)
                Add($"https://aweme.snssdk.com/aweme/v1/play/?video_id={uri}&ratio={ratio}&line=0", ratio);
        }

        // Match v2: keep the first occurrence of a URL, then sort stably by rate and resolution.
        return qualities.OrderByDescending(q => q.BitRate)
            .ThenByDescending(q => Array.IndexOf(Ratios, q.Ratio)).ToArray();
    }

    private static string ReadRatio(JsonElement quality, string gear, long rate)
    {
        if (quality.Field("name").Text() is { Length: > 0 } name)
            return name;
        if (quality.Text() is { } text && RatioPattern.Match(text.ToLowerInvariant()) is { Success: true } match)
            return match.Value;
        if (RatioPattern.Match(gear.ToLowerInvariant()) is { Success: true } gearMatch)
            return gearMatch.Value;
        return rate switch
        {
            >= 2_000_000 => "1080p",
            >= 1_000_000 => "720p",
            >= 500_000 => "540p",
            _ => "480p"
        };
    }

    private static AlbumData? ReadAlbum(JsonElement images)
    {
        var items = new List<AlbumItem>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var downloads = new List<string>();

        // Resolve each position independently so live photos never hide adjacent stills.
        foreach (var image in images.Elements())
        {
            var video = image.Field("video");
            var movie = video.Field("play_addr").Field("url_list").FirstUrl()
                ?? video.Field("download_addr").Field("url_list").FirstUrl();
            if (movie is not null)
            {
                var clean = movie.Split(["&watermark=", "&logo_name="], 2, StringSplitOptions.None)[0];
                if (clean.Length > 0 && seen.Add(clean))
                    items.Add(new AlbumItem(clean, true));
                continue;
            }

            var download = image.Field("download_url_list").FirstUrl();
            if (download is not null)
                downloads.Add(download);
            var motion = MotionFields.Select(key => image.Field(key).FirstUrl()).FirstOrDefault(s => s != null);
            var url = motion ?? image.Field("url_list").FirstUrl() ?? image.Field("url").FirstUrl()
                ?? image.Field("origin_url").FirstUrl() ?? download;
            if (url is not null && seen.Add(url))
                items.Add(new AlbumItem(url, motion is not null || IsAnimated(image, url)));
        }

        return items.Count == 0 ? null : new AlbumData(items, downloads.Distinct(StringComparer.Ordinal).ToArray());
    }

    private static bool IsAnimated(JsonElement image, string url)
    {
        var hint = url.ToLowerInvariant();
        return image.Field("live_photo_type").Number() == 1 || image.Field("clip_type").Number() == 5 ||
            image.Field("is_animated").IsTrue() || image.Field("animated").IsTrue() ||
            image.Field("image_type").Text()?.ToLowerInvariant() is "live" or "animated" ||
            image.Field("type").Text() == "animated" || image.Field("format").Text() == "gif" ||
            hint.Contains("gif") || hint.Contains("animated") || hint.Contains("motion") || hint.Contains("live");
    }

    private static JsonElement Field(this JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var field) ? field : default;

    private static string? Text(this JsonElement element) =>
        element.ValueKind == JsonValueKind.String ? element.GetString() : null;

    private static long? Number(this JsonElement element) =>
        element.ValueKind == JsonValueKind.Number && element.TryGetInt64(out var value) ||
        long.TryParse(element.Text(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? value : null;

    private static bool IsTrue(this JsonElement element) =>
        element.ValueKind == JsonValueKind.True || element.Number() == 1;

    private static IEnumerable<JsonElement> Elements(this JsonElement element) =>
        element.ValueKind == JsonValueKind.Array ? element.EnumerateArray() : [];

    private static IEnumerable<string> Urls(this JsonElement element)
    {
        if (element.Text() is { } url && !string.IsNullOrWhiteSpace(url))
            yield return url;
        foreach (var value in element.Elements())
            if (value.Text() is { } text && !string.IsNullOrWhiteSpace(text))
                yield return text;
    }

    private static string? FirstUrl(this JsonElement element) => element.Urls().FirstOrDefault();
}
