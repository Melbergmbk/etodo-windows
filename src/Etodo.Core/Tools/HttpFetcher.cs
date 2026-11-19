namespace Etodo.Core.Tools;

public sealed class HttpFetcher : IHttpFetcher
{
    private readonly HttpClient _client;
    private readonly TimeSpan _idle;

    /// `idleTimeout`: bu süre boyunca hiç veri gelmezse indirme bırakılır (Mac'teki URLSession gibi 60 sn).
    public HttpFetcher(HttpMessageHandler? handler = null, TimeSpan? idleTimeout = null)
    {
        _idle = idleTimeout ?? TimeSpan.FromSeconds(60);
        _client = handler is null ? new HttpClient() : new HttpClient(handler);
        _client.DefaultRequestHeaders.UserAgent.ParseAdd("Etodo");
        _client.Timeout = TimeSpan.FromMinutes(10);
    }

    private async Task<HttpResponseMessage> SendAsync(Uri url, CancellationToken ct)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (url.Host == "api.github.com") request.Headers.Accept.ParseAdd("application/vnd.github+json");
        var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!response.IsSuccessStatusCode)
        {
            response.Dispose();
            throw new FetchException((int)response.StatusCode);
        }
        return response;
    }

    public async Task<byte[]> GetBytesAsync(Uri url, CancellationToken ct)
    {
        using var response = await SendAsync(url, ct);
        using var output = new MemoryStream();
        await CopyAsync(response, output, _ => { }, ct);
        return output.ToArray();
    }

    public async Task DownloadAsync(Uri url, string destination, Action<double> progress, CancellationToken ct)
    {
        using var response = await SendAsync(url, ct);
        await using var output = File.Create(destination);
        await CopyAsync(response, output, progress, ct);
        progress(1);
    }

    /// HttpClient.Timeout gövde okumasını kapsamaz; her parça için boşta kalma süresi yeniden başlar.
    private async Task CopyAsync(HttpResponseMessage response, Stream output, Action<double> progress, CancellationToken ct)
    {
        var total = response.Content.Headers.ContentLength;
        await using var input = await response.Content.ReadAsStreamAsync(ct);
        using var idle = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var buffer = new byte[1 << 16];
        long done = 0;
        while (true)
        {
            idle.CancelAfter(_idle);
            var read = await input.ReadAsync(buffer, idle.Token);
            if (read == 0) break;
            await output.WriteAsync(buffer.AsMemory(0, read), ct);
            done += read;
            if (total > 0) progress((double)done / total.Value);
        }
    }
}
