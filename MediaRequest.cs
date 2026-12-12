using System;
using System.Threading;
using System.Threading.Tasks;

namespace Kiyan;

internal static class MediaRequest
{
    // Windows iptali hemen kabul etmese de sonraki yenilemeyi engelleme.
    internal static async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> start, TimeSpan timeout, CancellationToken stop = default)
    {
        stop.ThrowIfCancellationRequested();
        using var cancellation = new CancellationTokenSource();
        var pending = start(cancellation.Token);
        try { return await pending.WaitAsync(timeout, stop); }
        catch (Exception error) when (error is TimeoutException || error is OperationCanceledException && stop.IsCancellationRequested)
        {
            _ = DisposeLateResultAsync(pending);
            try { cancellation.Cancel(); }
            catch (AggregateException) { /* İptal reddedilse de zaman aşımını bildir. */ }
            throw;
        }
    }

    private static async Task DisposeLateResultAsync<T>(Task<T> pending)
    {
        try
        {
            if (await pending is IDisposable resource) resource.Dispose();
        }
        catch (Exception) { /* Zaman aşımından sonra gelen iptal veya hata. */ }
    }
}
