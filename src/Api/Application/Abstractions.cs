using System.Text.Json;
using AgenticFaultAssistant.Api.Domain;

namespace AgenticFaultAssistant.Api.Application;

public interface IIncidentRepository
{
    Task AddAsync(Incident incident, CancellationToken ct);
    Task<Incident?> GetAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<Incident>> ListAsync(string? machineId, int limit, CancellationToken ct);
    Task<IReadOnlyList<Guid>> ListUnfinishedAsync(CancellationToken ct);
    Task<Statistics> GetStatisticsAsync(CancellationToken ct);
    Task SaveAsync(CancellationToken ct);

    /// <summary>Stores the event together with all pending changes to tracked incidents.</summary>
    Task AddEventAsync(InvestigationEvent investigationEvent, CancellationToken ct);
    Task<IReadOnlyList<InvestigationEvent>> GetEventsAsync(Guid incidentId, int after, CancellationToken ct);
    /// <summary>Returns 0 if there are no events yet.</summary>
    Task<int> GetLastSequenceAsync(Guid incidentId, CancellationToken ct);
}

public sealed record AgentEvent(string Type, string Message, JsonElement Data);

public interface IInvestigationGateway
{
    IAsyncEnumerable<AgentEvent> InvestigateAsync(Incident incident, CancellationToken ct);
}

/// <summary>The agent could not be reached or broke its contract.</summary>
public sealed class AgentUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

public interface IInvestigationEventBus
{
    void Publish(InvestigationEvent investigationEvent);
    IEventSubscription Subscribe(Guid incidentId);
}

public interface IEventSubscription : IDisposable
{
    IAsyncEnumerable<InvestigationEvent> ReadAllAsync(CancellationToken ct);
}

public interface IInvestigationQueue
{
    void Enqueue(Guid incidentId);
    IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken ct);
}

public sealed record Statistics(int Total, int Completed, int Failed, int Inconclusive, int Confirmed, int ConfirmedCorrect);
