using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace DouyinParse.App;

public sealed class Thumbnail : Image
{
    public static readonly DependencyProperty AddressProperty = DependencyProperty.Register(
        nameof(Address), typeof(string), typeof(Thumbnail),
        new PropertyMetadata(null, (sender, _) => ((Thumbnail)sender).Refresh()));

    public string? Address
    {
        get => (string?)GetValue(AddressProperty);
        set => SetValue(AddressProperty, value);
    }

    private static readonly SemaphoreSlim Slots = new(4);
    private static readonly OrderedDictionary<string, BitmapImage> Cache = new(StringComparer.Ordinal);
    private static readonly HttpClient Client = new(new SocketsHttpHandler
    {
        UseCookies = false,
        UseProxy = false,
        AllowAutoRedirect = false,
        ConnectCallback = ConnectPublicAsync,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    })
    {
        Timeout = TimeSpan.FromSeconds(10),
        MaxResponseContentBufferSize = 6 * 1024 * 1024
    };
    private CancellationTokenSource? pending;

    public Thumbnail()
    {
        Loaded += (_, _) => Refresh();
        Unloaded += (_, _) => Reset();
    }

    private void Reset()
    {
        var previous = pending;
        pending = null;
        previous?.Cancel();
        Source = null;
    }

    private async void Refresh()
    {
        Reset();
        var address = Address;
        if (!IsLoaded || string.IsNullOrWhiteSpace(address)) return;
        lock (Cache)
        {
            if (Cache.TryGetValue(address, out var cached))
            {
                Source = cached;
                return;
            }
        }

        using var current = new CancellationTokenSource();
        pending = current;
        try
        {
            var image = await Task.Run(() => LoadAsync(address, current.Token), current.Token);
            if (image is null || pending != current) return;
            lock (Cache)
            {
                Cache[address] = image;
                if (Cache.Count > 32) Cache.RemoveAt(0);
            }
            Source = image;
        }
        catch (Exception)
        {
            // Invalid media, failed requests and recycled rows all retain the placeholder.
        }
        finally
        {
            if (pending == current) pending = null;
        }
    }

    private static async Task<BitmapImage?> LoadAsync(string address, CancellationToken token)
    {
        await Slots.WaitAsync(token).ConfigureAwait(false);
        try
        {
            if (address.StartsWith("demo://samples/", StringComparison.OrdinalIgnoreCase))
            {
                using var sample = Samples.Open(address);
                return Decode(sample);
            }
            if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) ||
                uri.Scheme is not ("http" or "https") || uri.UserInfo.Length != 0 ||
                !uri.IsDefaultPort || uri.IsLoopback)
                return null;

            // ResponseContentRead enforces MaxResponseContentBufferSize even for chunked bodies.
            using var response = await Client.GetAsync(uri, HttpCompletionOption.ResponseContentRead, token)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return null;
            using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            return Decode(stream);
        }
        finally { Slots.Release(); }
    }

    private static BitmapImage Decode(Stream stream)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.DecodePixelWidth = 240;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return image;
    }

    // Imported JSON is untrusted. Connect to the addresses we actually checked, without a second lookup.
    private static async ValueTask<Stream> ConnectPublicAsync(SocketsHttpConnectionContext context, CancellationToken token)
    {
        var endpoint = context.DnsEndPoint;
        var addresses = await Dns.GetHostAddressesAsync(endpoint.Host, token).ConfigureAwait(false);
        var allowed = addresses.Where(IsPublic).ToArray();
        if (allowed.Length == 0) throw new HttpRequestException("封面地址不可用。");

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(allowed, endpoint.Port, token).ConfigureAwait(false);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private static bool IsPublic(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        var bytes = address.GetAddressBytes();
        if (bytes.Length == 16)
            return bytes is [>= 0x20 and <= 0x3f, ..] and not
                ([0x20, 0x01, < 2, ..] or [0x20, 0x01, 0x0d, 0xb8, ..] or [0x20, 0x02, ..] or [0x3f, 0xff, ..]);

        return bytes is not ([0 or 10 or 127 or >= 224, ..] or [100, >= 64 and <= 127, ..] or
            [169, 254, ..] or [172, >= 16 and <= 31, ..] or [192, 168, ..] or [192, 0, 0 or 2, ..] or
            [192, 88, 99, ..] or [198, 18 or 19, ..] or [198, 51, 100, ..] or [203, 0, 113, ..]);
    }
}
