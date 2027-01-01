using System.ComponentModel;

namespace DouyinParse.App;

internal sealed record DownloadFile(string Url, string Extension);
internal sealed record DownloadPlan(string Title, string WorkId, string DirectoryPath,
    IReadOnlyList<DownloadFile> Files, bool IsAlbum, string Quality, string? Description = null);

internal enum JobState { Pending, Running, Paused, Stopping, Cancelled, Failed, Completed }

internal sealed class DownloadJob(DownloadPlan plan) : INotifyPropertyChanged
{
    internal DownloadPlan Plan { get; } = plan;
    internal JobState State { get; private set; } = JobState.Pending;
    internal CancellationTokenSource? Cancellation { get; set; }

    // Only this gate crosses the UI / transfer thread boundary. Pause never blocks a thread.
    private volatile TaskCompletionSource? gate;

    public string Title => Plan.Title;
    public string Quality => Plan.Description ?? Plan.Quality;
    public string? LocalPath { get; internal set; }
    public string? Error { get; internal set; }
    public double Progress { get; private set; }
    public string ProgressText { get; private set; } = "0%";
    public bool IsFinished => State == JobState.Completed;
    public bool IsFailed => State is JobState.Cancelled or JobState.Failed;
    public bool IsActive => !IsFinished && !IsFailed;
    public bool CanPause => State is JobState.Pending or JobState.Running;
    public bool CanResume => State == JobState.Paused;
    public bool CanCancel => CanPause || CanResume;
    public bool CanRetry => IsFailed;
    public string Status => State switch
    {
        JobState.Pending => "等待中",
        JobState.Running => "下载中",
        JobState.Paused => "已暂停",
        JobState.Stopping => "取消中",
        JobState.Cancelled => "已取消",
        JobState.Failed => "下载失败",
        JobState.Completed => "已完成",
        _ => throw new InvalidOperationException()
    };

    public event PropertyChangedEventHandler? PropertyChanged;

    internal void SetState(JobState state)
    {
        State = state;
        if (state == JobState.Paused)
            gate ??= new(TaskCreationOptions.RunContinuationsAsynchronously);
        if (state == JobState.Running || !IsActive)
        {
            var previous = gate;
            gate = null;
            previous?.TrySetResult();
        }
        if (IsFinished)
            Report(100, "100%");
        else
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }

    internal void Report(double progress, string text)
    {
        Progress = progress;
        ProgressText = text;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }

    internal async ValueTask CheckpointAsync(CancellationToken token)
    {
        while (gate is { } paused)
            await paused.Task.WaitAsync(token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
    }
}
