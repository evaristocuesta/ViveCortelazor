using System.Collections.Concurrent;
using System.Net;

namespace ViveCortelazor.Tests.Infrastructure;

public sealed record HttpResult(
    int StatusCode,
    string? Error = null,
    string? ContentType = null,
    byte[]? ContentPrefix = null);

public sealed class SharedHttpClient : IAsyncDisposable
{
    private readonly HttpClient _client;
    private readonly ConcurrentDictionary<string, Task<HttpResult>> _cache = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _hostSemaphores = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _semaphore;
    private int _requestCount;

    public SharedHttpClient(int maxConcurrency = 4)
    {
        _semaphore = new SemaphoreSlim(maxConcurrency, maxConcurrency);
        _client = new HttpClient(new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            AutomaticDecompression = DecompressionMethods.All
        })
        {
            Timeout = TimeSpan.FromSeconds(20)
        };
        _client.DefaultRequestHeaders.UserAgent.ParseAdd("ViveCortelazorTests/1.0");
    }

    public int RequestCount => Volatile.Read(ref _requestCount);

    public Task<HttpResult> GetAsync(string url)
    {
        if (_cache.TryGetValue(url, out Task<HttpResult>? existing))
        {
            return existing;
        }

        var completion = new TaskCompletionSource<HttpResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<HttpResult> actual = _cache.GetOrAdd(url, completion.Task);

        if (ReferenceEquals(actual, completion.Task))
        {
            _ = FetchAsync(url, completion);
        }

        return actual;
    }

    private async Task FetchAsync(string url, TaskCompletionSource<HttpResult> completion)
    {
        string host = Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) ? uri.Host : url;
        SemaphoreSlim hostSemaphore = _hostSemaphores.GetOrAdd(host, _ => new SemaphoreSlim(1, 1));

        await hostSemaphore.WaitAsync();
        try
        {
            await _semaphore.WaitAsync();
            try
            {
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    try
                    {
                        Interlocked.Increment(ref _requestCount);
                        using HttpResponseMessage response = await _client.GetAsync(url);
                        int status = (int)response.StatusCode;

                        if ((status >= 500 || status == 429) && attempt == 0)
                        {
                            await Task.Delay(status == 429 ? 1000 : 500);
                            continue;
                        }

                        byte[]? contentPrefix = null;
                        if (status >= 200 && status < 300)
                        {
                            await using Stream stream = await response.Content.ReadAsStreamAsync();
                            byte[] buffer = new byte[64];
                            int bytesRead = await stream.ReadAsync(buffer);
                            if (bytesRead > 0)
                            {
                                contentPrefix = buffer[..bytesRead];
                            }
                        }

                        completion.SetResult(new HttpResult(
                            status,
                            ContentType: response.Content.Headers.ContentType?.MediaType,
                            ContentPrefix: contentPrefix));
                        return;
                    }
                    catch (Exception) when (attempt == 0)
                    {
                        await Task.Delay(500);
                    }
                    catch (Exception ex)
                    {
                        completion.TrySetResult(new HttpResult(0, ex.Message));
                        return;
                    }
                }
            }
            finally
            {
                _semaphore.Release();
            }
        }
        finally
        {
            hostSemaphore.Release();
        }
    }

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        _semaphore.Dispose();
        foreach (SemaphoreSlim hostSemaphore in _hostSemaphores.Values)
        {
            hostSemaphore.Dispose();
        }

        return ValueTask.CompletedTask;
    }
}
