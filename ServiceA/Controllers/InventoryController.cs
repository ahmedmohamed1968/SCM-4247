
using Grpc.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using ServiceB;

namespace ServiceA.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class InventoryController : ControllerBase
{
    private readonly InventoryService.InventoryServiceClient _client;

    public InventoryController(InventoryService.InventoryServiceClient client)
    {
        _client = client;
    }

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

    [HttpPost("reserve")]
    [Authorize(Roles = "Admin")]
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

    [HttpPut("adjust")]
    [Authorize(Roles = "Admin")]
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

    [HttpDelete("release/{transactionId}")]
    [Authorize(Roles = "Admin")]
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

    [HttpPost("reset")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Reset()
    {
        try
        {
            var response = await _client.ResetAsync(new ResetRequest());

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
