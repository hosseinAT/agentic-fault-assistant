using AgenticFaultAssistant.Api.Application;
using AgenticFaultAssistant.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace AgenticFaultAssistant.Api.Infrastructure;

public sealed class IncidentDbContext(DbContextOptions<IncidentDbContext> options) : DbContext(options)
{
    public DbSet<Incident> Incidents => Set<Incident>();
    public DbSet<InvestigationEvent> Events => Set<InvestigationEvent>();

    // SQLite cannot sort DateTimeOffset, so times are stored as UTC ticks.
    protected override void ConfigureConventions(ModelConfigurationBuilder builder) =>
        builder.Properties<DateTimeOffset>().HaveConversion<UtcTicksConverter>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Incident>(entity =>
        {
            entity.Property(i => i.Id).ValueGeneratedNever();
            entity.Property(i => i.Status).HasConversion<string>();
            entity.HasIndex(i => new { i.MachineId, i.CreatedAt });
        });
        model.Entity<InvestigationEvent>(entity =>
        {
            entity.HasKey(e => new { e.IncidentId, e.Sequence });
            entity.HasOne<Incident>().WithMany().HasForeignKey(e => e.IncidentId);
        });
    }

    private sealed class UtcTicksConverter()
        : ValueConverter<DateTimeOffset, long>(value => value.UtcTicks, ticks => new DateTimeOffset(ticks, TimeSpan.Zero));
}

public sealed class IncidentRepository(IncidentDbContext db) : IIncidentRepository
{
    public async Task AddAsync(Incident incident, CancellationToken ct)
    {
        db.Incidents.Add(incident);
        await db.SaveChangesAsync(ct);
    }

    public Task<Incident?> GetAsync(Guid id, CancellationToken ct) => db.Incidents.SingleOrDefaultAsync(i => i.Id == id, ct);

    public async Task<IReadOnlyList<Incident>> ListAsync(string? machineId, int limit, CancellationToken ct) =>
        await db.Incidents.AsNoTracking()
            .Where(i => machineId == null || i.MachineId == machineId)
            .OrderByDescending(i => i.CreatedAt).Take(limit).ToListAsync(ct);

    public async Task<IReadOnlyList<Guid>> ListUnfinishedAsync(CancellationToken ct) =>
        await db.Incidents
            .Where(i => i.Status == IncidentStatus.Queued || i.Status == IncidentStatus.Running)
            .OrderBy(i => i.CreatedAt).Select(i => i.Id).ToListAsync(ct);

    public async Task<Statistics> GetStatisticsAsync(CancellationToken ct) => new(
        await db.Incidents.CountAsync(ct),
        await db.Incidents.CountAsync(i => i.Status == IncidentStatus.Completed, ct),
        await db.Incidents.CountAsync(i => i.Status == IncidentStatus.Failed, ct),
        await db.Incidents.CountAsync(i => i.Status == IncidentStatus.Completed && i.DiagnosedFault == null, ct),
        await db.Incidents.CountAsync(i => i.ConfirmedFault != null, ct),
        await db.Incidents.CountAsync(i => i.ConfirmedFault != null && i.ConfirmedFault == i.DiagnosedFault, ct));

    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    public async Task AddEventAsync(InvestigationEvent investigationEvent, CancellationToken ct)
    {
        db.Events.Add(investigationEvent);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<InvestigationEvent>> GetEventsAsync(Guid incidentId, int after, CancellationToken ct) =>
        await db.Events.AsNoTracking()
            .Where(e => e.IncidentId == incidentId && e.Sequence > after)
            .OrderBy(e => e.Sequence).ToListAsync(ct);

    public async Task<int> GetLastSequenceAsync(Guid incidentId, CancellationToken ct) =>
        await db.Events.Where(e => e.IncidentId == incidentId).MaxAsync(e => (int?)e.Sequence, ct) ?? 0;
}
