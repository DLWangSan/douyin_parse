using System.Net.Http;
using System.Text.Json;

namespace DouyinParse.App;

public static class ReleaseCheck
{
    private const string Repo = "DLWangSan/douyin_parse";
    public const string Page = $"https://github.com/{Repo}/releases/latest";
    private static readonly Version Current = typeof(ReleaseCheck).Assembly.GetName().Version!;
    public static string VersionLabel => "v" + Current.ToString(3);

    private static readonly HttpClient Client = new(new HttpClientHandler { UseCookies = false })
    {
        Timeout = TimeSpan.FromSeconds(12),
        MaxResponseContentBufferSize = 1024 * 1024
    };

    internal static async Task<Version?> FindUpdateAsync()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"https://api.github.com/repos/{Repo}/releases/latest");
        request.Headers.UserAgent.ParseAdd($"DouyinParse/{Current.ToString(3)}");
        using var response = await Client.SendAsync(request).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return Compare(await response.Content.ReadAsStringAsync().ConfigureAwait(false), Current);
    }

    internal static Version? Compare(string json, Version current)
    {
        using var doc = JsonDocument.Parse(json);
        var release = doc.RootElement;
        if (release.ValueKind != JsonValueKind.Object ||
            !release.TryGetProperty("tag_name", out var tag) || tag.ValueKind != JsonValueKind.String)
            throw new JsonException();
        if (release.TryGetProperty("draft", out var draft) && draft.ValueKind == JsonValueKind.True ||
            release.TryGetProperty("prerelease", out var preview) && preview.ValueKind == JsonValueKind.True)
            return null;
        var value = tag.GetString()!;
        if (value.StartsWith('v') || value.StartsWith('V')) value = value[1..];
        if (!Version.TryParse(value, out var version)) throw new JsonException();
        static Version Normalize(Version v) =>
            new(v.Major, v.Minor, Math.Max(0, v.Build), Math.Max(0, v.Revision));
        return Normalize(version) > Normalize(current) ? version : null;
    }
}
