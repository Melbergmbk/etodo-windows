namespace Etodo.Core.Downloading;

public interface IDownloader
{
    string LastErrorOutput { get; }
    Task<FetchResult> FetchInfoAsync(DownloadRequest r, CancellationToken ct);
    Task<IReadOnlyList<string>> DownloadAsync(DownloadRequest r, Action<DownloadProgress> progress, CancellationToken ct);
}
