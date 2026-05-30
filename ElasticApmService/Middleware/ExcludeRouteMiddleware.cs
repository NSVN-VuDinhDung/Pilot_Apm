namespace ElasticApmService.Middleware;

/// <summary>
/// Middleware that marks excluded routes so Serilog request logging skips them.
/// Note: APM-level exclusion is handled via ElasticApm:TransactionIgnoreUrls in appsettings.
/// </summary>
public class ExcludeRouteMiddleware(RequestDelegate next, IConfiguration configuration, ILogger<ExcludeRouteMiddleware> logger)
{
    private readonly List<string> _excludedRoutes = configuration
        .GetSection("Observability:ExcludedRoutes")
        .Get<List<string>>() ?? [];

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value ?? string.Empty;
        if (_excludedRoutes.Any(r => path.StartsWith(r, StringComparison.OrdinalIgnoreCase)))
        {
            logger.LogDebug("Route {Path} is excluded from observability", path);
            context.Items["IsExcludedRoute"] = true;
        }
        await next(context);
    }
}
