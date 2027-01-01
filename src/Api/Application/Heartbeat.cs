using System.Runtime.CompilerServices;

namespace AgenticFaultAssistant.Api.Application;

public static class Heartbeat
{
    /// <summary>Passes all items through and yields null whenever none has arrived for one interval.</summary>
    public static async IAsyncEnumerable<T?> WithHeartbeat<T>(
        this IAsyncEnumerable<T> source, TimeSpan interval, [EnumeratorCancellation] CancellationToken ct) where T : class
    {
        // Stops the source if the consumer leaves early. An enumerator must not be disposed while it is waiting.
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var items = source.GetAsyncEnumerator(stop.Token);
        Task<bool>? next = null;
        try
        {
            while (true)
            {
                next ??= items.MoveNextAsync().AsTask();
                if (await Task.WhenAny(next, Task.Delay(interval, stop.Token)) != next && !ct.IsCancellationRequested)
                {
                    yield return null;
                    continue;
                }
                if (!await next) yield break;
                next = null;
                yield return items.Current;
            }
        }
        finally
        {
            await stop.CancelAsync();
            if (next is not null) await next.ContinueWith(_ => { }, TaskScheduler.Default);
            await items.DisposeAsync();
        }
    }
}
