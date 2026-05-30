using Microsoft.AspNetCore.Mvc;

namespace ElasticApmService.Controllers;

[ApiController]
[Route("[controller]")]
public class HealthController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok(new { status = "healthy", service = "ElasticApmService", timestamp = DateTime.UtcNow });
}
