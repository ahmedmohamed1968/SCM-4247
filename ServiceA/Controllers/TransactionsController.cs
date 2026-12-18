
using Grpc.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using ServiceA.Data;
using ServiceA.Models;
using ServiceB;

namespace ServiceA.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class TransactionsController : ControllerBase
    {
        private readonly TransactionStore _store;
        private readonly InventoryService.InventoryServiceClient _client;
        private readonly ServiceA.Data.WebSocketManager _webSocketManager;

        public TransactionsController(
            TransactionStore store,
            InventoryService.InventoryServiceClient client,
            ServiceA.Data.WebSocketManager webSocketManager)
        {
            _store = store;
            _client = client;
            _webSocketManager = webSocketManager;
        }

        // POST: api/transactions
        [HttpPost]
        public async Task<IActionResult> Create(TransactionRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.TransactionId) ||
                string.IsNullOrWhiteSpace(request.ResourceId) ||
                request.Quantity <= 0)
            {
                return BadRequest("Invalid transaction data.");
            }

            if (_store.Exists(request.TransactionId))
            {
                return Conflict("Transaction ID already exists.");
            }

            try
            {
                var response = await _client.ReserveAsync(
                    new ReservationRequest
                    {
                        TransactionId = request.TransactionId,
                        ResourceId = request.ResourceId,
                        Quantity = request.Quantity
                    });

                if (!response.Success)
                    return BadRequest(response);

                var transaction = new Transaction
                {
                    TransactionId = request.TransactionId,
                    ResourceId = request.ResourceId,
                    Quantity = request.Quantity,
                    Status = "Active"
                };

                _store.Add(transaction);

                await SendNotification(
                    transaction.TransactionId,
                    transaction.ResourceId,
                    "created",
                    response.Remaining
                );

                return CreatedAtAction(
                    nameof(GetById),
                    new { transactionId = transaction.TransactionId },
                    transaction);
            }
            catch (RpcException ex)
            {
                return HandleGrpcError(ex);
            }
        }

        // GET: api/transactions/{transactionId}
        [HttpGet("{transactionId}")]
        public IActionResult GetById(string transactionId)
        {
            var transaction = _store.GetById(transactionId);

            if (transaction == null)
                return NotFound("Transaction not found.");

            return Ok(transaction);
        }

        // PUT: api/transactions/{transactionId}
        [HttpPut("{transactionId}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Update(
            string transactionId,
            TransactionRequest request)
        {
            var transaction = _store.GetById(transactionId);

            if (transaction == null)
                return NotFound("Transaction not found.");

            if (transaction.Status != "Active")
                return BadRequest("Cannot update a cancelled transaction.");

            if (string.IsNullOrWhiteSpace(request.ResourceId) ||
                request.Quantity <= 0)
            {
                return BadRequest("Invalid transaction data.");
            }

            if (request.ResourceId != transaction.ResourceId)
                return BadRequest("Changing the resource is not supported.");

            try
            {
                var response = await _client.AdjustAsync(
                    new ReservationRequest
                    {
                        TransactionId = transactionId,
                        ResourceId = request.ResourceId,
                        Quantity = request.Quantity
                    });

                if (!response.Success)
                    return BadRequest(response);

                _store.Update(transactionId, request.Quantity);

                await SendNotification(
                    transactionId,
                    transaction.ResourceId,
                    "updated",
                    response.Remaining
                );

                return Ok(_store.GetById(transactionId));
            }
            catch (RpcException ex)
            {
                return HandleGrpcError(ex);
            }
        }

        // DELETE: api/transactions/{transactionId}
        [HttpDelete("{transactionId}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Delete(string transactionId)
        {
            var transaction = _store.GetById(transactionId);

            if (transaction == null)
                return NotFound("Transaction not found.");

            if (transaction.Status != "Active")
                return BadRequest("Transaction is already cancelled.");

            try
            {
                var response = await _client.ReleaseAsync(
                    new ReleaseRequest
                    {
                        TransactionId = transactionId
                    });

                if (!response.Success)
                    return BadRequest(response);

                _store.Cancel(transactionId);

                await SendNotification(
                    transactionId,
                    transaction.ResourceId,
                    "cancelled",
                    response.Remaining
                );

                return Ok(_store.GetById(transactionId));
            }
            catch (RpcException ex)
            {
                return HandleGrpcError(ex);
            }
        }

        // GET: api/transactions
        [HttpGet]
        public IActionResult GetAll()
        {
            var transactions = _store.GetAll();
            return Ok(transactions);
        }

        private async Task SendNotification(
            string transactionId,
            string resourceId,
            string eventType,
            int remainingCapacity)
        {
            try
            {
                await _webSocketManager.NotifyAsync(
                    resourceId,
                    new
                    {
                        transactionId = transactionId,
                        resourceId = resourceId,
                        eventType = eventType,
                        remainingCapacity = remainingCapacity
                    });
            }
            catch (Exception)
            {
                // WebSocket failure should not affect REST operations.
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
}
