using System.Threading.RateLimiting;
using AgenticFaultAssistant.Api.Application;
using AgenticFaultAssistant.Api.Endpoints;
using AgenticFaultAssistant.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var configuration = builder.Configuration;

if (!builder.Environment.IsDevelopment() && string.IsNullOrEmpty(configuration[ApiKeyFilter.Setting]))
    throw new InvalidOperationException($"{ApiKeyFilter.Setting} must be set outside Development.");

builder.Services.AddDbContext<IncidentDbContext>(o =>
    o.UseSqlite(configuration.GetConnectionString("Incidents") ?? "Data Source=incidents.db"));
builder.Services.AddScoped<IIncidentRepository, IncidentRepository>();
builder.Services.AddScoped<IncidentService>();
builder.Services.AddScoped<InvestigationProcessor>();
builder.Services.AddScoped<EventStream>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IInvestigationQueue, InvestigationQueue>();
builder.Services.AddSingleton<IInvestigationEventBus>(_ => new InvestigationEventBus());
builder.Services.AddHostedService<InvestigationWorker>();
builder.Services.AddHttpClient<IInvestigationGateway, HttpInvestigationGateway>(client =>
{
    client.BaseAddress = new Uri(configuration["Agent:BaseUrl"] ?? "http://localhost:8090/");
    client.Timeout = TimeSpan.FromSeconds(configuration.GetValue("Agent:TimeoutSeconds", 120));
});

builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("api", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = configuration.GetValue("RateLimit:PerMinute", 120),
            Window = TimeSpan.FromMinutes(1),
        }));
});

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
    await scope.ServiceProvider.GetRequiredService<IncidentDbContext>().Database.MigrateAsync();

app.UseExceptionHandler();
app.Use((context, next) =>
{
    var headers = context.Response.Headers;
    headers.XContentTypeOptions = "nosniff";
    headers["Referrer-Policy"] = "no-referrer";
    // Swagger UI needs inline scripts and is only available in Development.
    if (!app.Environment.IsDevelopment())
        headers.ContentSecurityPolicy = "default-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'self'";
    return next(context);
});
app.UseRateLimiter();
app.UseDefaultFiles();
app.UseStaticFiles();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.MapHealthChecks("/health");
app.MapIncidents();
// Unknown API paths must stay a 404. Every other path belongs to the Vue router.
app.MapFallback("/api/{**path}", () => Results.NotFound());
app.MapFallbackToFile("index.html");
await app.RunAsync();

public partial class Program;
