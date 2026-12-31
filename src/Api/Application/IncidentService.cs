using System.Text.RegularExpressions;
using AgenticFaultAssistant.Api.Domain;

namespace AgenticFaultAssistant.Api.Application;

public sealed record CreateIncidentRequest(string? MachineId, string? Symptom, DateTimeOffset? From, DateTimeOffset? To);

public sealed class ValidationException(IDictionary<string, string[]> errors) : Exception("Validation failed.")
{
    public IDictionary<string, string[]> Errors { get; } = errors;
}

public sealed partial class IncidentService(IIncidentRepository repository, IInvestigationQueue queue, TimeProvider clock)
{
    public static readonly TimeSpan MaxWindow = TimeSpan.FromDays(7);

    public async Task<Incident> CreateAsync(CreateIncidentRequest request, CancellationToken ct)
    {
        Validate(request);
        var incident = new Incident(
            request.MachineId!, request.Symptom!.Trim(), request.From!.Value, request.To!.Value, clock.GetUtcNow());
        // Saved first: if the process stops before the queue is read, recovery finds the incident.
        await repository.AddAsync(incident, ct);
        queue.Enqueue(incident.Id);
        return incident;
    }

    /// <summary>Returns null if the incident does not exist.</summary>
    public async Task<Incident?> ConfirmAsync(Guid id, string? fault, CancellationToken ct)
    {
        if (fault is null || !FaultClasses.All.Contains(fault))
            throw new ValidationException(new Dictionary<string, string[]>
            {
                ["fault"] = [$"Must be one of: {string.Join(", ", FaultClasses.All)}."],
            });
        var incident = await repository.GetAsync(id, ct);
        if (incident is null) return null;
        incident.Confirm(fault);
        await repository.SaveAsync(ct);
        return incident;
    }

    private void Validate(CreateIncidentRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (request.MachineId is null || !MachineIdPattern().IsMatch(request.MachineId))
            errors["machineId"] = ["Required: 1 to 64 letters, digits, '-' or '_'."];
        if (request.Symptom is null || request.Symptom.Trim().Length is < 3 or > 2000)
            errors["symptom"] = ["Required: 3 to 2000 characters."];
        if (request.From is null) errors["from"] = ["Required."];
        if (request.To is null) errors["to"] = ["Required."];
        if (request is { From: { } from, To: { } to })
        {
            if (to <= from) errors["to"] = ["Must be after 'from'."];
            else if (to - from > MaxWindow) errors["to"] = ["The period must not exceed 7 days."];
            else if (to > clock.GetUtcNow().AddMinutes(5)) errors["to"] = ["Must not be in the future."];
        }
        if (errors.Count > 0) throw new ValidationException(errors);
    }

    [GeneratedRegex(@"^[A-Za-z0-9_-]{1,64}\z")]
    private static partial Regex MachineIdPattern();
}
