using System.Net;
using System.Net.Http.Headers;
using Xunit;

namespace DouyinParse.App.Tests;

public sealed class DownloadTests : IDisposable
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("douyinparse-");
    private readonly HttpClient client = new(new PartialResponse());

    [Fact]
    public async Task EmbeddedVideosSaveAtSelectedQualityWithoutOverwriting()
    {
        var sample = Samples.Load().First(i => !i.IsAlbum);
        var clip = Assert.Single(sample.Options, option => option.Ratio == "360p");
        var plan = new DownloadPlan(sample.Title, sample.Id, folder.FullName, clip.Files, false, clip.Ratio);
        var first = await Save(plan);
        var second = await Save(plan);
        Assert.NotEqual(first, second);
        using var original = Samples.Open(clip.Files[0].Url);
        Assert.Equal(original.Length, new FileInfo(first).Length);
        Assert.Equal(original.Length, new FileInfo(second).Length);
        Assert.EndsWith("_360p.mp4", first);
    }

    [Fact]
    public async Task MixedAlbumPreservesOrder()
    {
        var album = Samples.Load().First(i => i.Kind == "实况图集");
        var path = await Save(new(album.Title, album.Id, folder.FullName, album.Chosen.Files, true, ""));
        Assert.Equal(["001.jpg", "002.mp4", "003.jpg"], Directory.GetFiles(path).Select(Path.GetFileName).Order());
    }

    [Fact]
    public async Task IncompleteResponseDoesNotLeaveHalfAnAlbum()
    {
        DownloadFile[] files = [new("demo://samples/1.jpg", ".jpg"), new("https://example.invalid/clip", ".mp4")];
        var plan = new DownloadPlan("混合图集", "44", folder.FullName, files, true, "");
        await Assert.ThrowsAsync<InvalidDataException>(() => Save(plan));
        Assert.Empty(folder.EnumerateFileSystemInfos());
    }

    private Task<string> Save(DownloadPlan plan) => new MediaTransfer(client, Samples.Open,
        new DownloadJob(plan), new Progress<(double, string)>(), default).SaveAsync();

    private sealed class PartialResponse : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var content = new ByteArrayContent(new byte[1024]);
            content.Headers.ContentRange = new ContentRangeHeaderValue(0, 1023, 16384);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = content });
        }
    }

    public void Dispose()
    {
        client.Dispose();
        folder.Delete(recursive: true);
    }
}
