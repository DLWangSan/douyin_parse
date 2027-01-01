using System.Windows;
using System.Windows.Controls;

namespace DouyinParse.App;

public partial class PreferencesPane : UserControl
{
    internal static readonly string[] Tiers = ["最高码率", "2160p", "1440p", "1080p", "720p", "540p", "480p", "360p"];
    private Preferences? preferences;
    internal event Action<bool>? Changed;
    internal event Action? Browse;
    internal event Action? Demo;
    internal event Action? Login;

    public PreferencesPane() => InitializeComponent();

    internal void Initialize(Preferences settings)
    {
        Theme.ItemsSource = new[] { "跟随系统", "浅色", "深色" };
        Theme.SelectedItem = settings.Theme;
        if (Theme.SelectedIndex < 0) Theme.SelectedIndex = 0;
        DefaultQuality.ItemsSource = Tiers;
        DefaultQuality.SelectedItem = settings.Quality;
        if (DefaultQuality.SelectedIndex < 0) DefaultQuality.SelectedIndex = 0;
        DefaultPages.ItemsSource = Enumerable.Range(1, 50);
        DefaultPages.SelectedItem = settings.Pages;
        Folder.Text = settings.DirectoryPath;
        preferences = settings;
    }

    internal void ShowHelp(bool help)
    {
        Help.Visibility = help ? Visibility.Visible : Visibility.Collapsed;
        Settings.Visibility = help ? Visibility.Collapsed : Visibility.Visible;
        ((ScrollViewer)Content).ScrollToTop();
    }

    private void UpdateSettings(object sender, SelectionChangedEventArgs e)
    {
        if (preferences is null) return;
        preferences.Theme = (string)Theme.SelectedItem;
        preferences.Quality = (string)DefaultQuality.SelectedItem;
        preferences.Pages = (int)DefaultPages.SelectedItem;
        Changed?.Invoke(sender == DefaultPages);
    }

    internal void SetLoginStatus(string text) => LoginStatus.Text = text;

    internal void SetBusy(bool busy) => LoginButton.IsEnabled = !busy;

    private void ChangeFolder(object sender, RoutedEventArgs e) => Browse?.Invoke();
    private void RunSample(object sender, RoutedEventArgs e) => Demo?.Invoke();
    private void StartLogin(object sender, RoutedEventArgs e) => Login?.Invoke();
}
