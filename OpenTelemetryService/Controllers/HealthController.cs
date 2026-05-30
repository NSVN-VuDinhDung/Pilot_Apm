using Microsoft.AspNetCore.Mvc;

namespace OpenTelemetryService.Controllers;

[ApiController]
[Route("[controller]")]
public class HealthController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok(new { status = "healthy", service = "OpenTelemetryService", timestamp = DateTime.UtcNow });
}
