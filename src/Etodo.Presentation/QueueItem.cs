using CommunityToolkit.Mvvm.ComponentModel;
using Etodo.Core;

namespace Etodo.Presentation;

public enum QueueState { Queued, Running, Failed }

/// İndirmeler listesindeki bekleyen, süren ya da olmayan iş. Bitenler `DownloadRecord` olarak geçmişe geçer.
public sealed class QueueItem(string title, string detail, string link, DownloadRequest request) : ObservableObject
{
    public Guid Id { get; } = Guid.NewGuid();
    public string Title { get; } = title;
    public string Detail { get; } = detail;
    public string Link { get; } = link;
    public DownloadRequest Request { get; internal set; } = request;
    public QueueState State { get; internal set => SetProperty(ref field, value); } = QueueState.Queued;
    public ShownError? Failure { get; internal set => SetProperty(ref field, value); }
}

public abstract record DownloadPhase
{
    public static readonly DownloadPhase Idle = new IdlePhase();
    /// İlk ilerleme bilgisi gelmeden önce (gallery-dl hiç ilerleme vermez).
    public static readonly DownloadPhase Starting = new StartingPhase();
    /// İkinci akış (ses), birleştirme ya da MP3 dönüştürme: yüzde gerileyip kafa karıştırmasın diye belirsiz gösterilir.
    public static readonly DownloadPhase Finishing = new FinishingPhase();

    public sealed record IdlePhase : DownloadPhase;
    public sealed record StartingPhase : DownloadPhase;
    public sealed record FinishingPhase : DownloadPhase;
    public sealed record Downloading(double Fraction, double? BytesPerSecond, double? EtaSeconds) : DownloadPhase;
}
