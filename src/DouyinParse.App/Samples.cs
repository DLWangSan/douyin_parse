using System.IO;
using System.Text.Json;

namespace DouyinParse.App;

internal static class Samples
{
    private const string Prefix = "demo://samples/";

    public static Stream Open(string address)
    {
        if (!address.StartsWith(Prefix, StringComparison.Ordinal))
            throw new InvalidDataException("示例地址无效。");
        return typeof(Samples).Assembly.GetManifestResourceStream("Sample." + address[Prefix.Length..])
            ?? throw new InvalidDataException("未找到内置示例文件。");
    }

    private static object Clip(string file, int height)
    {
        using var stream = Open(Prefix + file);
        return new
        {
            gear_name = $"{height}p",
            bit_rate = stream.Length * 8 / 4, // Four seconds per clip
            play_addr = new { url_list = new[] { Prefix + file } }
        };
    }

    public static IReadOnlyList<LibraryItem> Load()
    {
        return [
            Make(1, "海风吹过灯塔，潮水刚刚退去", "沿海公路"),
            Make(2, "橘色日落收集计划", "一帧傍晚", "2.jpg", "5.jpg", "4.jpg"),
            Make(3, "穿过清晨的杉树林", "山野来信"),
            Make(4, "月光下的山与湖", "山野来信", "4.jpg", "3.mp4", "6.jpg"),
            Make(5, "一路向西，沙丘的光影", "风景手记", "5.jpg", "2.jpg"),
            Make(6, "远帆与蓝色海湾", "沿海公路", "6.jpg", "1.mp4", "1.jpg")
        ];
    }

    private static LibraryItem Make(int id, string title, string name, params string[] files)
    {
        var item = JsonSerializer.SerializeToElement(new
        {
            aweme_id = $"sample-{id}",
            desc = title,
            author = new { nickname = name },
            create_time = new DateTimeOffset(2026, 12, 31 - id * 2, 12, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds(),
            aweme_type = files.Length == 0 ? 0 : 68,
            video = new
            {
                cover = new { url_list = new[] { $"{Prefix}{id}.jpg" } },
                bit_rate = files.Length == 0 ? new[] { Clip($"{id}.mp4", 540), Clip($"{id}-small.mp4", 360) } : null
            },
            images = files.Select(file => new
            {
                url_list = new[] { Prefix + file },
                is_animated = file.EndsWith(".mp4", StringComparison.Ordinal)
            })
        });
        return LibraryItem.FromJson(item) ?? throw new InvalidDataException("无法读取示例作品。");
    }
}
