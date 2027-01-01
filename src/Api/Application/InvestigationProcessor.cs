using System.Text.Json;
using AgenticFaultAssistant.Api.Domain;

namespace AgenticFaultAssistant.Api.Application;

/// <summary>Runs one investigation and records every step before it is published. Use one instance per incident.</summary>
public sealed class InvestigationProcessor(
    IIncidentRepository repository,
    IInvestigationGateway gateway,
    IInvestigationEventBus bus,
    TimeProvider clock,
    ILogger<InvestigationProcessor> logger)
{
    private int? _sequence;

    public async Task ProcessAsync(Guid incidentId, CancellationToken ct)
    {
        var incident = await repository.GetAsync(incidentId, ct);
        if (incident is null || incident.IsFinished) return;

        incident.Start();
        await repository.SaveAsync(ct);
        try
        {
            await foreach (var step in gateway.InvestigateAsync(incident, ct))
            {
                if (step.Type == InvestigationEvent.Report)
                {
                    var fault = step.Data.TryGetProperty("fault", out var value) && value.ValueKind == JsonValueKind.String
                        ? value.GetString()
                        : null;
                    incident.Complete(step.Data.GetRawText(), fault);
                }
                await RecordAsync(incidentId, step.Type, step.Message, step.Data.GetRawText(), ct);
                if (incident.IsFinished) return;
            }
            throw new AgentUnavailableException("The agent ended the stream without a report.");
        }
        catch (AgentUnavailableException error)
        {
            logger.LogError(error, "Investigation {IncidentId} failed", incidentId);
            await AbortAsync(incidentId, "Der Analysedienst ist nicht verfügbar.", ct);
        }
    }

    /// <summary>Ends an investigation as failed, so that nobody waits for a result that never comes.</summary>
    public async Task AbortAsync(Guid incidentId, string message, CancellationToken ct)
    {
        var incident = await repository.GetAsync(incidentId, ct);
        if (incident is null || incident.IsFinished) return;
        incident.Start();
        incident.Fail();
        await RecordAsync(incidentId, InvestigationEvent.Error, message, "{}", ct);
    }

    // A resumed run continues the numbering of the interrupted one. Clients that reconnect with
    // Last-Event-ID therefore see every step of the new run, which begins with a "plan" event.
    private async Task RecordAsync(Guid incidentId, string type, string message, string data, CancellationToken ct)
    {
        _sequence ??= await repository.GetLastSequenceAsync(incidentId, ct);
        _sequence++;
        var entry = new InvestigationEvent(incidentId, _sequence.Value, type, message, data, clock.GetUtcNow());
        await repository.AddEventAsync(entry, ct);
        bus.Publish(entry);
    }
}
