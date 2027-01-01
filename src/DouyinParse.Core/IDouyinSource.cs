using System.Text.Json;

namespace DouyinParse.Core;

/// <summary>Transport boundary. Response elements must remain readable after the call returns.</summary>
public interface IDouyinSource
{
    Task<ShareTarget> ResolveAsync(Uri uri, CancellationToken cancellationToken);
    Task<JsonElement> GetDetailAsync(string videoId, CancellationToken cancellationToken);
    Task<JsonElement> GetPostsAsync(string secUid, long cursor, int count, CancellationToken cancellationToken);
}
