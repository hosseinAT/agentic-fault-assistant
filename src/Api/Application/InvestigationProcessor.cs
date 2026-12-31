using System.Text.Json;
using AgenticFaultAssistant.Api.Domain;

namespace AgenticFaultAssistant.Api.Application;

/// <summary>Runs one investigation and records every step before it is published.</summary>
public sealed class InvestigationProcessor(
    IIncidentRepository repository,
    IInvestigationGateway gateway,
    IInvestigationEventBus bus,
    TimeProvider clock,
    ILogger<InvestigationProcessor> logger)
{
    public async Task ProcessAsync(Guid incidentId, CancellationToken ct)
    {
        var incident = await repository.GetAsync(incidentId, ct);
        if (incident is null || incident.IsFinished) return;

        // An interrupted run starts over, so its partial events must go.
        await repository.ClearEventsAsync(incidentId, ct);
        incident.Start();
        await repository.SaveAsync(ct);

        var sequence = 0;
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
                await RecordAsync(step.Type, step.Message, step.Data.GetRawText());
                if (incident.IsFinished) return;
            }
            throw new AgentUnavailableException("The agent ended the stream without a report.");
        }
        catch (AgentUnavailableException error)
        {
            logger.LogError(error, "Investigation {IncidentId} failed", incidentId);
            incident.Fail();
            await RecordAsync(InvestigationEvent.Error, "Der Analysedienst ist nicht verfügbar.", "{}");
        }

        async Task RecordAsync(string type, string message, string data)
        {
            var entry = new InvestigationEvent(incidentId, ++sequence, type, message, data, clock.GetUtcNow());
            await repository.AddEventAsync(entry, ct);
            bus.Publish(entry);
        }
    }
}
