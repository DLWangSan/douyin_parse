using System.Runtime.CompilerServices;
using System.Text.Json;

namespace DouyinParse.Core;

public sealed class DouyinParser(IDouyinSource source)
{
    public async Task<ShareTarget> ResolveAsync(string input, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var local = ShareTarget.FromText(input);
        if (local.VideoId is not null || local.SecUid is not null)
            return local;

        var uri = ShareLinks.ExtractUri(input) ?? throw new ArgumentException("未识别到抖音分享链接。");
        var target = await source.ResolveAsync(uri, cancellationToken);
        return target.VideoId is not null || target.SecUid is not null
            ? target : throw new InvalidDataException("分享链接未指向作品或作者。");
    }

    public async Task<WorkInfo?> ParseVideoAsync(string input, CancellationToken cancellationToken = default) =>
        MediaParser.Parse(await DetailAsync(input, cancellationToken));

    public async Task<VideoSelection?> SelectHighestBitRateAsync(string input, CancellationToken cancellationToken = default) =>
        MediaParser.SelectHighestBitRate(await DetailAsync(input, cancellationToken));

    public async Task<WorkMeta?> ParseVideoMetaAsync(string input, CancellationToken cancellationToken = default) =>
        MediaParser.ParseMetadata(await DetailAsync(input, cancellationToken));

    public async Task<string?> ParseToNwmUrlAsync(string input, CancellationToken cancellationToken = default) =>
        (await ParseVideoAsync(input, cancellationToken))?.NwmUrl;

    public async Task<string?> GetUserHomeFromVideoUrlAsync(string input, CancellationToken cancellationToken = default)
    {
        var uid = await GetAuthorAsync(input, cancellationToken);
        return string.IsNullOrEmpty(uid) ? null : $"https://www.douyin.com/user/{Uri.EscapeDataString(uid)}";
    }

    // Accept an author page, a work link or either kind of short link.
    public async IAsyncEnumerable<string> GetUserAwemeUrlsAsync(
        string input, int maxPages = 10, int count = 20,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxPages);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        var uid = await GetAuthorAsync(input, cancellationToken);
        if (string.IsNullOrWhiteSpace(uid))
            throw new InvalidDataException("作品详情缺少作者标识。");

        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        var cursors = new HashSet<long>();
        long cursor = 0;
        for (var page = 0; page < maxPages && cursors.Add(cursor); page++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var response = await source.GetPostsAsync(uid, cursor, count, cancellationToken);
            var posts = PostPage.Parse(response);
            foreach (var id in posts.Ids)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (seenIds.Add(id))
                    yield return $"https://www.douyin.com/video/{id}";
            }
            if (posts.NextCursor is not long next)
                yield break;
            cursor = next;
        }
    }

    private async Task<JsonElement> DetailAsync(string input, CancellationToken ct)
    {
        var target = await ResolveAsync(input, ct);
        var id = target.VideoId ?? throw new ArgumentException("需要视频或图集链接。");
        return await source.GetDetailAsync(id, ct);
    }

    private async Task<string?> GetAuthorAsync(string input, CancellationToken ct)
    {
        var target = await ResolveAsync(input, ct);
        if (target.VideoId is not { } id)
            return target.SecUid;
        var response = await source.GetDetailAsync(id, ct);
        return MediaParser.ParseMetadata(response)?.AuthorSecUid;
    }
}
