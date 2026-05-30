using Microsoft.AspNetCore.Mvc;
using OpenTelemetryService.Models;
using System.Diagnostics;

namespace OpenTelemetryService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OrdersController(ILogger<OrdersController> logger, IHttpClientFactory httpClientFactory, IConfiguration configuration) : ControllerBase
{
    private static readonly List<Order> _orders =
    [
        new() { CustomerName = "Alice", Items = ["Laptop", "Mouse"], TotalAmount = 1029.98m, Status = "Completed" },
        new() { CustomerName = "Bob", Items = ["Keyboard"], TotalAmount = 79.99m, Status = "Processing" },
        new() { CustomerName = "Charlie", Items = ["Mouse", "Keyboard"], TotalAmount = 109.98m, Status = "Pending" }
    ];

    private static readonly Random _random = new();

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        logger.LogInformation("Getting all orders. Count: {Count}, TraceId: {TraceId}",
            _orders.Count, Activity.Current?.TraceId.ToString());
        await SimulateWork(50, 200);
        return Ok(_orders);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        logger.LogInformation("Getting order by id: {OrderId}", id);
        await SimulateWork(30, 150);
        var order = _orders.FirstOrDefault(o => o.Id == id);
        if (order is null)
        {
            logger.LogWarning("Order not found: {OrderId}", id);
            return NotFound(new { message = $"Order {id} not found" });
        }
        return Ok(order);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] Order order)
    {
        logger.LogInformation("Creating order for customer: {CustomerName}", order.CustomerName);
        await SimulateWork(80, 300);
        order.Id = Guid.NewGuid();
        order.CreatedAt = DateTime.UtcNow;
        order.Status = "Pending";
        _orders.Add(order);
        logger.LogInformation("Order created: {OrderId}", order.Id);
        return CreatedAtAction(nameof(GetById), new { id = order.Id }, order);
    }

    [HttpPut("{id:guid}/status")]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] string status)
    {
        logger.LogInformation("Updating order status: {OrderId} -> {Status}", id, status);
        await SimulateWork(60, 200);
        var order = _orders.FirstOrDefault(o => o.Id == id);
        if (order is null) return NotFound();
        order.Status = status;
        return Ok(order);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        logger.LogInformation("Deleting order: {OrderId}", id);
        await SimulateWork(40, 100);
        var order = _orders.FirstOrDefault(o => o.Id == id);
        if (order is null) return NotFound();
        _orders.Remove(order);
        return NoContent();
    }

    /// <summary>
    /// Calls ElasticApmService to demonstrate distributed tracing
    /// </summary>
    [HttpGet("distributed-trace")]
    public async Task<IActionResult> DistributedTrace()
    {
        logger.LogInformation("Starting distributed trace call from OpenTelemetryService to ElasticApmService");
        await SimulateWork(20, 80);

        var elasticBaseUrl = configuration["DownstreamServices:ElasticApmService"];
        var client = httpClientFactory.CreateClient("ElasticApmService");

        try
        {
            var response = await client.GetAsync($"{elasticBaseUrl}/api/products");
            var content = await response.Content.ReadAsStringAsync();
            logger.LogInformation("Received response from ElasticApmService: {StatusCode}", response.StatusCode);
            return Ok(new
            {
                source = "OpenTelemetryService",
                downstream = "ElasticApmService",
                downstreamStatus = (int)response.StatusCode,
                downstreamData = content
            });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to call ElasticApmService");
            return StatusCode(502, new { error = "Downstream call failed", details = ex.Message });
        }
    }

    private static async Task SimulateWork(int minMs, int maxMs)
    {
        var delay = _random.Next(minMs, maxMs);
        await Task.Delay(delay);
    }
}
