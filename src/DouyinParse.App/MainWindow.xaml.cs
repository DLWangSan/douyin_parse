using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using DouyinParse.Core;
using DouyinParse.Infrastructure;
using Microsoft.Win32;

namespace DouyinParse.App;

public partial class MainWindow : Window
{
    private readonly IDouyinSource source;
    private readonly LibraryService libraryService;
    private readonly string cookiePath = Path.GetFullPath(DouyinSession.CookieFileName);
    private readonly Preferences settings = Preferences.Load();
    private readonly DownloadQueue queue = new(Samples.Open);
    private bool shuttingDown;
    private bool allowClose;

    public MainWindow(IDouyinSource source)
    {
        this.source = source;
        libraryService = new LibraryService(source);
        InitializeComponent();
        var area = SystemParameters.WorkArea;
        Width = Math.Min(Width, area.Width);
        Height = Math.Min(Height, area.Height);
        ApplyTheme();
        SystemEvents.UserPreferenceChanged += OnSystemStyleChanged;
        Options.Initialize(settings);
        Options.Browse += ChooseDirectory;
        Options.Demo += LoadSamples;
        Options.Login += StartQrLogin;
        Options.Changed += pagesChanged =>
        {
            ApplyTheme();
            if (pagesChanged) Pages.SelectedItem = settings.Pages;
            SaveSettings();
        };
        Destination.Text = settings.DirectoryPath;
        Transfers.Initialize(queue);
        queue.Changed += CountJobs;
        InitializeLibrary();
        LibraryTab.IsChecked = true;
    }

    private void Navigate(object sender, RoutedEventArgs e)
    {
        Library.Visibility = VisibleWhen(sender == LibraryTab);
        var section = sender == ActiveTab ? 0 : sender == CompleteTab ? 1 : sender == FailedTab ? 2 : -1;
        Transfers.Visibility = VisibleWhen(section >= 0);
        Options.Visibility = VisibleWhen(sender == SettingsTab || sender == HelpTab);
        if (section >= 0) Transfers.ShowSection(section);
        if (Options.IsVisible) Options.ShowHelp(sender == HelpTab);
    }

    private static Visibility VisibleWhen(bool value) => value ? Visibility.Visible : Visibility.Collapsed;

    private void CountJobs()
    {
        static string DisplayCount(int n) => n == 0 ? "" : n.ToString();
        ActiveCount.Text = DisplayCount(queue.Jobs.Count(j => j.IsActive));
        FailedCount.Text = DisplayCount(queue.Jobs.Count(j => j.IsFailed));
        FinishedCount.Text = DisplayCount(queue.Jobs.Count(j => j.IsFinished));
    }

    private void SaveSettings()
    {
        try { settings.Save(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "本次更改已生效，但无法写入本地配置。", "设置", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnSystemStyleChanged(object sender, UserPreferenceChangedEventArgs e) =>
        Dispatcher.InvokeAsync(ApplyTheme, DispatcherPriority.Background);

    private void ApplyTheme()
    {
        bool dark = settings.Theme == "深色";
        if (settings.Theme == "跟随系统")
        {
            try
            {
                dark = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    "AppsUseLightTheme", 1) is 0;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException) { }
        }
        var app = Application.Current;
        if (app is null) return;
        var dictionaries = app.Resources.MergedDictionaries;
        var palette = dark ? "Dark" : "Light";
        var uri = new Uri($"/DouyinParse.App;component/Themes/{palette}.xaml", UriKind.Relative);
        if (dictionaries[0].Source.OriginalString != uri.OriginalString)
            dictionaries[0] = new ResourceDictionary { Source = uri };
    }

    private void PickFolder(object sender, RoutedEventArgs e) => ChooseDirectory();

    private void ChooseDirectory()
    {
        var dialog = new OpenFolderDialog { Title = "选择下载位置" };
        if (Directory.Exists(settings.DirectoryPath)) dialog.InitialDirectory = settings.DirectoryPath;
        if (dialog.ShowDialog(this) != true) return;
        Destination.Text = Options.Folder.Text = settings.DirectoryPath = dialog.FolderName;
        SaveSettings();
    }

    private void StartQrLogin()
    {
        if (parsing is not null)
        {
            Options.SetLoginStatus("请先等待当前解析完成或取消解析，再扫码登录。");
            return;
        }

        var login = new QrLoginWindow { Owner = this };
        if (login.ShowDialog() != true || string.IsNullOrEmpty(login.Cookie))
            return;

        var cookie = login.Cookie!;
        var saved = true;
        try { DouyinSession.Save(cookiePath, cookie); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { saved = false; }

        if (source is DouyinWebSource web)
        {
            try { web.UpdateCookie(cookie); }
            catch (InvalidDataException)
            {
                Options.SetLoginStatus("登录信息无效，请重试扫码登录。");
                return;
            }
            if (!saved)
                Options.SetLoginStatus("登录成功，本次运行已生效，但无法写入 douyin_cookie.txt。");
            else if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DOUYIN_COOKIE")))
                Options.SetLoginStatus("登录成功并已保存，但当前设置了 DOUYIN_COOKIE，重启后仍会优先使用该环境变量。");
            else
                Options.SetLoginStatus("登录成功，Cookie 已保存到 douyin_cookie.txt。");
            if (MessageBoxBar.Visibility == Visibility.Visible && LoginAction.Visibility == Visibility.Visible)
                Notify(saved ? "已登录，请点击“解析链接”重试。" : "本次登录已生效，但未能保存。请重新解析。");
        }
        else
        {
            Options.SetLoginStatus(saved
                ? "登录成功，Cookie 已保存，将在下次启动时生效。"
                : "登录成功，但无法写入 douyin_cookie.txt。");
        }
    }

    private void OpenFolder(object sender, RoutedEventArgs e)
    {
        try
        {
            var folder = Directory.CreateDirectory(settings.DirectoryPath);
            Process.Start(new ProcessStartInfo(folder.FullName) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception or ArgumentException)
        {
            Notify("无法打开保存位置，请更换文件夹。", true);
        }
    }

    private void Shortcuts(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && parsing is not null) parsing.Cancel();
        else if (e.Key == Key.F1) HelpTab.IsChecked = true;
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.L)
        {
            LibraryTab.IsChecked = true;
            Link.Focus();
            Link.SelectAll();
        }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.O && parsing is null)
            ImportFiles(sender, e);
        else return;
        e.Handled = true;
    }

    private void WindowStateChanged(object sender, EventArgs e)
    {
        var maximized = WindowState == WindowState.Maximized;
        Frame.Margin = maximized ? new Thickness(8) : new Thickness(0);
        MaxButton.Content = maximized ? "\uE923" : "\uE922";
        MaxButton.ToolTip = maximized ? "还原" : "最大化";
    }

    private void Minimize(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);
    private void Maximize(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this);
        else SystemCommands.MaximizeWindow(this);
    }
    private void CloseWindow(object sender, RoutedEventArgs e) => Close();

    private async void CheckClose(object? sender, CancelEventArgs e)
    {
        if (allowClose) return;
        if (shuttingDown) { e.Cancel = true; return; }
        if (!queue.Jobs.Any(j => j.IsActive)) return;
        e.Cancel = true;
        if (MessageBox.Show(this, "还有任务未完成，退出将取消这些任务。确定退出吗？",
            "退出 Douyin Parse", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;
        shuttingDown = true;
        IsEnabled = false;
        parsing?.Cancel();
        queue.Dispose();
        // Let cancellation and the transfer's staging-file cleanup complete on the dispatcher.
        await Task.Yield();
        var wait = Stopwatch.StartNew();
        while (queue.Jobs.Any(j => j.IsActive) && wait.Elapsed < TimeSpan.FromSeconds(5))
            await Task.Delay(60);
        allowClose = true;
        Close();
    }

    private void Cleanup(object? sender, EventArgs e)
    {
        SystemEvents.UserPreferenceChanged -= OnSystemStyleChanged;
        parsing?.Cancel();
        queue.Dispose();
        (source as IDisposable)?.Dispose();
    }
}
