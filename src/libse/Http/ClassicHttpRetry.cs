using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Nikse.SubtitleEdit.Core.Http
{
    public static class ClassicHttpRetry
    {
        private sealed class RetryScope : IDisposable
        {
            private readonly RetryScope _previous;
            public readonly int Count;
            public readonly int DelaySeconds;
            public readonly IProgress<TimeSpan> Progress;

            public RetryScope(int count, int delaySeconds, IProgress<TimeSpan> progress)
            {
                _previous = Current.Value;
                Count = count;
                DelaySeconds = delaySeconds;
                Progress = progress;
                Current.Value = this;
            }

            public void Dispose() => Current.Value = _previous;
        }

        private static readonly AsyncLocal<RetryScope> Current = new AsyncLocal<RetryScope>();

        public static IDisposable Configure(int count, int delaySeconds, IProgress<TimeSpan> progress = null)
            => new RetryScope(count, delaySeconds, progress);

        public static async Task<HttpResponseMessage> PostAsync(HttpClient client, string path, HttpContent content, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var bytes = await content.ReadAsByteArrayAsync().ConfigureAwait(false);
            return await SendAsync(async cancel =>
            {
                using var copy = new ByteArrayContent(bytes);
                foreach (var header in content.Headers)
                {
                    copy.Headers.TryAddWithoutValidation(header.Key, header.Value);
                }

                return await client.PostAsync(path, copy, cancel).ConfigureAwait(false);
            }, token).ConfigureAwait(false);
        }

        public static async Task<HttpResponseMessage> SendAsync(
            Func<CancellationToken, Task<HttpResponseMessage>> send, CancellationToken token)
        {
            var policy = Current.Value;
            var maximumRetries = policy?.Count ?? 5;
            var maximumDelay = policy?.DelaySeconds ?? 60;
            for (var attempt = 0; ; attempt++)
            {
                token.ThrowIfCancellationRequested();
                TimeSpan? retryDelay = null;
                try
                {
                    var response = await send(token).ConfigureAwait(false);
                    var status = (int)response.StatusCode;
                    if (attempt >= maximumRetries || (status != 429 && status != 503 && status != 502 && status != 504 && status != 408))
                    {
                        return response;
                    }

                    var retryAfter = response.Headers.RetryAfter;
                    retryDelay = retryAfter?.Delta ?? (retryAfter?.Date - DateTimeOffset.UtcNow);
                    response.Dispose();
                }
                catch (Exception ex) when (attempt < maximumRetries && !token.IsCancellationRequested &&
                                           (ex is HttpRequestException || ex is OperationCanceledException))
                {
                    // A request-level failure may be retried. Cancellation from the caller always wins.
                }

                var delay = retryDelay ?? TimeSpan.FromSeconds(Math.Min(maximumDelay, 5 * Math.Pow(3, attempt)));
                delay = TimeSpan.FromMilliseconds(Math.Max(0, Math.Min(TimeSpan.FromHours(1).TotalMilliseconds, delay.TotalMilliseconds)));
                policy?.Progress?.Report(delay);
                await Task.Delay(delay, token).ConfigureAwait(false);
            }
        }
    }
}
