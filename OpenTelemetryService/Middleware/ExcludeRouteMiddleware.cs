using System.Diagnostics;

namespace OpenTelemetryService.Middleware;

/// <summary>
/// Middleware that marks excluded routes.
/// Note: OTel-level exclusion is handled via Filter in AddAspNetCoreInstrumentation in Program.cs.
/// This middleware handles Serilog request logging exclusion.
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
