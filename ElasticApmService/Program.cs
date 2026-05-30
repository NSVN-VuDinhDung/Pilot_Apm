using Elastic.Apm.AspNetCore;
using Elastic.Apm.SerilogEnricher;
using ElasticApmService.Middleware;
using Serilog;
using Serilog.Exceptions;
using Serilog.Sinks.Elasticsearch;

var builder = WebApplication.CreateBuilder(args);

// ─── Config ────────────────────────────────────────────────────────────────
var elasticsearchUrl = builder.Configuration["Elasticsearch:Url"]!;
var indexFormat      = builder.Configuration["Elasticsearch:IndexFormat"]!;
var excludedRoutes   = builder.Configuration
    .GetSection("Observability:ExcludedRoutes")
    .Get<List<string>>() ?? [];

// ─── Serilog ───────────────────────────────────────────────────────────────
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .Enrich.WithMachineName()
    .Enrich.WithThreadId()
    .Enrich.WithExceptionDetails()
    .Enrich.WithElasticApmCorrelationInfo()   // inject ElasticApm.TraceId, TransactionId, SpanId
    .WriteTo.Console(outputTemplate:
        "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}")
    .WriteTo.Elasticsearch(new ElasticsearchSinkOptions(new Uri(elasticsearchUrl))
    {
        IndexFormat             = indexFormat,
        AutoRegisterTemplate    = true,
        AutoRegisterTemplateVersion = AutoRegisterTemplateVersion.ESv8,
        NumberOfShards          = 1,
        NumberOfReplicas        = 0,
        BatchAction             = ElasticOpType.Create,
        FailureCallback         = (_, ex) =>
            Console.Error.WriteLine($"Serilog ES sink failed: {ex?.Message}"),
        EmitEventFailure        = EmitEventFailureHandling.WriteToSelfLog
    })
    .CreateLogger();

builder.Host.UseSerilog();

// ─── Services ──────────────────────────────────────────────────────────────
builder.Services.AddControllers();
builder.Services.AddHttpClient("OpenTelemetryService");

var app = builder.Build();

// ─── Elastic APM ───────────────────────────────────────────────────────────
// UseElasticApm reads ElasticApm section from appsettings automatically.
// TransactionIgnoreUrls in appsettings handles route exclusion at APM level.
app.UseElasticApm(builder.Configuration);

// ─── Middleware ────────────────────────────────────────────────────────────
// Additional middleware-level exclusion for Serilog request logging
app.UseMiddleware<ExcludeRouteMiddleware>();

app.UseSerilogRequestLogging(opts =>
{
    opts.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
    {
        diagnosticContext.Set("RequestHost",   httpContext.Request.Host.Value);
        diagnosticContext.Set("RequestScheme", httpContext.Request.Scheme);
        diagnosticContext.Set("UserAgent",     httpContext.Request.Headers.UserAgent.ToString());
    };
    // Downgrade log level for excluded routes so they don't clutter logs
    opts.GetLevel = (httpContext, _, _) =>
    {
        var path = httpContext.Request.Path.Value ?? string.Empty;
        return excludedRoutes.Any(r => path.StartsWith(r, StringComparison.OrdinalIgnoreCase))
            ? Serilog.Events.LogEventLevel.Verbose
            : Serilog.Events.LogEventLevel.Information;
    };
});

app.MapControllers();

try
{
    Log.Information("Starting ElasticApmService on {Urls}", app.Urls);
    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "ElasticApmService terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}
