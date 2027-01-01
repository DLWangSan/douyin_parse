using System.IO;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text.Json;
using DouyinParse.Core;
using DouyinParse.Infrastructure;

namespace DouyinParse.App;

internal sealed class LoginRequiredException(Exception cause)
    : Exception("未登录，请扫码登录后重新解析。", cause);

internal sealed class LibraryService(IDouyinSource source)
{
    public async IAsyncEnumerable<LibraryItem> LoadLinkAsync(
        string input, bool authorMode, int maxPages, [EnumeratorCancellation] CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (maxPages <= 0) throw new ArgumentOutOfRangeException(nameof(maxPages), "页数必须大于零。");

        var target = await Request(() => new DouyinParser(source).ResolveAsync(input, ct), ct);
        var author = target.SecUid;
        LibraryItem? original = null;
        if (target.VideoId is { } workId)
        {
            var detail = await Request(() => source.GetDetailAsync(workId, ct), ct);
            original = LibraryItem.FromJson(detail);
            if (!authorMode)
            {
                yield return original ?? throw new InvalidDataException("作品详情中没有可用的视频或图片地址。");
                yield break;
            }
            author = MediaParser.ParseMetadata(detail)?.AuthorSecUid;
        }
        if (string.IsNullOrWhiteSpace(author))
            throw new InvalidDataException("找不到作者信息，请直接粘贴作者主页链接。");

        var cursors = new HashSet<long>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var errors = new List<string>();
        long cursor = 0;
        for (var page = 0; page < maxPages && cursors.Add(cursor); page++)
        {
            var response = await Request(() => source.GetPostsAsync(author, cursor, 20, ct), ct);
            var posts = PostPage.Parse(response);
            foreach (var post in response.GetProperty("aweme_list").EnumerateArray())
            {
                ct.ThrowIfCancellationRequested();
                if (post.ValueKind != JsonValueKind.Object || !post.TryGetProperty("aweme_id", out var rawId) ||
                    rawId.ToString() is not { Length: > 0 } id || !id.All(char.IsAsciiDigit))
                {
                    errors.Add($"第 {page + 1} 页有作品缺少有效 ID。");
                    continue;
                }
                if (!seen.Add(id)) continue;

                // Use a complete post immediately. Only sparse entries require a separate request.
                var item = id == original?.Id ? original : LibraryItem.FromJson(post);
                if (item is null)
                {
                    try
                    {
                        var detail = await Request(() => source.GetDetailAsync(id, ct), ct);
                        item = LibraryItem.FromJson(detail);
                    }
                    catch (InvalidDataException error)
                    {
                        errors.Add($"作品 {id} 获取失败。{error.Message}");
                        continue;
                    }
                }
                if (item is null)
                    errors.Add($"作品 {id} 缺少可下载的媒体地址。");
                else
                    yield return item;
            }
            if (posts.NextCursor is not long next) break;
            cursor = next;
        }
        ct.ThrowIfCancellationRequested();
        if (errors.Count > 0)
            throw new InvalidDataException($"有 {errors.Count} 个作品未能解析。{errors[0]}");
        if (seen.Count == 0)
            throw new InvalidDataException("该主页未返回任何作品。");
    }

    private static async Task<T> Request<T>(Func<Task<T>> action, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        try
        {
            var result = await action();
            ct.ThrowIfCancellationRequested();
            return result;
        }
        catch (Exception error) when (DouyinSession.IsLoginMissing(error))
        {
            throw new LoginRequiredException(error);
        }
        catch (OperationCanceledException error) when (!ct.IsCancellationRequested)
        {
            throw new InvalidDataException("网络请求超时，请稍后重试。", error);
        }
        catch (HttpRequestException error)
        {
            throw new InvalidDataException(error.StatusCode is { } code
                ? $"请求失败（HTTP {(int)code}），请确认作品可访问。"
                : "无法连接到服务器，请检查网络连接。", error);
        }
        catch (JsonException error)
        {
            throw new InvalidDataException("服务器没有返回有效的作品数据。", error);
        }
    }

    public static IReadOnlyList<LibraryItem> ReadJson(JsonElement root)
    {
        var items = new List<LibraryItem>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        void Read(JsonElement element)
        {
            if (element.ValueKind == JsonValueKind.Object && element.TryGetProperty("aweme_list", out var list))
            {
                if (element.TryGetProperty("status_code", out var status) && status.ToString() != "0" ||
                    list.ValueKind != JsonValueKind.Array)
                    throw new InvalidDataException("文件中的作品列表无效。");
                element = list;
            }
            if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (var child in element.EnumerateArray()) Read(child);
                return;
            }
            var item = LibraryItem.FromJson(element)
                ?? throw new InvalidDataException($"第 {items.Count + 1} 个作品没有可用的视频或图片地址。");
            if (item.Id.Length == 0 || seen.Add(item.Id)) items.Add(item);
        }
        Read(root);
        if (items.Count == 0) throw new InvalidDataException("文件中没有作品。");
        return items;
    }
}
