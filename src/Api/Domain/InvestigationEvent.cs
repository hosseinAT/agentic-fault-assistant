namespace AgenticFaultAssistant.Api.Domain;

/// <summary>One step of an investigation. Sequence starts at 1 and has no gaps within an incident.</summary>
public sealed record InvestigationEvent(
    Guid IncidentId, int Sequence, string Type, string Message, string Data, DateTimeOffset At)
{
    public const string Report = "report";
    public const string Error = "error";

    public bool IsTerminal => Type is Report or Error;
}

public static class FaultClasses
{
    public static readonly IReadOnlySet<string> All = new HashSet<string>
    {
        "no_fault", "bearing_wear", "lubrication_failure", "hydraulic_leak",
        "pump_cavitation", "motor_overload", "cooling_failure", "sensor_fault",
    };
}
