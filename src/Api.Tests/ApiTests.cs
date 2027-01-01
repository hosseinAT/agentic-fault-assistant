using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using AgenticFaultAssistant.Api.Application;
using AgenticFaultAssistant.Api.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgenticFaultAssistant.Api.Tests;

/// <summary>Runs the real application with a real SQLite file. Only the agent is replaced.</summary>
public sealed class ApiFactory(string database, IInvestigationGateway gateway, int perMinute = 1000, double heartbeat = 15) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.UseSetting("Security:ApiKey", "test-key");
        builder.UseSetting("RateLimit:PerMinute", perMinute.ToString());
        builder.UseSetting("Stream:HeartbeatSeconds", heartbeat.ToString(CultureInfo.InvariantCulture));
        builder.UseSetting("ConnectionStrings:Incidents", $"Data Source={database};Pooling=False");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IInvestigationGateway>();
            services.AddSingleton(gateway);
        });
    }

    protected override void ConfigureClient(HttpClient client)
    {
        client.DefaultRequestHeaders.Add("X-Api-Key", "test-key");
        client.Timeout = TimeSpan.FromSeconds(20);
    }
}

public sealed class FakeGateway(Task? hold = null) : IInvestigationGateway
{
    public async IAsyncEnumerable<AgentEvent> InvestigateAsync(Incident incident, [EnumeratorCancellation] CancellationToken ct)
    {
        yield return new("plan", "Start", JsonSerializer.Deserialize<JsonElement>("{}"));
        if (hold is not null) await hold.WaitAsync(ct);
        yield return new("report", "Lagerverschleiß", JsonSerializer.Deserialize<JsonElement>("""{"fault":"bearing_wear"}"""));
    }
}

public sealed class BrokenGateway : IInvestigationGateway
{
    public IAsyncEnumerable<AgentEvent> InvestigateAsync(Incident incident, CancellationToken ct) =>
        throw new InvalidOperationException("bug");
}

public sealed class ApiTests : IDisposable
{
    private readonly string _database = Path.Combine(Path.GetTempPath(), $"incidents-{Guid.NewGuid():N}.db");
    private static readonly object Body = new
    {
        machineId = "PRESS-07",
        symptom = "Vibration",
        from = DateTimeOffset.UtcNow.AddHours(-2),
        to = DateTimeOffset.UtcNow.AddHours(-1),
    };

    public void Dispose() => File.Delete(_database);

    private static async Task<Uri> CreateAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/incidents", Body);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return response.Headers.Location!;
    }

    [Fact]
    public async Task Full_flow_from_incident_to_confirmation()
    {
        await using var factory = new ApiFactory(_database, new FakeGateway());
        var client = factory.CreateClient();
        var location = await CreateAsync(client);

        var stream = await client.GetStringAsync($"{location}/events");
        Assert.Contains("id: 1\nevent: plan\n", stream);
        Assert.Contains("id: 2\nevent: report\n", stream);

        var confirm = await client.PutAsJsonAsync($"{location}/confirmation", new { fault = "bearing_wear" });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var statistics = await client.GetFromJsonAsync<Statistics>("/api/statistics");
        Assert.Equal(new Statistics(1, 1, 0, 0, 1, 1), statistics);
    }

    [Fact]
    public async Task Events_arrive_while_the_investigation_is_still_running()
    {
        var hold = new TaskCompletionSource();
        await using var factory = new ApiFactory(_database, new FakeGateway(hold.Task));
        var client = factory.CreateClient();
        var location = await CreateAsync(client);

        using var response = await client.GetAsync($"{location}/events", HttpCompletionOption.ResponseHeadersRead);
        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync());
        Assert.Equal("id: 1", await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(10)));
        hold.SetResult();
        Assert.Contains("event: report", await reader.ReadToEndAsync().WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task Reconnect_continues_after_last_event_id()
    {
        await using var factory = new ApiFactory(_database, new FakeGateway());
        var client = factory.CreateClient();
        var location = await CreateAsync(client);
        await client.GetStringAsync($"{location}/events");

        client.DefaultRequestHeaders.Add("Last-Event-ID", "1");
        var rest = await client.GetStringAsync($"{location}/events");
        Assert.StartsWith("id: 2\n", rest);
    }

    [Fact]
    public async Task Interrupted_investigation_is_resumed_after_restart()
    {
        Uri location;
        await using (var first = new ApiFactory(_database, new FakeGateway(new TaskCompletionSource().Task)))
        {
            var before = first.CreateClient();
            location = await CreateAsync(before);
            using var open = await before.GetAsync($"{location}/events", HttpCompletionOption.ResponseHeadersRead);
            using var reader = new StreamReader(await open.Content.ReadAsStreamAsync());
            Assert.Equal("id: 1", await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(10)));
        }

        await using var second = new ApiFactory(_database, new FakeGateway());
        var client = second.CreateClient();
        // The client saw step 1 before the restart and must get the complete second run.
        client.DefaultRequestHeaders.Add("Last-Event-ID", "1");
        var stream = await client.GetStringAsync($"{location}/events");
        Assert.StartsWith("id: 2\nevent: plan\n", stream);
        Assert.Contains("id: 3\nevent: report\n", stream);
    }

    [Fact]
    public async Task Unexpected_error_ends_the_investigation_instead_of_leaving_it_open()
    {
        await using var factory = new ApiFactory(_database, new BrokenGateway());
        var client = factory.CreateClient();
        var location = await CreateAsync(client);
        Assert.Contains("event: error", await client.GetStringAsync($"{location}/events"));
        var incident = await client.GetFromJsonAsync<JsonElement>(location);
        Assert.Equal("Failed", incident.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Idle_stream_sends_heartbeats_and_still_delivers_every_step()
    {
        var hold = new TaskCompletionSource();
        await using var factory = new ApiFactory(_database, new FakeGateway(hold.Task), heartbeat: 0.05);
        var client = factory.CreateClient();
        var location = await CreateAsync(client);
        using var response = await client.GetAsync($"{location}/events", HttpCompletionOption.ResponseHeadersRead);
        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync());
        for (var beats = 0; beats < 3;)
            if (await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(10)) == ": waiting") beats++;
        hold.SetResult();
        Assert.Contains("id: 2\nevent: report", await reader.ReadToEndAsync().WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task Many_parallel_incidents_all_complete_with_ordered_steps()
    {
        await using var factory = new ApiFactory(_database, new FakeGateway());
        var client = factory.CreateClient();
        var streams = await Task.WhenAll(Enumerable.Range(0, 50).Select(async _ =>
            await client.GetStringAsync($"{await CreateAsync(client)}/events")));
        Assert.All(streams, s => Assert.Matches("^(: waiting\n\n)*id: 1\nevent: plan\n[^~]*id: 2\nevent: report\n", s));
        var statistics = await client.GetFromJsonAsync<Statistics>("/api/statistics");
        Assert.Equal(50, statistics!.Completed);
    }

    [Fact]
    public async Task Responses_carry_security_headers()
    {
        await using var factory = new ApiFactory(_database, new FakeGateway());
        var response = await factory.CreateClient().GetAsync("/health");
        Assert.Contains("default-src 'self'", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
    }

    [Fact]
    public async Task Confirmation_before_completion_is_a_conflict()
    {
        await using var factory = new ApiFactory(_database, new FakeGateway(new TaskCompletionSource().Task));
        var client = factory.CreateClient();
        var location = await CreateAsync(client);
        var response = await client.PutAsJsonAsync($"{location}/confirmation", new { fault = "bearing_wear" });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Errors_use_matching_status_codes()
    {
        await using var factory = new ApiFactory(_database, new FakeGateway());
        var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/incidents", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/incidents/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/incidents/{Guid.NewGuid()}/events")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/unknown")).StatusCode);
        client.DefaultRequestHeaders.Remove("X-Api-Key");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/incidents")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
    }

    [Fact]
    public async Task Rate_limit_returns_429()
    {
        await using var factory = new ApiFactory(_database, new FakeGateway(), perMinute: 2);
        var client = factory.CreateClient();
        await client.GetAsync("/api/statistics");
        await client.GetAsync("/api/statistics");
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync("/api/statistics")).StatusCode);
    }
}
