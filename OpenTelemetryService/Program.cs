using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using OpenTelemetryService.Middleware;
using Serilog;
using Serilog.Enrichers.Span;
using Serilog.Exceptions;
using Serilog.Sinks.Elasticsearch;

var builder = WebApplication.CreateBuilder(args);

// ─── Config ────────────────────────────────────────────────────────────────
var serviceName    = builder.Configuration["OpenTelemetry:ServiceName"]!;
var serviceVersion = builder.Configuration["OpenTelemetry:ServiceVersion"]!;
var otlpEndpoint   = builder.Configuration["OpenTelemetry:OtlpEndpoint"]!;
var esUrl          = builder.Configuration["Elasticsearch:Url"]!;
var indexFormat    = builder.Configuration["Elasticsearch:IndexFormat"]!;
var excludedRoutes = builder.Configuration
    .GetSection("Observability:ExcludedRoutes")
    .Get<List<string>>() ?? [];

// ─── Serilog ───────────────────────────────────────────────────────────────
// Serilog.Enrichers.Span reads Activity.Current to inject TraceId + SpanId
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .Enrich.WithMachineName()
    .Enrich.WithThreadId()
    .Enrich.WithExceptionDetails()
    .Enrich.WithSpan()    // picks up Activity.Current.TraceId, SpanId automatically
    .WriteTo.Console(outputTemplate:
        "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}")
    .WriteTo.Elasticsearch(new ElasticsearchSinkOptions(new Uri(esUrl))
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

// ─── OpenTelemetry Tracing ─────────────────────────────────────────────────
builder.Services.AddOpenTelemetry()
    .ConfigureResource(r => r
        .AddService(serviceName: serviceName, serviceVersion: serviceVersion)
        .AddAttributes(new Dictionary<string, object>
        {
            ["deployment.environment"] = "development"
        }))
    .WithTracing(tracing => tracing
        .AddAspNetCoreInstrumentation(opts =>
        {
            // Exclude configured routes from OTel tracing
            opts.Filter = ctx =>
            {
                var path = ctx.Request.Path.Value ?? string.Empty;
                return !excludedRoutes.Any(r =>
                    path.StartsWith(r, StringComparison.OrdinalIgnoreCase));
            };
            opts.RecordException = true;
        })
        .AddHttpClientInstrumentation(opts =>
        {
            opts.RecordException = true;
        })
        .AddOtlpExporter(opts =>
        {
            // Elastic APM Server accepts OTLP/gRPC on port 8200
            opts.Endpoint = new Uri(otlpEndpoint);
            opts.Protocol = OpenTelemetry.Exporter.OtlpExportProtocol.Grpc;
        }));

// ─── Services ──────────────────────────────────────────────────────────────
builder.Services.AddControllers();
builder.Services.AddHttpClient("ElasticApmService");

var app = builder.Build();

// ─── Middleware ────────────────────────────────────────────────────────────
app.UseMiddleware<ExcludeRouteMiddleware>();

app.UseSerilogRequestLogging(opts =>
{
    opts.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
    {
        diagnosticContext.Set("RequestHost",   httpContext.Request.Host.Value);
        diagnosticContext.Set("RequestScheme", httpContext.Request.Scheme);
        diagnosticContext.Set("UserAgent",     httpContext.Request.Headers.UserAgent.ToString());
    };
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
    Log.Information("Starting OpenTelemetryService on {Urls}", app.Urls);
    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "OpenTelemetryService terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}
