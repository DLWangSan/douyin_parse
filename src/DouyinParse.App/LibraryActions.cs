using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using Microsoft.Win32;

namespace DouyinParse.App;

public partial class MainWindow
{
    private readonly ObservableCollection<LibraryItem> items = [];
    private ListCollectionView resultsView = null!;
    private CancellationTokenSource? parsing;
    private bool bulkChange;

    private void InitializeLibrary()
    {
        Pages.ItemsSource = Enumerable.Range(1, 50);
        Pages.SelectedItem = settings.Pages;
        resultsView = new ListCollectionView(items)
        {
            Filter = obj => KindFilter.SelectedIndex switch
            {
                1 => !((LibraryItem)obj).IsAlbum,
                2 => ((LibraryItem)obj).IsAlbum,
                _ => true
            }
        };
        Works.ItemsSource = resultsView;
        KindFilter.ItemsSource = new[] { "全部类型", "视频", "图集" };
        KindFilter.SelectedIndex = 0;
        QualityFilter.ItemsSource = PreferencesPane.Tiers;
        QualityFilter.SelectedIndex = 0;
        UpdateSelection();
    }

    private void LinkChanged(object sender, TextChangedEventArgs e)
    {
        var empty = Link.Text.Length == 0;
        Placeholder.Visibility = VisibleWhen(empty);
        ClearLink.Visibility = VisibleWhen(!empty);
    }

    private void Paste(object sender, RoutedEventArgs e)
    {
        try { Link.Text = Clipboard.GetText().Trim().ReplaceLineEndings(" "); Link.Focus(); Link.SelectAll(); }
        catch (ExternalException) { Notify("无法读取剪贴板，请重试。", true); }
    }

    private void ClearInput(object sender, RoutedEventArgs e) { Link.Clear(); Link.Focus(); }

    private void SubmitOnEnter(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || parsing is not null) return;
        e.Handled = true;
        ParseOrCancel(sender, e);
    }

    private void Notify(string text, bool error = false, bool offerLogin = false)
    {
        MessageBoxBar.Visibility = Visibility.Visible;
        LoginAction.Visibility = VisibleWhen(offerLogin);
        MessageBoxBar.SetResourceReference(Border.BackgroundProperty, error ? "ErrorBG" : "TintLight");
        MessageIcon.Text = error ? "\uE7BA" : "\uE73E";
        MessageIcon.SetResourceReference(TextBlock.ForegroundProperty, error ? "Error" : "Accent");
        Message.Text = text;
    }

    private void HideMessage(object sender, RoutedEventArgs e) => MessageBoxBar.Visibility = Visibility.Collapsed;

    private void LoginFromLibrary(object sender, RoutedEventArgs e) => StartQrLogin();

    private void ResetItems(bool samples = false)
    {
        foreach (var item in items) item.PropertyChanged -= ItemChanged;
        items.Clear();
        KindFilter.SelectedIndex = 0;
        QualityFilter.SelectedItem = settings.Quality;
        if (QualityFilter.SelectedIndex < 0) QualityFilter.SelectedIndex = 0;
        SampleBadge.Visibility = VisibleWhen(samples);
        MessageBoxBar.Visibility = Visibility.Collapsed;
        UpdateSelection();
    }

    private void ClearItems(object sender, RoutedEventArgs e) => ResetItems();

    private void AddItem(LibraryItem item)
    {
        ApplyQuality(item);
        item.PropertyChanged += ItemChanged;
        items.Add(item);
    }

    private void LoadSamples()
    {
        LibraryTab.IsChecked = true;
        if (parsing is not null) return;
        try
        {
            var samples = Samples.Load();
            ResetItems(true);
            foreach (var sample in samples) AddItem(sample);
            UpdateSelection();
        }
        catch (InvalidDataException ex) { Notify(ex.Message, true); }
    }

    private void ShowSamples(object sender, RoutedEventArgs e) => LoadSamples();

    private void SetBusy(bool busy)
    {
        ClearButton.IsEnabled = ImportButton.IsEnabled = AuthorMode.IsEnabled = Pages.IsEnabled = !busy;
        Options.SetBusy(busy);
        Link.IsReadOnly = busy;
        ClearLink.IsEnabled = PasteButton.IsEnabled = !busy;
        Busy.Visibility = VisibleWhen(busy);
        ParseLabel.Text = busy ? "取消解析" : "解析链接";
        ParseGlyph.Text = busy ? "\uE711" : "\uE721";
        SampleButton.Visibility = VisibleWhen(!busy);
        EmptyTitle.Text = busy ? "正在读取作品" : "从一条链接开始";
        EmptyDetail.Text = busy ? "按 Esc 可停止解析" : "支持视频、图集和作者主页，也可拖入 JSON 文件";
        UpdateSelection();
    }

    private async void ParseOrCancel(object sender, RoutedEventArgs e)
    {
        if (parsing is not null) { parsing.Cancel(); return; }
        var input = Link.Text.Trim();
        if (input.Length == 0) { Link.Focus(); Notify("请先粘贴分享文本、作品链接或作者主页。", true); return; }
        var pageCount = (int)Pages.SelectedItem;
        var author = AuthorMode.IsChecked == true;
        await LoadItemsAsync(async (receive, ct) =>
        {
            await foreach (var item in libraryService.LoadLinkAsync(input, author, pageCount, ct))
                receive(item);
        });
    }

    // Keep the previous list on a failed request. Replace it only after obtaining the first new item.
    private async Task LoadItemsAsync(Func<Action<LibraryItem>, CancellationToken, Task> load)
    {
        if (parsing is not null) return;
        using var cancel = new CancellationTokenSource();
        parsing = cancel;
        var count = 0;
        MessageBoxBar.Visibility = Visibility.Collapsed;
        SetBusy(true);
        try
        {
            await load(item =>
            {
                if (count++ == 0) ResetItems();
                AddItem(item);
                if (count == 1 || count % 10 == 0) UpdateSelection();
            }, cancel.Token);
            if (count == 1) items[0].Selected = true;
        }
        catch (OperationCanceledException) { Notify($"已停止，本次读取 {count} 个作品。"); }
        catch (LoginRequiredException ex)
        {
            Notify(ex.Message, error: true, offerLogin: true);
            Options.SetLoginStatus("未登录，请扫码登录。");
        }
        catch (Exception ex)
        {
            var text = ex switch
            {
                InvalidDataException when ex.Message.Contains("HTTP 403", StringComparison.Ordinal) =>
                    "平台拒绝了在线请求（HTTP 403）。请确认当前账号可访问该作品或主页，也可以导入本地 JSON。",
                InvalidDataException => ex.Message,
                JsonException => "JSON 格式无效，请检查文件。",
                IOException or UnauthorizedAccessException => "无法读取文件，请确认文件存在且可访问。",
                ArgumentException => "未识别到抖音链接，请检查输入内容。",
                _ => "解析失败，请检查链接或文件内容。"
            };
            Notify(text, true);
        }
        finally
        {
            parsing = null;
            SetBusy(false);
        }
    }

    private void ImportFiles(object sender, RoutedEventArgs e)
    {
        if (parsing is not null) return;
        var dialog = new OpenFileDialog { Title = "导入作品", Filter = "作品 JSON 文件|*.json", Multiselect = true };
        if (dialog.ShowDialog(this) == true) Import(dialog.FileNames);
    }

    private void DragFiles(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        e.Effects = parsing is null ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void DropFiles(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths) return;
        e.Handled = true;
        if (parsing is null) Import(paths);
    }

    private async void Import(string[] files)
    {
        LibraryTab.IsChecked = true;
        await LoadItemsAsync(async (receive, ct) =>
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var file in files)
            {
                if (!file.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("仅支持导入 JSON 文件。");
                await using var stream = File.OpenRead(file);
                if (stream.Length > 32 * 1024 * 1024)
                    throw new InvalidDataException("单个 JSON 文件不得超过 32 MiB。");
                using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
                var entries = await Task.Run(() => LibraryService.ReadJson(doc.RootElement), ct);
                foreach (var item in entries)
                {
                    ct.ThrowIfCancellationRequested();
                    if (item.Id.Length == 0 || seen.Add(item.Id)) receive(item);
                }
            }
        });
    }

    private void ApplyQuality(LibraryItem item)
    {
        var tier = QualityFilter.SelectedItem as string;
        item.Chosen = item.Options.FirstOrDefault(o => o.Ratio == tier) ?? item.Options[0];
    }

    private void BulkQuality(object sender, SelectionChangedEventArgs e)
    {
        foreach (LibraryItem item in resultsView) ApplyQuality(item);
    }

    private void FilterChanged(object sender, SelectionChangedEventArgs e)
    {
        resultsView.Refresh();
        UpdateSelection();
    }

    private void AlignHeader(object sender, ScrollChangedEventArgs e)
    {
        if (e.OriginalSource is ScrollViewer viewer && viewer.TemplatedParent == Works && e.ViewportWidth > 25)
            WorkHeader.Width = e.ViewportWidth - WorkHeader.Margin.Left - WorkHeader.Margin.Right;
    }

    private void ItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!bulkChange && e.PropertyName == nameof(LibraryItem.Selected)) UpdateSelection();
    }

    private void ToggleAll(object sender, RoutedEventArgs e)
    {
        bulkChange = true;
        foreach (LibraryItem item in resultsView) item.Selected = SelectAll.IsChecked == true;
        bulkChange = false;
        UpdateSelection();
    }

    private void ToggleRow(object sender, MouseButtonEventArgs e)
    {
        var item = (LibraryItem)((FrameworkElement)sender).DataContext;
        item.Selected = !item.Selected;
    }

    private void UpdateSelection()
    {
        var n = resultsView.Count;
        var selected = resultsView.Cast<LibraryItem>().Count(item => item.Selected);
        ResultCount.Text = $"{n} 个作品";
        NoMatch.Visibility = VisibleWhen(n == 0);
        Results.Visibility = ClearButton.Visibility = VisibleWhen(items.Count > 0);
        Welcome.Visibility = VisibleWhen(items.Count == 0);
        SelectAll.IsChecked = selected == 0 ? false : selected == n ? true : null;
        SelectAll.IsEnabled = n > 0;
        SelectedCount.Text = items.Count == 0 ? "" : $"已选择 {selected} 项";
        DownloadButton.IsEnabled = selected > 0 && parsing is null;
    }

    private void ItemActions(object sender, RoutedEventArgs e)
    {
        var target = (Button)sender;
        var item = (LibraryItem)target.DataContext;
        var menu = new ContextMenu { PlacementTarget = target };
        void Add(string title, Action onClick)
        {
            var option = new MenuItem { Header = title };
            option.Click += (_, _) => onClick();
            menu.Items.Add(option);
        }

        void Copy(string text)
        {
            try { Clipboard.SetText(text); Notify("已复制到剪贴板。"); }
            catch (ExternalException) { Notify("无法访问剪贴板，请重试。", true); }
        }

        Add("下载此作品", () => Enqueue([item]));
        Add("复制文案", () => Copy(item.Title));
        if (item.Id.Length > 0 && item.Id.All(char.IsAsciiDigit))
            Add("复制作品链接", () => Copy($"https://www.douyin.com/{(item.IsAlbum ? "note" : "video")}/{item.Id}"));
        if (item.AuthorUrl is { } url && parsing is null)
            Add("解析作者主页", () => { Link.Text = url; ParseOrCancel(sender, e); });
        menu.IsOpen = true;
    }

    private void StartDownload(object sender, RoutedEventArgs e) =>
        Enqueue(resultsView.Cast<LibraryItem>().Where(i => i.Selected).ToArray());

    private void Enqueue(IEnumerable<LibraryItem> selected)
    {
        var before = queue.Jobs.Count;
        foreach (var item in selected)
        {
            var plan = new DownloadPlan(item.Title, item.Id, settings.DirectoryPath,
                item.Chosen.Files, item.IsAlbum, item.Chosen.Ratio, $"{item.Kind} · {item.Summary}");
            queue.Enqueue(plan);
        }
        var added = queue.Jobs.Count - before;
        Notify(added == 0 ? "选中的作品已在下载队列中。" : $"已添加 {added} 个下载任务，请在下载管理中查看进度。");
    }
}
