using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using DouyinParse.Core;
using DouyinParse.Infrastructure;

Console.OutputEncoding = Encoding.UTF8;
var json = new JsonSerializerOptions
{
    PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    Encoder = JavaScriptEncoder.Create(System.Text.Unicode.UnicodeRanges.All),
    WriteIndented = true
};

var best = args is ["parse" or "file", _, "--best"];
if (!best && args is not (["resolve" or "parse" or "meta" or "file" or "list", _] or ["list", _, _]))
{
    Console.Error.WriteLine("""
        resolve <分享文本>      从链接或重定向提取作品 ID / 作者 ID
        parse <作品链接> [--best]   请求作品详情，输出视频清晰度或图集
        meta <作品链接>        只输出元数据
        list <主页或作品> [页数]  逐行输出作者作品链接，默认 1 页
        file <JSON 文件或 -> [--best]  离线解析详情或列表，- 表示标准输入
        --best  比较单个视频的已知候选码率，输出首选地址与各档来源
        """);
    return args is ["--help" or "-h"] ? 0 : 2;
}

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
var ct = stop.Token;
var input = args[1];
try
{
    if (args[0] == "file")
    {
        await using var stream = input == "-" ? Console.OpenStandardInput() : File.OpenRead(input);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        var data = document.RootElement;
        if (best)
            return Print(MediaParser.SelectHighestBitRate(data));
        if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty("aweme_list", out _))
            return Print(PostPage.Parse(data));
        return Print(MediaParser.Parse(data));
    }

    using var source = new DouyinWebSource();
    var parser = new DouyinParser(source);
    switch (args[0])
    {
        case "resolve": return Print(await parser.ResolveAsync(input, ct));
        case "meta": return Print(await parser.ParseVideoMetaAsync(input, ct));
        case "parse" when best: return Print(await parser.SelectHighestBitRateAsync(input, ct));
        case "parse": return Print(await parser.ParseVideoAsync(input, ct));
        default:
            var pages = 1;
            if (args.Length == 3 && (!int.TryParse(args[2], out pages) || pages is < 1 or > 50))
                throw new ArgumentException("页数应在 1 到 50 之间。");
            await foreach (var url in parser.GetUserAwemeUrlsAsync(input, pages, cancellationToken: ct))
                Console.WriteLine(url);
            return 0;
    }
}
catch (OperationCanceledException)
{
    return Fail(ct.IsCancellationRequested ? "已取消。" : "请求超时。", ct.IsCancellationRequested ? 130 : 3);
}
catch (Exception ex) when (DouyinSession.IsLoginMissing(ex))
{
    return Fail($"未登录，请先登录抖音再重试。{ex.Message}", ex is HttpRequestException ? 3 : 4);
}
catch (HttpRequestException ex)
{
    return Fail(ex.StatusCode is { } status ? $"接口请求失败，HTTP {(int)status}。" : "网络请求失败。", 3);
}
catch (JsonException) { return Fail("响应不是有效的 JSON。", 4); }
catch (InvalidDataException ex) { return Fail(ex.Message, 4); }
catch (ArgumentException ex) { return Fail(ex.Message, 2); }
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
{
    return Fail("无法读写文件。", 2);
}

int Print<T>(T? value)
{
    if (value is null)
        return Fail("未找到可用的作品信息。", 4);
    Console.WriteLine(JsonSerializer.Serialize(value, json));
    return 0;
}

static int Fail(string message, int code)
{
    Console.Error.WriteLine(message);
    return code;
}
