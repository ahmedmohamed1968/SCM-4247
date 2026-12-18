
using Grpc.Core;
using ServiceB.Data;

namespace ServiceB.Services
{
    public class InventoryGrpcService : InventoryService.InventoryServiceBase
    {
        private readonly InventoryStore _store;

        public InventoryGrpcService(InventoryStore store)
        {
            _store = store;
        }

        public override Task<AvailabilityResponse> GetAvailability(
            AvailabilityRequest request,
            ServerCallContext context)
        {
            var resource = _store.GetById(request.ResourceId);

            if (resource == null)
            {
                throw new RpcException(
                    new Status(Grpc.Core.StatusCode.NotFound, "Resource not found"));
            }

            return Task.FromResult(new AvailabilityResponse
            {
                ResourceId = resource.ResourceId,
                Capacity = resource.InitialCapacity,
                Remaining = resource.AvailableCapacity
            });
        }

        public override Task<OperationResponse> Reserve(
            ReservationRequest request,
            ServerCallContext context)
        {
            bool success = _store.TryReserve(
                request.TransactionId,
                request.ResourceId,
                request.Quantity,
                out string error);

            var resource = _store.GetById(request.ResourceId);

            return Task.FromResult(new OperationResponse
            {
                Success = success,
                Message = success ? "Reservation successful" : error,
                Remaining = resource?.AvailableCapacity ?? 0
            });
        }

        public override Task<OperationResponse> Adjust(
            ReservationRequest request,
            ServerCallContext context)
        {
            bool success = _store.TryAdjust(
                request.TransactionId,
                request.ResourceId,
                request.Quantity,
                out string error,
                out int remaining);

            return Task.FromResult(new OperationResponse
            {
                Success = success,
                Message = success ? "Reservation adjusted successfully" : error,
                Remaining = remaining
            });
        }

        public override Task<OperationResponse> Release(
            ReleaseRequest request,
            ServerCallContext context)
        {
            bool success = _store.TryRelease(
                request.TransactionId,
                out string error,
                out int remaining);

            return Task.FromResult(new OperationResponse
            {
                Success = success,
                Message = success ? "Reservation released successfully" : error,
                Remaining = remaining
            });
        }

        public override Task<OperationResponse> Reset(
            ResetRequest request,
            ServerCallContext context)
        {
            _store.Reset();

            return Task.FromResult(new OperationResponse
            {
                Success = true,
                Message = "Inventory reset successfully",
                Remaining = 0
            });
        }
    }
}
