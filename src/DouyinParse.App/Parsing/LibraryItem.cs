using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using DouyinParse.Core;

namespace DouyinParse.App;

internal sealed record QualityOption(string Caption, string Ratio, long BitRate, IReadOnlyList<DownloadFile> Files,
    string? Size = null)
{
    public string Label => Size is null ? Caption : $"{Caption} · {Size}";
    public override string ToString() => Caption;
}

internal sealed class LibraryItem : INotifyPropertyChanged
{
    public string Id { get; }
    public string Title { get; }
    public string Author { get; }
    public string Published { get; }
    public string Kind { get; }
    public bool IsAlbum { get; }
    public string? CoverUrl { get; }
    public string? AuthorUrl { get; }
    public IReadOnlyList<QualityOption> Options { get; }
    public string Summary => Chosen.Label;
    public event PropertyChangedEventHandler? PropertyChanged;

    public bool Selected
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            PropertyChanged?.Invoke(this, new(nameof(Selected)));
        }
    }

    public QualityOption Chosen
    {
        get;
        set
        {
            if (value is null || field == value) return;
            field = value;
            PropertyChanged?.Invoke(this, new(nameof(Chosen)));
            PropertyChanged?.Invoke(this, new(nameof(Summary)));
        }
    }

    private LibraryItem(WorkMeta meta, AlbumData? album, IReadOnlyList<QualityOption> options)
    {
        Id = meta.AwemeId?.Trim() ?? "";
        Title = string.IsNullOrWhiteSpace(meta.Desc) ? "未命名作品" : Regex.Replace(meta.Desc.Trim(), @"\s+", " ");
        Author = string.IsNullOrWhiteSpace(meta.AuthorNickname) ? "未知作者" : meta.AuthorNickname.Trim();
        AuthorUrl = string.IsNullOrWhiteSpace(meta.AuthorSecUid)
            ? null : $"https://www.douyin.com/user/{Uri.EscapeDataString(meta.AuthorSecUid)}";
        Published = meta.CreateTime is > 0 and <= 253402300799
            ? DateTimeOffset.FromUnixTimeSeconds(meta.CreateTime.Value).ToLocalTime()
                .ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : "—";
        IsAlbum = album is not null;
        Kind = album is null ? "视频" : album.IsLive ? "实况图集" : "图集";
        CoverUrl = album?.Items.FirstOrDefault() is { IsLive: true } first && meta.CoverUrl == first.Url
            ? album.Items.FirstOrDefault(i => !i.IsLive)?.Url : meta.CoverUrl;
        Options = options;
        Chosen = options[0];
    }

    public static LibraryItem? FromJson(JsonElement response)
    {
        var media = MediaParser.Parse(response);
        if (media?.ImageData is { } album)
        {
            var files = album.Items.Select(i => new DownloadFile(i.Url, Extension(i.Url, i.IsLive))).ToArray();
            var live = album.Items.Count(i => i.IsLive);
            var label = live == 0 ? $"{files.Length} 张" : $"{files.Length} 张 · 含 {live} 张实况";
            return new(media, album, [new QualityOption(label, "", 0, files)]);
        }

        // A codec-specific address can be present even if the older parser found no play_addr.
        var meta = media ?? MediaParser.ParseMetadata(response);
        if (meta is null) return null;
        var variants = MediaParser.SelectHighestBitRate(response)?.Variants;
        var options = variants is not null
            ? variants.Select(ToOption)
            : (media?.Qualities ?? []).Where(q => q.Url.StartsWith("demo://", StringComparison.OrdinalIgnoreCase))
                .Select(q => new QualityOption(q.QualityLabel, q.Ratio, q.BitRate, [new DownloadFile(q.Url, ".mp4")]));
        var unique = options.DistinctBy(q => (q.Label, q.Ratio, q.BitRate)).ToArray();
        return unique.Length == 0 ? null : new LibraryItem(meta, null, unique);
    }

    private static QualityOption ToOption(VideoVariant variant)
    {
        var url = variant.Urls[0]; // Additional addresses in one variant are mirrors of the same file.
        var ratio = Regex.Match(variant.GearName ?? "", @"[0-9]+p", RegexOptions.IgnoreCase).Value;
        if (ratio.Length == 0)
            ratio = Regex.Match(url, @"[?&]ratio=([0-9]+p)\b", RegexOptions.IgnoreCase).Groups[1].Value;
        var label = ratio.Length > 0 ? ratio : "分辨率未知";
        if (variant.Width is long w && variant.Height is long h)
        {
            ratio = $"{Math.Min(w, h)}p";
            label = $"{w}×{h}";
        }
        if (variant.RankingBitRate is long rate)
        {
            var estimated = variant.DeclaredBitRate is null ? "≈" : "";
            label += rate >= 1_000_000
                ? $" · {estimated}{rate / 1_000_000d:0.##} Mbps"
                : $" · {estimated}{rate / 1_000d:0.##} kbps";
        }
        string? size = null;
        if (variant.SizeBytes is long bytes)
            size = bytes >= 1_048_576 ? $"{bytes / 1_048_576d:0.#} MiB" : $"{Math.Ceiling(bytes / 1024d)} KiB";
        return new(label, ratio.ToLowerInvariant(), variant.RankingBitRate ?? 0, [new DownloadFile(url, Extension(url, true))], size);
    }

    private static string Extension(string url, bool isLive)
    {
        var extension = Uri.TryCreate(url, UriKind.Absolute, out var uri)
            ? Path.GetExtension(uri.AbsolutePath).ToLowerInvariant() : "";
        return extension switch
        {
            ".jpg" or ".jpeg" or ".png" or ".webp" or ".gif" or ".avif" or ".heic" or ".heif" => extension,
            ".mp4" or ".m4v" or ".webm" or ".mov" => extension,
            _ => isLive ? ".mp4" : ".jpg"
        };
    }
}
