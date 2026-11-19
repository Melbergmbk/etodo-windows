using System.Diagnostics;
using System.Net;
using Etodo.Core.Tools;

namespace Etodo.Core.Tests.Tools;

public class HttpFetcherTests
{
    /// Biraz veri verip sonra hiç cevap vermeyen bağlantı (yarıda kopan Wi-Fi).
    private sealed class StallingStream : Stream
    {
        private bool _sent;
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        {
            if (!_sent) { _sent = true; buffer.Span[0] = 1; return 1; }
            await Task.Delay(Timeout.Infinite, ct);
            return 0;
        }
        public override Task<int> ReadAsync(byte[] b, int o, int c, CancellationToken ct) => ReadAsync(b.AsMemory(o, c), ct).AsTask();
        public override int Read(byte[] b, int o, int c) => throw new NotSupportedException();
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => 0; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long o, SeekOrigin s) => throw new NotSupportedException();
        public override void SetLength(long v) => throw new NotSupportedException();
        public override void Write(byte[] b, int o, int c) => throw new NotSupportedException();
    }

    private sealed class StallingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new StallingStream()) });
    }

    private static readonly Uri Url = new("https://dl.test/ffmpeg.zip");

    [Fact]
    public async Task StalledDownloadGivesUp()
    {
        var f = new HttpFetcher(new StallingHandler(), idleTimeout: TimeSpan.FromMilliseconds(300));
        var file = Path.Combine(Path.GetTempPath(), $"etodo-http-{Guid.NewGuid():N}");
        var sw = Stopwatch.StartNew();
        var t = f.DownloadAsync(Url, file, _ => { }, CancellationToken.None);
        Assert.Same(t, await Task.WhenAny(t, Task.Delay(5000)));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => t);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task StalledGetBytesGivesUp()
    {
        var f = new HttpFetcher(new StallingHandler(), idleTimeout: TimeSpan.FromMilliseconds(300));
        var t = f.GetBytesAsync(Url, CancellationToken.None);
        Assert.Same(t, await Task.WhenAny(t, Task.Delay(5000)));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => t);
    }
}
