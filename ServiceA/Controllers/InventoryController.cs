
using Grpc.Core;
using Microsoft.AspNetCore.Mvc;
using ServiceB;

namespace ServiceA.Controllers;

[ApiController]
[Route("api/[controller]")]
public class InventoryController : ControllerBase
{
    private readonly InventoryService.InventoryServiceClient _client;

    public InventoryController(InventoryService.InventoryServiceClient client)
    {
        _client = client;
    }

    // GET: Get availability
    [HttpGet("{resourceId}")]
    public async Task<IActionResult> GetAvailability(string resourceId)
    {
        try
        {
            var response = await _client.GetAvailabilityAsync(
                new AvailabilityRequest { ResourceId = resourceId });

            return Ok(response);
        }
        catch (RpcException ex)
        {
            return HandleGrpcError(ex);
        }
    }

    // POST: Reserve
    [HttpPost("reserve")]
    public async Task<IActionResult> Reserve(ReservationRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.TransactionId) ||
            string.IsNullOrWhiteSpace(request.ResourceId) ||
            request.Quantity <= 0)
        {
            return BadRequest("Invalid reservation data.");
        }

        try
        {
            var response = await _client.ReserveAsync(request);

            if (!response.Success)
                return BadRequest(response);

            return Ok(response);
        }
        catch (RpcException ex)
        {
            return HandleGrpcError(ex);
        }
    }

    // PUT: Adjust reservation
    [HttpPut("adjust")]
    public async Task<IActionResult> Adjust(ReservationRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.TransactionId) ||
            string.IsNullOrWhiteSpace(request.ResourceId) ||
            request.Quantity <= 0)
        {
            return BadRequest("Invalid adjustment data.");
        }

        try
        {
            var response = await _client.AdjustAsync(request);

            if (!response.Success)
                return BadRequest(response);

            return Ok(response);
        }
        catch (RpcException ex)
        {
            return HandleGrpcError(ex);
        }
    }

    // DELETE: Release reservation
    [HttpDelete("release/{transactionId}")]
    public async Task<IActionResult> Release(string transactionId)
    {
        if (string.IsNullOrWhiteSpace(transactionId))
            return BadRequest("Transaction ID is required.");

        try
        {
            var response = await _client.ReleaseAsync(
                new ReleaseRequest { TransactionId = transactionId });

            if (!response.Success)
                return BadRequest(response);

            return Ok(response);
        }
        catch (RpcException ex)
        {
            return HandleGrpcError(ex);
        }
    }

    private IActionResult HandleGrpcError(RpcException ex)
    {
        if (ex.StatusCode == Grpc.Core.StatusCode.NotFound)
            return NotFound(ex.Status.Detail);

        return StatusCode(
            StatusCodes.Status503ServiceUnavailable,
            "Inventory service is unavailable.");
    }
}
