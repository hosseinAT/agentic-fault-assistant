using System.Runtime.CompilerServices;
using System.Text.Json;
using AgenticFaultAssistant.Api.Application;
using AgenticFaultAssistant.Api.Domain;

namespace AgenticFaultAssistant.Api.Infrastructure;

/// <summary>Reads the agent's answer line by line, so steps are forwarded while the agent is still working.</summary>
public sealed class HttpInvestigationGateway(HttpClient client) : IInvestigationGateway
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async IAsyncEnumerable<AgentEvent> InvestigateAsync(Incident incident, [EnumeratorCancellation] CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(client.Timeout);
        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/investigations")
        {
            Content = JsonContent.Create(new
            {
                machineId = incident.MachineId,
                symptom = incident.Symptom,
                from = incident.From,
                to = incident.To,
            }),
        };
        using var response = await Guard(async () =>
        {
            var result = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (result.IsSuccessStatusCode) return result;
            result.Dispose();
            throw new AgentUnavailableException($"The agent answered {(int)result.StatusCode}.");
        }, ct);
        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(ct));
        while (await Guard(() => reader.ReadLineAsync(timeout.Token).AsTask(), ct) is { } line)
            if (line.Length > 0) yield return Parse(line);
    }

    private static AgentEvent Parse(string line)
    {
        try
        {
            var step = JsonSerializer.Deserialize<AgentEvent>(line, Json);
            if (step is { Type.Length: > 0, Message: not null, Data.ValueKind: JsonValueKind.Object }) return step;
        }
        catch (JsonException error)
        {
            throw new AgentUnavailableException("The agent sent invalid JSON.", error);
        }
        throw new AgentUnavailableException("The agent sent an incomplete event.");
    }

    private static async Task<T> Guard<T>(Func<Task<T>> action, CancellationToken caller)
    {
        try
        {
            return await action();
        }
        catch (Exception error) when (error is HttpRequestException or IOException
            || (error is OperationCanceledException && !caller.IsCancellationRequested))
        {
            throw new AgentUnavailableException("The agent is not reachable or timed out.", error);
        }
    }
}
