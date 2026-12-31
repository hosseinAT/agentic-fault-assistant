using System.Runtime.CompilerServices;
using AgenticFaultAssistant.Api.Domain;

namespace AgenticFaultAssistant.Api.Application;

/// <summary>Joins stored and live events into one gapless, ordered stream.</summary>
public sealed class EventStream(IIncidentRepository repository, IInvestigationEventBus bus)
{
    public async IAsyncEnumerable<InvestigationEvent> ReadAsync(
        Guid incidentId, int after, [EnumeratorCancellation] CancellationToken ct)
    {
        // Subscribing before reading the store means nothing can be lost in between.
        // Events that arrive both ways are removed by their sequence number.
        using var subscription = bus.Subscribe(incidentId);
        var last = after;
        foreach (var stored in await repository.GetEventsAsync(incidentId, after, ct))
        {
            yield return stored;
            last = stored.Sequence;
            if (stored.IsTerminal) yield break;
        }
        // The client may already have seen the final event before it reconnected.
        if (after > 0 && (await repository.GetEventsAsync(incidentId, after - 1, ct)).FirstOrDefault()?.IsTerminal == true)
            yield break;

        await foreach (var live in subscription.ReadAllAsync(ct))
        {
            if (live.Sequence <= last) continue;
            yield return live;
            last = live.Sequence;
            if (live.IsTerminal) yield break;
        }
    }
}
