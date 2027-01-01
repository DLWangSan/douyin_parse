using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace DouyinParse.App;

public partial class TransfersPane : UserControl
{
    private DownloadQueue? queue;
    private ListCollectionView? view;
    private int section;

    public TransfersPane() => InitializeComponent();

    internal void Initialize(DownloadQueue queue)
    {
        if (this.queue is not null) this.queue.Changed -= RefreshJobs;
        this.queue = queue;
        view = new ListCollectionView(queue.Jobs) { Filter = item => Matches((DownloadJob)item) };
        Rows.ItemsSource = view;
        queue.Changed += RefreshJobs;
        ShowSection(section);
    }

    internal void ShowSection(int section)
    {
        (Heading.Text, DetailHeader.Text, EmptyIcon.Text, EmptyTitle.Text, EmptyHint.Text) = section switch
        {
            0 => ("下载队列", "进度", "\uE896", "暂无下载任务", "选择解析结果中的作品并开始下载，即可在这里查看进度。"),
            1 => ("已完成", "保存位置", "\uE73E", "还没有已完成的下载", "下载完成后，可以在这里打开文件所在的文件夹。"),
            2 => ("未完成", "原因", "\uE72C", "没有未完成的下载", "下载失败或已取消的任务会显示在这里，可重新尝试。"),
            _ => throw new ArgumentOutOfRangeException(nameof(section))
        };
        this.section = section;
        PauseAll.Visibility = ResumeAll.Visibility = section == 0 ? Visibility.Visible : Visibility.Collapsed;
        ClearRecords.Visibility = section == 1 ? Visibility.Visible : Visibility.Collapsed;
        RetryAll.Visibility = section == 2 ? Visibility.Visible : Visibility.Collapsed;
        view?.Refresh();
        RefreshJobs();
        if (view is { Count: > 0 }) Rows.ScrollIntoView(view.GetItemAt(0));
    }

    private bool Matches(DownloadJob job) => section switch
    {
        0 => job.IsActive,
        1 => job.IsFinished,
        _ => job.IsFailed
    };

    private void RefreshJobs()
    {
        if (queue is null || view is null) return;
        // Progress notifications update rows via binding. Refresh only when membership changes.
        if (!view.Cast<DownloadJob>().SequenceEqual(queue.Jobs.Where(Matches)))
            view.Refresh();
        var empty = view.Count == 0;
        EmptyState.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        Table.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        CountLabel.Text = empty ? "" : $"{view.Count} 项";
        PauseAll.IsEnabled = queue.Jobs.Any(j => j.CanPause);
        ResumeAll.IsEnabled = queue.Jobs.Any(j => j.CanResume);
        RetryAll.IsEnabled = ClearRecords.IsEnabled = !empty;
    }

    private void PauseAll_Click(object sender, RoutedEventArgs e)
    {
        if (queue is null) return;
        // Pause the waiting jobs first, so freeing a slot won't start another transfer.
        foreach (var job in queue.Jobs.Where(j => j.CanPause).OrderBy(j => j.State).ToArray())
            queue.Pause(job);
    }

    private void ResumeAll_Click(object sender, RoutedEventArgs e)
    {
        if (queue is null) return;
        foreach (var job in queue.Jobs.Where(j => j.CanResume).ToArray())
            queue.Resume(job);
    }

    private void RetryAll_Click(object sender, RoutedEventArgs e)
    {
        if (queue is null) return;
        foreach (var job in queue.Jobs.Where(j => j.CanRetry).ToArray())
            queue.Retry(job);
    }

    private void ClearRecords_Click(object sender, RoutedEventArgs e) => queue?.ClearFinished();
    private void Pause_Click(object sender, RoutedEventArgs e) => queue?.Pause(Job(sender));
    private void Resume_Click(object sender, RoutedEventArgs e) => queue?.Resume(Job(sender));
    private void Cancel_Click(object sender, RoutedEventArgs e) => queue?.Cancel(Job(sender));
    private void Retry_Click(object sender, RoutedEventArgs e) => queue?.Retry(Job(sender));
    private static DownloadJob Job(object sender) => (DownloadJob)((Button)sender).DataContext;

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        var job = Job(sender);
        var folder = job.Plan.IsAlbum ? job.LocalPath : Path.GetDirectoryName(job.LocalPath);
        if (!Directory.Exists(folder))
        {
            MessageBox.Show("找不到保存目录，文件夹可能已被移动或删除。", "打开文件夹", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            Process.Start(new ProcessStartInfo(explorer) { UseShellExecute = false, ArgumentList = { folder } })?.Dispose();
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            MessageBox.Show($"无法打开文件夹，请在文件资源管理器中查看。\n{folder}", "打开文件夹", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
