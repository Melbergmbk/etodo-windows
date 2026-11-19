using Etodo.Core;
using Etodo.Core.Downloading;

namespace Etodo.Presentation.Tests.Fakes;

public sealed class FakeDownloader : IDownloader
{
    public string LastErrorOutput { get; set; } = "";
    public Func<DownloadRequest, CancellationToken, Task<FetchResult>> Fetch { get; set; } =
        (_, _) => Task.FromResult<FetchResult>(new FetchResult.Media(Samples.Info()));
    public Func<DownloadRequest, Action<DownloadProgress>, CancellationToken, Task<IReadOnlyList<string>>> Download { get; set; } =
        (_, _, _) => Task.FromResult<IReadOnlyList<string>>([]);
    public Func<Browser, Task<bool>>? BeforeCookies { get; set; }
    public List<DownloadRequest> Fetched { get; } = [];
    public List<DownloadRequest> Downloaded { get; } = [];

    public Task<FetchResult> FetchInfoAsync(DownloadRequest r, CancellationToken ct) { lock (Fetched) Fetched.Add(r); return Fetch(r, ct); }

    public Task<IReadOnlyList<string>> DownloadAsync(DownloadRequest r, Action<DownloadProgress> progress, CancellationToken ct)
    {
        lock (Downloaded) Downloaded.Add(r);
        return Download(r, progress, ct);
    }

    /// Gerçek indirici gibi: iptal edilince "İndirme iptal edildi" hatası.
    public static async Task Hang(CancellationToken ct)
    {
        try { await Task.Delay(Timeout.Infinite, ct); }
        catch (OperationCanceledException) { throw new UserFacingException(new UserFacingError(ErrorKind.Cancelled)); }
    }
}
