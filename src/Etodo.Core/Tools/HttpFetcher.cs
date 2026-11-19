namespace Etodo.Core.Tools;

public sealed class HttpFetcher : IHttpFetcher
{
    private readonly HttpClient _client;

    public HttpFetcher(HttpMessageHandler? handler = null)
    {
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
        return await response.Content.ReadAsByteArrayAsync(ct);
    }

    public async Task DownloadAsync(Uri url, string destination, Action<double> progress, CancellationToken ct)
    {
        using var response = await SendAsync(url, ct);
        var total = response.Content.Headers.ContentLength;
        await using var input = await response.Content.ReadAsStreamAsync(ct);
        await using var output = File.Create(destination);
        var buffer = new byte[1 << 16];
        long done = 0;
        int read;
        while ((read = await input.ReadAsync(buffer, ct)) > 0)
        {
            await output.WriteAsync(buffer.AsMemory(0, read), ct);
            done += read;
            if (total > 0) progress((double)done / total.Value);
        }
        progress(1);
    }
}
