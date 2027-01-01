using System.Globalization;
using System.Text.Json;

namespace DouyinParse.Core;

public sealed record PostPage(IReadOnlyList<string> Ids, long? NextCursor)
{
    public static PostPage Parse(JsonElement response)
    {
        if (response.ValueKind != JsonValueKind.Object ||
            (response.TryGetProperty("status_code", out var status) && status.ToString() != "0") ||
            !response.TryGetProperty("aweme_list", out var items) || items.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("没有可用的作品列表。");

        var ids = new List<string>();
        foreach (var item in items.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("aweme_id", out var field))
                continue;
            var id = field.ToString();
            if (id.Length > 0 && id.All(char.IsAsciiDigit))
                ids.Add(id);
        }

        var more = response.TryGetProperty("has_more", out var flag) &&
                   (flag.ValueKind == JsonValueKind.True || flag.ToString() == "1");
        if (!more)
            return new PostPage(ids, null);

        if (!response.TryGetProperty("max_cursor", out var cursor) ||
            !long.TryParse(cursor.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var next))
            throw new InvalidDataException("作品列表缺少有效的下一页游标。");
        return new PostPage(ids, next);
    }
}
