using System.Text.Json;
using Xunit;

namespace DouyinParse.App.Tests;

public class ReleaseCheckTests
{
    [Theory]
    [InlineData("v3.10.0", "3.10.0")]
    [InlineData("V4.0", "4.0")]
    [InlineData("3.9.1", "3.9.1")]
    [InlineData("v3.9.0", null)]
    [InlineData("3.9.0.0", null)]
    [InlineData("v2.0.6", null)]
    public void OnlySuggestsNewerVersions(string tag, string? expected)
    {
        var payload = JsonSerializer.Serialize(new { tag_name = tag });
        Assert.Equal(expected, ReleaseCheck.Compare(payload, new Version(3, 9, 0))?.ToString());
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void SkipsUnpublishedAndPreviewReleases(bool draft, bool prerelease)
    {
        var payload = JsonSerializer.Serialize(new { tag_name = "v4.0.0", draft, prerelease });
        Assert.Null(ReleaseCheck.Compare(payload, new Version(3, 0)));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"tag_name":"broken"}""")]
    public void InvalidPayloadIsNotReportedAsUpToDate(string payload) =>
        Assert.Throws<JsonException>(() => ReleaseCheck.Compare(payload, new Version(3, 0)));
}
