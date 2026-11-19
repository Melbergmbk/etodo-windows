namespace Etodo.Core.Tools;

public interface IHttpFetcher
{
    Task<byte[]> GetBytesAsync(Uri url, CancellationToken ct);
    Task DownloadAsync(Uri url, string destination, Action<double> progress, CancellationToken ct);
}

public sealed class FetchException(int status) : Exception($"HTTP {status}")
{
    public int Status { get; } = status;
}
