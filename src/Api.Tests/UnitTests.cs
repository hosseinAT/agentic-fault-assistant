using System.Net;
using System.Text;
using System.Text.Json;
using AgenticFaultAssistant.Api.Application;
using AgenticFaultAssistant.Api.Domain;
using AgenticFaultAssistant.Api.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgenticFaultAssistant.Api.Tests;

public class IncidentServiceTests
{
    private static readonly DateTimeOffset To = DateTimeOffset.UtcNow.AddHours(-1);
    private static readonly CreateIncidentRequest Valid = new("PRESS-07", "Vibration", To.AddHours(-1), To);
    private readonly Mock<IIncidentRepository> _repository = new();
    private readonly Mock<IInvestigationQueue> _queue = new();

    private IncidentService Service => new(_repository.Object, _queue.Object, TimeProvider.System);

    [Fact]
    public async Task Valid_request_is_stored_before_it_is_queued()
    {
        var order = new List<string>();
        _repository.Setup(r => r.AddAsync(It.IsAny<Incident>(), default)).Callback(() => order.Add("store")).Returns(Task.CompletedTask);
        _queue.Setup(q => q.Enqueue(It.IsAny<Guid>())).Callback(() => order.Add("queue"));

        var incident = await Service.CreateAsync(Valid, default);

        Assert.Equal(["store", "queue"], order);
        Assert.Equal(IncidentStatus.Queued, incident.Status);
    }

    public static TheoryData<CreateIncidentRequest, string> Invalid => new()
    {
        { Valid with { MachineId = null }, "machineId" },
        { Valid with { MachineId = "../etc" }, "machineId" },
        { Valid with { MachineId = "PRESS\n" }, "machineId" },
        { Valid with { Symptom = "  " }, "symptom" },
        { Valid with { From = null }, "from" },
        { Valid with { To = Valid.From }, "to" },
        { Valid with { From = To.AddDays(-8) }, "to" },
        { Valid with { To = DateTimeOffset.UtcNow.AddHours(2) }, "to" },
    };

    [Theory, MemberData(nameof(Invalid))]
    public async Task Invalid_request_is_rejected_without_side_effects(CreateIncidentRequest request, string field)
    {
        var error = await Assert.ThrowsAsync<ValidationException>(() => Service.CreateAsync(request, default));
        Assert.Contains(field, error.Errors.Keys);
        _repository.VerifyNoOtherCalls();
        _queue.VerifyNoOtherCalls();
    }
}

public class EventBusTests
{
    private static InvestigationEvent Event(Guid id, int sequence) => new(id, sequence, "plan", "", "{}", default);

    [Fact]
    public async Task Subscriber_receives_only_its_incident()
    {
        var bus = new InvestigationEventBus();
        var id = Guid.NewGuid();
        var subscription = bus.Subscribe(id);
        bus.Publish(Event(Guid.NewGuid(), 1));
        bus.Publish(Event(id, 2));
        subscription.Dispose();
        var received = new List<int>();
        await foreach (var e in subscription.ReadAllAsync(default)) received.Add(e.Sequence);
        Assert.Equal([2], received);
        Assert.Equal(0, bus.SubscriberCount);
    }

    [Fact]
    public void Slow_subscriber_is_disconnected_without_affecting_others()
    {
        var bus = new InvestigationEventBus(capacity: 2);
        var id = Guid.NewGuid();
        using var slow = bus.Subscribe(id);
        for (var i = 1; i <= 3; i++) bus.Publish(Event(id, i));
        using var other = bus.Subscribe(id);
        Assert.Equal(1, bus.SubscriberCount);
    }
}

public class EventStreamTests
{
    private readonly Guid _id = Guid.NewGuid();
    private readonly InvestigationEventBus _bus = new();
    private readonly Mock<IIncidentRepository> _repository = new();

    private InvestigationEvent Event(int sequence, string type = "observation") => new(_id, sequence, type, "", "{}", default);

    private async Task<int[]> ReadAsync(int after)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var result = new List<int>();
        await foreach (var e in new EventStream(_repository.Object, _bus).ReadAsync(_id, after, timeout.Token)) result.Add(e.Sequence);
        return [.. result];
    }

    [Fact]
    public async Task Events_published_while_history_is_read_are_neither_lost_nor_repeated()
    {
        _repository.Setup(r => r.GetEventsAsync(_id, 0, It.IsAny<CancellationToken>())).ReturnsAsync(() =>
        {
            _bus.Publish(Event(2));
            _bus.Publish(Event(3, InvestigationEvent.Report));
            return [Event(1), Event(2)];
        });
        var received = await ReadAsync(0);
        Assert.Equal([1, 2, 3], received);
    }

    [Fact]
    public async Task Reconnect_after_the_final_event_ends_immediately()
    {
        _repository.Setup(r => r.GetEventsAsync(_id, 3, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _repository.Setup(r => r.GetEventsAsync(_id, 2, It.IsAny<CancellationToken>())).ReturnsAsync([Event(3, InvestigationEvent.Report)]);
        Assert.Empty(await ReadAsync(3));
    }
}

public class ProcessorTests
{
    private readonly Incident _incident = new("M", "Vibration", default, default, default);
    private readonly Mock<IIncidentRepository> _repository = new();
    private readonly Mock<IInvestigationGateway> _gateway = new();
    private readonly Mock<IInvestigationEventBus> _bus = new();

    private Task RunAsync(params AgentEvent[] steps)
    {
        _repository.Setup(r => r.GetAsync(_incident.Id, default)).ReturnsAsync(_incident);
        _gateway.Setup(g => g.InvestigateAsync(_incident, default)).Returns(Stream(steps));
        return new InvestigationProcessor(_repository.Object, _gateway.Object, _bus.Object, TimeProvider.System,
            NullLogger<InvestigationProcessor>.Instance).ProcessAsync(_incident.Id, default);
    }

    private static async IAsyncEnumerable<AgentEvent> Stream(AgentEvent[] steps)
    {
        foreach (var step in steps) { await Task.Yield(); yield return step; }
    }

    private static AgentEvent Step(string type, string data = "{}") => new(type, type, JsonSerializer.Deserialize<JsonElement>(data));

    [Theory]
    [InlineData("""{"fault":"bearing_wear"}""", "bearing_wear")]
    [InlineData("""{"fault":null}""", null)]
    public async Task Report_completes_the_incident(string report, string? fault)
    {
        await RunAsync(Step("plan"), Step("report", report));
        Assert.Equal(IncidentStatus.Completed, _incident.Status);
        Assert.Equal(fault, _incident.DiagnosedFault);
        _bus.Verify(b => b.Publish(It.Is<InvestigationEvent>(e => e.Sequence == 2 && e.IsTerminal)), Times.Once);
    }

    [Fact]
    public async Task Stream_without_report_fails_the_incident()
    {
        await RunAsync(Step("plan"));
        Assert.Equal(IncidentStatus.Failed, _incident.Status);
        _bus.Verify(b => b.Publish(It.Is<InvestigationEvent>(e => e.Type == InvestigationEvent.Error)), Times.Once);
    }

    [Fact]
    public async Task Finished_incident_is_not_processed_again()
    {
        _incident.Start();
        _incident.Complete("{}", null);
        await RunAsync(Step("report"));
        _gateway.VerifyNoOtherCalls();
    }
}

public class GatewayTests
{
    private sealed class Handler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8) });
    }

    private static async Task<List<AgentEvent>> ReadAsync(HttpStatusCode status, string body)
    {
        var client = new HttpClient(new Handler(status, body)) { BaseAddress = new Uri("http://agent/") };
        var steps = new List<AgentEvent>();
        await foreach (var step in new HttpInvestigationGateway(client).InvestigateAsync(new Incident("M", "x", default, default, default), default))
            steps.Add(step);
        return steps;
    }

    [Fact]
    public async Task Lines_become_events()
    {
        var steps = await ReadAsync(HttpStatusCode.OK, """
            {"type":"plan","message":"a","data":{}}
            {"type":"report","message":"b","data":{"fault":"no_fault"}}
            """);
        Assert.Equal(["plan", "report"], steps.Select(s => s.Type));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "")]
    [InlineData(HttpStatusCode.OK, "<html>")]
    [InlineData(HttpStatusCode.OK, "{}")]
    public async Task Broken_answers_are_reported_as_unavailable(HttpStatusCode status, string body) =>
        await Assert.ThrowsAsync<AgentUnavailableException>(() => ReadAsync(status, body));
}
