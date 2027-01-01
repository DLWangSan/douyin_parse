using System.IO;
using System.Net.Http;

namespace DouyinParse.App;

internal sealed class MediaTransfer(HttpClient client, Func<string, Stream> openDemo, DownloadJob job,
    IProgress<(double Percent, string Text)> progress, CancellationToken token)
{
    private readonly DownloadPlan plan = job.Plan;
    private readonly byte[] buffer = new byte[64 * 1024];
    private long lastReport;

    public async Task<string> SaveAsync()
    {
        if (plan.Files.Count == 0 || (!plan.IsAlbum && plan.Files.Count != 1))
            throw new InvalidDataException("缺少有效的下载文件。");
        var extensions = plan.Files.Select(f => Extension(f.Extension)).ToArray();
        var root = Path.GetFullPath(plan.DirectoryPath);
        var stem = $"{Safe(plan.Title, 80)}_{Safe(plan.WorkId, 32)}";
        if (!plan.IsAlbum && !string.IsNullOrWhiteSpace(plan.Quality))
            stem += "_" + Safe(plan.Quality, 32);
        var part = Path.Combine(root, $"{Guid.NewGuid():N}.part");
        await job.CheckpointAsync(token);
        Directory.CreateDirectory(root);
        if (plan.IsAlbum) Directory.CreateDirectory(part);

        try
        {
            for (var i = 0; i < plan.Files.Count; i++)
            {
                await job.CheckpointAsync(token);
                var path = plan.IsAlbum ? Path.Combine(part, $"{i + 1:000}{extensions[i]}") : part;
                await DownloadAsync(plan.Files[i].Url, path, i);
            }
            await job.CheckpointAsync(token);
            return Commit(part, root, stem, plan.IsAlbum ? "" : extensions[0]);
        }
        finally
        {
            // Only the job's private staging path can be removed, never an existing user file.
            if (plan.IsAlbum && Directory.Exists(part)) Directory.Delete(part, recursive: true);
            if (!plan.IsAlbum && File.Exists(part)) File.Delete(part);
        }
    }

    private async Task DownloadAsync(string address, string path, int index)
    {
        if (address.StartsWith("demo://", StringComparison.OrdinalIgnoreCase))
        {
            await using var demo = openDemo(address);
            await CopyAsync(demo, demo.CanSeek ? demo.Length - demo.Position : null, path, index);
            return;
        }
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("https" or "http") || uri.UserInfo.Length != 0)
            throw new InvalidDataException("不支持该媒体地址。");

        using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token);
        response.EnsureSuccessStatusCode();
        var headers = response.Content.Headers;
        // A partial response can have a valid Content-Length for just one fragment.
        if (response.StatusCode == System.Net.HttpStatusCode.PartialContent || headers.ContentRange is not null)
            throw new InvalidDataException("服务器只返回了部分内容，请重新解析后再试。");
        if (headers.ContentType?.MediaType?.ToLowerInvariant() is "text/html" or "text/plain" or "application/json")
            throw new InvalidDataException("服务器未返回媒体文件，请重新解析。");
        await using var source = await response.Content.ReadAsStreamAsync(token);
        await CopyAsync(source, headers.ContentLength, path, index);
    }

    private async Task CopyAsync(Stream source, long? length, string path, int index)
    {
        await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None,
            buffer.Length, FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var read = CancellationTokenSource.CreateLinkedTokenSource(token);
        long bytes = 0;
        while (true)
        {
            await job.CheckpointAsync(token);
            read.CancelAfter(TimeSpan.FromSeconds(30));
            var count = await source.ReadAsync(buffer, read.Token);
            read.CancelAfter(Timeout.Infinite);
            if (count == 0) break;
            await output.WriteAsync(buffer.AsMemory(0, count), token);
            bytes += count;
            if (Environment.TickCount64 - lastReport < 120) continue;
            lastReport = Environment.TickCount64;
            var fraction = length > 0 ? (double)bytes / length.Value : 0;
            var percent = Math.Min(99, 100d * (index + fraction) / plan.Files.Count);
            var text = length > 0 ? $"{percent:0}%" : $"{bytes / 1048576d:0.0} MB";
            progress.Report((percent, plan.IsAlbum ? $"{index + 1}/{plan.Files.Count} · {text}" : text));
        }
        if (bytes == 0 || length.HasValue && bytes != length)
            throw new InvalidDataException("文件为空或未下载完整，请重试。");
    }

    private string Commit(string part, string root, string stem, string extension)
    {
        for (var n = 1; ; n++)
        {
            var suffix = n == 1 ? "" : $" ({n})";
            var destination = Path.Combine(root, stem + suffix + extension);
            try
            {
                token.ThrowIfCancellationRequested();
                if (plan.IsAlbum) Directory.Move(part, destination);
                else File.Move(part, destination);
                return destination;
            }
            catch (IOException) when (n < 10000 && (File.Exists(destination) || Directory.Exists(destination)))
            {
                // Retry the atomic move without overwriting a file created by a concurrent job.
            }
        }
    }

    private static string Extension(string value) => value.TrimStart('.').ToLowerInvariant() switch
    {
        "mp4" or "mov" or "m4v" or "webm" or "gif" or "png" or "jpg" or "jpeg"
            or "webp" or "avif" or "heic" or "heif" => "." + value.TrimStart('.').ToLowerInvariant(),
        _ => throw new InvalidDataException("不支持该媒体文件格式。")
    };

    private static string Safe(string text, int limit)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var chars = text.Take(limit).Select(c => invalid.Contains(c) || c == '.' ? '_' : c).ToArray();
        var length = chars.Length;
        if (length > 0 && char.IsHighSurrogate(chars[^1])) length--;
        var value = new string(chars, 0, length).Trim();
        return value.Length == 0 ? "作品" : value;
    }
}
