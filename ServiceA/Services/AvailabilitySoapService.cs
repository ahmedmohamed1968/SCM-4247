
using System.ServiceModel;
using Grpc.Core;
using ServiceB;

namespace ServiceA.Services;

[ServiceContract]
public interface IAvailabilitySoapService
{
    [OperationContract]
    Task<AvailabilitySoapResponse> GetAvailability(string resourceId);
}

public class AvailabilitySoapService : IAvailabilitySoapService
{
    private readonly InventoryService.InventoryServiceClient _client;

    public AvailabilitySoapService(
        InventoryService.InventoryServiceClient client)
    {
        _client = client;
    }

    public async Task<AvailabilitySoapResponse> GetAvailability(
        string resourceId)
    {
        if (string.IsNullOrWhiteSpace(resourceId))
        {
            throw new InvalidOperationException(
                "Resource ID is required.");
        }

        try
        {
            var result = await _client.GetAvailabilityAsync(
                new AvailabilityRequest
                {
                    ResourceId = resourceId
                });

            return new AvailabilitySoapResponse
            {
                ResourceId = result.ResourceId,
                Capacity = result.Capacity,
                Remaining = result.Remaining
            };
        }
        catch (RpcException ex)
        {
            if (ex.StatusCode == StatusCode.NotFound)
            {
                throw new InvalidOperationException(
                    "Invalid resource ID.");
            }

            throw new InvalidOperationException(
                "Inventory service is unavailable.");
        }
    }
}

public class AvailabilitySoapResponse
{
    public string ResourceId { get; set; } = "";
    public int Capacity { get; set; }
    public int Remaining { get; set; }
}
