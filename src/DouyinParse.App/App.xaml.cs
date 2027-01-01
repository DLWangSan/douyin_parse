using System.Windows;
using DouyinParse.Core;
using DouyinParse.Infrastructure;

namespace DouyinParse.App;

public partial class App : Application
{
    // Composition root: a custom source can replace the default without changing the UI.
    private static IDouyinSource CreateSource() => new DouyinWebSource();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var window = new MainWindow(CreateSource());
        MainWindow = window;
        window.Show();
    }
}
