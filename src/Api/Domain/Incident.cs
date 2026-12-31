namespace AgenticFaultAssistant.Api.Domain;

public enum IncidentStatus { Queued, Running, Completed, Failed }

public sealed class IncidentStateException(string message) : Exception(message);

public sealed class Incident
{
    private Incident() { }

    public Incident(string machineId, string symptom, DateTimeOffset from, DateTimeOffset to, DateTimeOffset createdAt)
    {
        Id = Guid.NewGuid();
        MachineId = machineId;
        Symptom = symptom;
        From = from;
        To = to;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }
    public string MachineId { get; private set; } = "";
    public string Symptom { get; private set; } = "";
    public DateTimeOffset From { get; private set; }
    public DateTimeOffset To { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public IncidentStatus Status { get; private set; } = IncidentStatus.Queued;

    /// <summary>The agent's final report as JSON.</summary>
    public string? Report { get; private set; }

    /// <summary>Fault class from the report, or null if the result was inconclusive.</summary>
    public string? DiagnosedFault { get; private set; }

    /// <summary>What a technician actually found on the machine.</summary>
    public string? ConfirmedFault { get; private set; }

    public bool IsFinished => Status is IncidentStatus.Completed or IncidentStatus.Failed;

    /// <summary>Running is allowed as a start state: it means a previous process was interrupted.</summary>
    public void Start()
    {
        if (IsFinished) throw new IncidentStateException($"Incident is already {Status}.");
        Status = IncidentStatus.Running;
    }

    public void Complete(string report, string? fault)
    {
        RequireRunning();
        Report = report;
        DiagnosedFault = fault;
        Status = IncidentStatus.Completed;
    }

    public void Fail()
    {
        RequireRunning();
        Status = IncidentStatus.Failed;
    }

    public void Confirm(string fault)
    {
        if (Status != IncidentStatus.Completed)
            throw new IncidentStateException("Only completed incidents can be confirmed.");
        ConfirmedFault = fault;
    }

    private void RequireRunning()
    {
        if (Status != IncidentStatus.Running) throw new IncidentStateException($"Incident is {Status}, not Running.");
    }
}
