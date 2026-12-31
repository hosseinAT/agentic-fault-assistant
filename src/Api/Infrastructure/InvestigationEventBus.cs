using System.Collections.Concurrent;
using System.Threading.Channels;
using AgenticFaultAssistant.Api.Application;
using AgenticFaultAssistant.Api.Domain;

namespace AgenticFaultAssistant.Api.Infrastructure;

/// <summary>
/// In-process fan-out with one bounded buffer per subscriber. A subscriber that falls too far
/// behind is disconnected instead of slowing down the investigation. It can reconnect with
/// Last-Event-ID and receives what it missed from the store.
/// </summary>
public sealed class InvestigationEventBus(int capacity = 256) : IInvestigationEventBus
{
    private readonly ConcurrentDictionary<Subscription, byte> _subscriptions = new();

    public int SubscriberCount => _subscriptions.Count;

    public void Publish(InvestigationEvent investigationEvent)
    {
        foreach (var subscription in _subscriptions.Keys)
            if (subscription.IncidentId == investigationEvent.IncidentId && !subscription.Writer.TryWrite(investigationEvent))
                subscription.Dispose();
    }

    public IEventSubscription Subscribe(Guid incidentId)
    {
        var subscription = new Subscription(this, incidentId, capacity);
        _subscriptions.TryAdd(subscription, 0);
        return subscription;
    }

    private sealed class Subscription(InvestigationEventBus bus, Guid incidentId, int capacity) : IEventSubscription
    {
        private readonly Channel<InvestigationEvent> _channel =
            Channel.CreateBounded<InvestigationEvent>(new BoundedChannelOptions(capacity) { SingleReader = true });

        public Guid IncidentId { get; } = incidentId;
        public ChannelWriter<InvestigationEvent> Writer => _channel.Writer;

        public IAsyncEnumerable<InvestigationEvent> ReadAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);

        public void Dispose()
        {
            bus._subscriptions.TryRemove(this, out _);
            _channel.Writer.TryComplete();
        }
    }
}
