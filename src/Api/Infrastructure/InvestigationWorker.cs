using System.Threading.Channels;
using AgenticFaultAssistant.Api.Application;

namespace AgenticFaultAssistant.Api.Infrastructure;

public sealed class InvestigationQueue : IInvestigationQueue
{
    private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>();

    public void Enqueue(Guid incidentId) => _channel.Writer.TryWrite(incidentId);
    public IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);
}

/// <summary>Processes queued incidents with limited parallelism and resumes unfinished ones after a restart.</summary>
public sealed class InvestigationWorker(
    IServiceScopeFactory scopes, IInvestigationQueue queue, IConfiguration configuration, ILogger<InvestigationWorker> logger)
    : BackgroundService
{
    // Runs before the server accepts requests, so new incidents cannot be queued twice.
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await using (var scope = scopes.CreateAsyncScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IIncidentRepository>();
            foreach (var id in await repository.ListUnfinishedAsync(cancellationToken)) queue.Enqueue(id);
        }
        await base.StartAsync(cancellationToken);
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = configuration.GetValue("Worker:Parallelism", 4),
            CancellationToken = stoppingToken,
        };
        return Parallel.ForEachAsync(queue.ReadAllAsync(stoppingToken), options, async (id, ct) =>
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<InvestigationProcessor>().ProcessAsync(id, ct);
            }
            catch (Exception error) when (error is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                // One broken incident must not stop the worker.
                logger.LogError(error, "Unexpected error in investigation {IncidentId}", id);
                await AbortAsync(id, ct);
            }
        });
    }

    private async Task AbortAsync(Guid id, CancellationToken ct)
    {
        try
        {
            // A new scope, because the failed one may hold changes that cannot be saved.
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<InvestigationProcessor>()
                .AbortAsync(id, "Bei der Untersuchung ist ein interner Fehler aufgetreten.", ct);
        }
        catch (Exception error) when (error is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogError(error, "Investigation {IncidentId} stays open and is resumed after a restart", id);
        }
    }
}
