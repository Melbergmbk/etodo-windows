using System.Text;
using Etodo.Core.Tools;

namespace Etodo.Core.Tests.Fakes;

public sealed class FakeFetcher : IHttpFetcher
{
    private readonly Dictionary<Uri, byte[]> _files = [];
    private readonly List<Uri> _requested = [];
    public Exception? Failure { get; set; }
    public IReadOnlyList<Uri> Requested { get { lock (_files) return [.. _requested]; } }

    public void Set(string url, byte[] data) { lock (_files) _files[new Uri(url)] = data; }
    public void Set(string url, string text) => Set(url, Encoding.UTF8.GetBytes(text));

    private byte[] Get(Uri url)
    {
        lock (_files)
        {
            _requested.Add(url);
            if (Failure is not null) throw Failure;
            return _files.TryGetValue(url, out var d) ? d : throw new FetchException(404);
        }
    }

    public Task<byte[]> GetBytesAsync(Uri url, CancellationToken ct) => Task.FromResult(Get(url));

    public async Task DownloadAsync(Uri url, string destination, Action<double> progress, CancellationToken ct)
    {
        await File.WriteAllBytesAsync(destination, Get(url), ct);
        progress(1);
    }
}
