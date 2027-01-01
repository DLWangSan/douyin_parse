using System.IO;
using System.Windows;
using DouyinParse.Infrastructure;
using Microsoft.Web.WebView2.Core;

namespace DouyinParse.App;

public partial class QrLoginWindow : Window
{
    private const string LoginUrl = "https://www.douyin.com/";
    private static readonly TimeSpan LoginTimeout = TimeSpan.FromMinutes(10);
    private readonly CancellationTokenSource closing = new();
    private bool started;
    private bool detecting;

    internal string? Cookie { get; private set; }

    public QrLoginWindow() => InitializeComponent();

    private async void StartLogin(object sender, RoutedEventArgs e)
    {
        if (started) return;
        started = true;
        try
        {
            var userDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DouyinParse", "v3", "WebView2");
            Directory.CreateDirectory(userDataFolder);
            var environment = await CoreWebView2Environment.CreateAsync(null, userDataFolder);
            await Browser.EnsureCoreWebView2Async(environment);
            if (closing.IsCancellationRequested) return;

            var core = Browser.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.UserAgent = DouyinSession.UserAgent;
            core.NavigationStarting += (_, _) =>
            {
                if (!detecting) Status.Text = "正在加载抖音页面...";
            };
            core.NavigationCompleted += (_, args) =>
            {
                Overlay.Visibility = Visibility.Collapsed;
                if (detecting) return;
                Status.Text = args.IsSuccess
                    ? "请在页面中点击“登录”，使用抖音 App 扫码登录（也可使用验证码或密码）。"
                    : "页面加载失败，请检查网络后关闭重试。";
            };
            core.Navigate(LoginUrl);
            await PollLoginAsync(core, closing.Token);
        }
        catch (OperationCanceledException) when (closing.IsCancellationRequested) { }
        catch (WebView2RuntimeNotFoundException)
        {
            ShowFailure("未检测到 WebView2 Runtime，请先安装 Microsoft Edge WebView2 Runtime 后重试。");
        }
        catch (InvalidDataException)
        {
            if (!closing.IsCancellationRequested)
                ShowFailure("登录信息无效，请关闭后重试扫码登录。");
        }
        catch (Exception)
        {
            if (!closing.IsCancellationRequested)
                ShowFailure("无法启动登录页面，请重试或检查网络连接。");
        }
    }

    private async Task PollLoginAsync(CoreWebView2 core, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(LoginTimeout);
        var refreshed = false;
        try
        {
            while (!timeout.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(1), timeout.Token);
                if (!DouyinSession.IsLoggedIn(await ReadCookiesAsync(core))) continue;

                detecting = true;
                Status.Text = "登录成功，正在读取会话信息...";
                // Give the page a moment to finish writing gateway cookies after the login redirect.
                await Task.Delay(TimeSpan.FromMilliseconds(1500), timeout.Token);
                var header = DouyinSession.BuildCookie(await ReadCookiesAsync(core));
                if (!DouyinSession.HasGatewayFields(header) && !refreshed)
                {
                    refreshed = true;
                    Status.Text = "已登录，正在刷新会话信息...";
                    core.Navigate(LoginUrl);
                    await Task.Delay(TimeSpan.FromSeconds(2.5), timeout.Token);
                    header = DouyinSession.BuildCookie(await ReadCookiesAsync(core));
                }

                Cookie = header;
                DialogResult = true;
                return;
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            ShowFailure("登录超时，请关闭后重试。");
        }
    }

    private static async Task<List<KeyValuePair<string, string>>> ReadCookiesAsync(CoreWebView2 core)
    {
        var cookies = await core.CookieManager.GetCookiesAsync(LoginUrl);
        return cookies
            .Where(cookie => DouyinSession.IsDouyinDomain(cookie.Domain))
            .Select(cookie => new KeyValuePair<string, string>(cookie.Name, cookie.Value))
            .ToList();
    }

    private void ShowFailure(string message)
    {
        Overlay.Visibility = Visibility.Visible;
        OverlayText.Text = message;
        OverlayText.TextWrapping = TextWrapping.Wrap;
        OverlayText.MaxWidth = 520;
        OverlayText.TextAlignment = TextAlignment.Center;
        Status.Text = message;
    }

    private void CloseLogin(object sender, RoutedEventArgs e) => Close();

    private void StopLogin(object? sender, EventArgs e)
    {
        closing.Cancel();
        Browser.Dispose();
    }
}
