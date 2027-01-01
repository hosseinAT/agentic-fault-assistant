using System.Text.Json;
using AgenticFaultAssistant.Api.Application;
using AgenticFaultAssistant.Api.Domain;

namespace AgenticFaultAssistant.Api.Endpoints;

public sealed record IncidentResponse(
    Guid Id, string MachineId, string Symptom, DateTimeOffset From, DateTimeOffset To, DateTimeOffset CreatedAt,
    string Status, JsonElement? Report, string? ConfirmedFault)
{
    public static IncidentResponse Of(Incident i) => new(
        i.Id, i.MachineId, i.Symptom, i.From, i.To, i.CreatedAt, i.Status.ToString(),
        i.Report is null ? null : JsonSerializer.Deserialize<JsonElement>(i.Report), i.ConfirmedFault);
}

public sealed record ConfirmationRequest(string? Fault);

public static class IncidentEndpoints
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static void MapIncidents(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api").RequireRateLimiting("api")
            .AddEndpointFilter<ApiKeyFilter>().AddEndpointFilter<ErrorFilter>();

        api.MapPost("/incidents", async (CreateIncidentRequest request, IncidentService service, CancellationToken ct) =>
        {
            var incident = await service.CreateAsync(request, ct);
            return Results.Accepted($"/api/incidents/{incident.Id}", IncidentResponse.Of(incident));
        });

        api.MapGet("/incidents", async (IIncidentRepository repository, CancellationToken ct, string? machineId, int limit = 50) =>
            (await repository.ListAsync(machineId, Math.Clamp(limit, 1, 200), ct)).Select(IncidentResponse.Of));

        api.MapGet("/incidents/{id:guid}", async (Guid id, IIncidentRepository repository, CancellationToken ct) =>
            await repository.GetAsync(id, ct) is { } incident ? Results.Ok(IncidentResponse.Of(incident)) : Results.NotFound());

        api.MapPut("/incidents/{id:guid}/confirmation",
            async (Guid id, ConfirmationRequest request, IncidentService service, CancellationToken ct) =>
                await service.ConfirmAsync(id, request.Fault, ct) is { } incident
                    ? Results.Ok(IncidentResponse.Of(incident))
                    : Results.NotFound());

        api.MapGet("/statistics", (IIncidentRepository repository, CancellationToken ct) => repository.GetStatisticsAsync(ct));

        api.MapGet("/incidents/{id:guid}/events", StreamAsync);
    }

    private static async Task<IResult> StreamAsync(
        Guid id, HttpContext context, IIncidentRepository repository, EventStream stream,
        IConfiguration configuration, CancellationToken ct)
    {
        if (await repository.GetAsync(id, ct) is null) return Results.NotFound();
        _ = int.TryParse(context.Request.Headers["Last-Event-ID"], out var after);

        context.Response.ContentType = "text/event-stream";
        context.Response.Headers.CacheControl = "no-cache";
        context.Response.Headers["X-Accel-Buffering"] = "no";
        await context.Response.Body.FlushAsync(ct);
        try
        {
            var heartbeat = TimeSpan.FromSeconds(configuration.GetValue("Stream:HeartbeatSeconds", 15.0));
            await foreach (var step in stream.ReadAsync(id, Math.Max(after, 0), ct).WithHeartbeat(heartbeat, ct))
            {
                if (step is null)
                {
                    // A comment line: ignored by clients, but keeps proxies from closing an idle connection.
                    await context.Response.WriteAsync(": waiting\n\n", ct);
                    await context.Response.Body.FlushAsync(ct);
                    continue;
                }
                var payload = JsonSerializer.Serialize(
                    new { step.Type, step.Message, Data = JsonSerializer.Deserialize<JsonElement>(step.Data), step.At },
                    Json);
                await context.Response.WriteAsync($"id: {step.Sequence}\nevent: {step.Type}\ndata: {payload}\n\n", ct);
                await context.Response.Body.FlushAsync(ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The client closed the connection.
        }
        return Results.Empty;
    }
}
