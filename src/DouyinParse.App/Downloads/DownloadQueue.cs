using System.Collections.ObjectModel;
using System.IO;
using System.Net.Http;

namespace DouyinParse.App;

/// <summary>Owned by the window. All collection and binding changes run on its dispatcher.</summary>
internal sealed class DownloadQueue(Func<string, Stream> openDemo) : IDisposable
{
    private const int Parallelism = 2;
    private readonly HttpClient client = new(new SocketsHttpHandler
    {
        UseCookies = false,
        MaxAutomaticRedirections = 5
    }) { Timeout = TimeSpan.FromSeconds(30) };
    private bool disposed;

    public ObservableCollection<DownloadJob> Jobs { get; } = [];
    public event Action? Changed;

    public void Enqueue(DownloadPlan plan)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (Jobs.Any(j => j.IsActive && j.Plan.WorkId == plan.WorkId &&
            string.Equals(j.Plan.DirectoryPath, plan.DirectoryPath, StringComparison.OrdinalIgnoreCase) &&
            j.Plan.Files.SequenceEqual(plan.Files)))
            return;
        Jobs.Add(new DownloadJob(plan with { Files = plan.Files.ToArray() }));
        Schedule();
    }

    public void Pause(DownloadJob job)
    {
        if (!job.CanPause || !Jobs.Contains(job)) return;
        job.SetState(JobState.Paused);
        Schedule();
    }

    public void Resume(DownloadJob job)
    {
        if (!job.CanResume || !Jobs.Contains(job)) return;
        job.SetState(JobState.Pending);
        Schedule();
    }

    public void Cancel(DownloadJob job)
    {
        if (!job.CanCancel || !Jobs.Contains(job)) return;
        job.SetState(job.Cancellation is null ? JobState.Cancelled : JobState.Stopping);
        job.Cancellation?.Cancel();
        Schedule();
    }

    public void Retry(DownloadJob job)
    {
        if (disposed || !job.CanRetry || !Jobs.Contains(job)) return;
        job.Error = null;
        job.Report(0, "0%");
        job.SetState(JobState.Pending);
        Schedule();
    }

    public void ClearFinished()
    {
        foreach (var job in Jobs.Where(j => j.IsFinished).ToArray())
            Jobs.Remove(job);
        Changed?.Invoke();
    }

    private void Schedule()
    {
        if (disposed) return;
        var free = Parallelism - Jobs.Count(j => j.State is JobState.Running or JobState.Stopping);
        foreach (var job in Jobs.Where(j => j.State == JobState.Pending).Take(free).ToArray())
        {
            // A paused job keeps its open streams, but lends its slot to the next job.
            job.SetState(JobState.Running);
            if (job.Cancellation is null)
                _ = RunAsync(job);
        }
        Changed?.Invoke();
    }

    private async Task RunAsync(DownloadJob job)
    {
        using var cancel = new CancellationTokenSource();
        job.Cancellation = cancel;
        var progress = new Progress<(double Percent, string Text)>(p =>
        {
            if (!disposed && job.Cancellation == cancel && job.State == JobState.Running)
            {
                job.Report(p.Percent, p.Text);
                Changed?.Invoke();
            }
        });
        JobState result;
        try
        {
            var transfer = new MediaTransfer(client, openDemo, job, progress, cancel.Token);
            job.LocalPath = await Task.Run(transfer.SaveAsync, cancel.Token);
            result = JobState.Completed;
        }
        catch (Exception) when (cancel.IsCancellationRequested)
        {
            result = JobState.Cancelled;
        }
        catch (Exception ex)
        {
            job.Error = ex switch
            {
                InvalidDataException => ex.Message,
                UnauthorizedAccessException => "保存目录没有写入权限。",
                OperationCanceledException => "连接或读取超时，请重试。",
                HttpRequestException { StatusCode: { } code } => $"服务器返回 HTTP {(int)code}，请重新解析后再试。",
                HttpRequestException => "网络连接失败，请检查网络后重试。",
                IOException => "写入或传输中断，请检查网络和磁盘空间。",
                _ => "下载失败，请检查保存路径和媒体地址。"
            };
            result = JobState.Failed;
        }
        job.Cancellation = null;
        job.SetState(result);
        Schedule();
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        foreach (var job in Jobs.Where(j => j.CanCancel).ToArray())
            Cancel(job);
        client.Dispose();
    }
}
