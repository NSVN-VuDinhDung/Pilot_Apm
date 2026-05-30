using ElasticApmService.Models;
using Microsoft.AspNetCore.Mvc;

namespace ElasticApmService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductsController(ILogger<ProductsController> logger, IHttpClientFactory httpClientFactory, IConfiguration configuration) : ControllerBase
{
    private static readonly List<Product> _products =
    [
        new() { Name = "Laptop", Price = 999.99m, Stock = 10 },
        new() { Name = "Mouse", Price = 29.99m, Stock = 50 },
        new() { Name = "Keyboard", Price = 79.99m, Stock = 30 }
    ];

    private static readonly Random _random = new();

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        logger.LogInformation("Getting all products. Count: {Count}", _products.Count);
        await SimulateWork(50, 200);
        return Ok(_products);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        logger.LogInformation("Getting product by id: {ProductId}", id);
        await SimulateWork(30, 150);
        var product = _products.FirstOrDefault(p => p.Id == id);
        if (product is null)
        {
            logger.LogWarning("Product not found: {ProductId}", id);
            return NotFound(new { message = $"Product {id} not found" });
        }
        return Ok(product);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] Product product)
    {
        logger.LogInformation("Creating product: {ProductName}", product.Name);
        await SimulateWork(80, 300);
        product.Id = Guid.NewGuid();
        product.CreatedAt = DateTime.UtcNow;
        _products.Add(product);
        logger.LogInformation("Product created: {ProductId}", product.Id);
        return CreatedAtAction(nameof(GetById), new { id = product.Id }, product);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] Product updated)
    {
        logger.LogInformation("Updating product: {ProductId}", id);
        await SimulateWork(60, 250);
        var existing = _products.FirstOrDefault(p => p.Id == id);
        if (existing is null) return NotFound();
        existing.Name = updated.Name;
        existing.Price = updated.Price;
        existing.Stock = updated.Stock;
        return Ok(existing);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        logger.LogInformation("Deleting product: {ProductId}", id);
        await SimulateWork(40, 100);
        var product = _products.FirstOrDefault(p => p.Id == id);
        if (product is null) return NotFound();
        _products.Remove(product);
        logger.LogInformation("Product deleted: {ProductId}", id);
        return NoContent();
    }

    /// <summary>
    /// Calls OpenTelemetryService to demonstrate distributed tracing
    /// </summary>
    [HttpGet("distributed-trace")]
    public async Task<IActionResult> DistributedTrace()
    {
        logger.LogInformation("Starting distributed trace call from ElasticApmService to OpenTelemetryService");
        await SimulateWork(20, 80);

        var otlpBaseUrl = configuration["DownstreamServices:OpenTelemetryService"];
        var client = httpClientFactory.CreateClient("OpenTelemetryService");

        try
        {
            var response = await client.GetAsync($"{otlpBaseUrl}/api/orders");
            var content = await response.Content.ReadAsStringAsync();
            logger.LogInformation("Received response from OpenTelemetryService: {StatusCode}", response.StatusCode);
            return Ok(new
            {
                source = "ElasticApmService",
                downstream = "OpenTelemetryService",
                downstreamStatus = (int)response.StatusCode,
                downstreamData = content
            });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to call OpenTelemetryService");
            return StatusCode(502, new { error = "Downstream call failed", details = ex.Message });
        }
    }

    private static async Task SimulateWork(int minMs, int maxMs)
    {
        var delay = _random.Next(minMs, maxMs);
        await Task.Delay(delay);
    }
}
