
using ServiceB.Models;

namespace ServiceB.Data
{
    public class InventoryStore
    {
        private readonly List<Resource> resources;
        private readonly List<Reservation> reservations;
        private readonly object lockObject = new object();

        public InventoryStore()
        {
            resources = new List<Resource>
            {
                new Resource
                {
                    ResourceId = "4247-R1",
                    InitialCapacity = 4267,
                    AvailableCapacity = 4267
                },
                new Resource
                {
                    ResourceId = "4247-R2",
                    InitialCapacity = 4272,
                    AvailableCapacity = 4272
                },
                new Resource
                {
                    ResourceId = "4247-R3",
                    InitialCapacity = 4277,
                    AvailableCapacity = 4277
                }
            };

            reservations = new List<Reservation>();
        }

        public List<Resource> GetAll()
        {
            lock (lockObject)
            {
                return resources.Select(r => new Resource
                {
                    ResourceId = r.ResourceId,
                    InitialCapacity = r.InitialCapacity,
                    AvailableCapacity = r.AvailableCapacity
                }).ToList();
            }
        }

        public Resource? GetById(string resourceId)
        {
            lock (lockObject)
            {
                Resource? resource = resources.FirstOrDefault(
                    r => r.ResourceId == resourceId);

                if (resource == null)
                    return null;

                return new Resource
                {
                    ResourceId = resource.ResourceId,
                    InitialCapacity = resource.InitialCapacity,
                    AvailableCapacity = resource.AvailableCapacity
                };
            }
        }

        public bool TryReserve(
            string transactionId,
            string resourceId,
            int quantity,
            out string error)
        {
            lock (lockObject)
            {
                error = "";

                if (string.IsNullOrWhiteSpace(transactionId))
                {
                    error = "Invalid transaction ID";
                    return false;
                }

                if (quantity <= 0)
                {
                    error = "Quantity must be greater than zero";
                    return false;
                }

                if (reservations.Any(r => r.TransactionId == transactionId))
                {
                    error = "Transaction already exists";
                    return false;
                }

                Resource? resource = resources.FirstOrDefault(
                    r => r.ResourceId == resourceId);

                if (resource == null)
                {
                    error = "Resource not found";
                    return false;
                }

                int minimum = resourceId == "4247-R1" ? 2 : 0;

                if (resource.AvailableCapacity - quantity < minimum)
                {
                    error = "Insufficient capacity";
                    return false;
                }

                resource.AvailableCapacity -= quantity;

                reservations.Add(new Reservation
                {
                    TransactionId = transactionId,
                    ResourceId = resourceId,
                    Quantity = quantity,
                    IsActive = true
                });

                return true;
            }
        }

        public bool TryAdjust(
            string transactionId,
            string resourceId,
            int newQuantity,
            out string error,
            out int remaining)
        {
            lock (lockObject)
            {
                error = "";
                remaining = 0;

                if (string.IsNullOrWhiteSpace(transactionId))
                {
                    error = "Invalid transaction ID";
                    return false;
                }

                if (string.IsNullOrWhiteSpace(resourceId))
                {
                    error = "Invalid resource ID";
                    return false;
                }

                if (newQuantity <= 0)
                {
                    error = "Quantity must be greater than zero";
                    return false;
                }

                Reservation? reservation = reservations.FirstOrDefault(
                    r => r.TransactionId == transactionId && r.IsActive);

                if (reservation == null)
                {
                    error = "Active reservation not found";
                    return false;
                }

                if (reservation.ResourceId != resourceId)
                {
                    error = "Resource ID does not match the reservation";
                    return false;
                }

                Resource? resource = resources.FirstOrDefault(
                    r => r.ResourceId == reservation.ResourceId);

                if (resource == null)
                {
                    error = "Resource not found";
                    return false;
                }

                int difference = newQuantity - reservation.Quantity;
                int minimum = resource.ResourceId == "4247-R1" ? 2 : 0;

                if (resource.AvailableCapacity - difference < minimum)
                {
                    error = "Insufficient capacity";
                    remaining = resource.AvailableCapacity;
                    return false;
                }

                resource.AvailableCapacity -= difference;
                reservation.Quantity = newQuantity;
                remaining = resource.AvailableCapacity;

                return true;
            }
        }

        public bool TryRelease(
            string transactionId,
            out string error,
            out int remaining)
        {
            lock (lockObject)
            {
                error = "";
                remaining = 0;

                if (string.IsNullOrWhiteSpace(transactionId))
                {
                    error = "Invalid transaction ID";
                    return false;
                }

                Reservation? reservation = reservations.FirstOrDefault(
                    r => r.TransactionId == transactionId);

                if (reservation == null || !reservation.IsActive)
                {
                    error = "Reservation already released or not found";
                    return false;
                }

                Resource? resource = resources.FirstOrDefault(
                    r => r.ResourceId == reservation.ResourceId);

                if (resource == null)
                {
                    error = "Resource not found";
                    return false;
                }

                resource.AvailableCapacity += reservation.Quantity;
                reservation.IsActive = false;
                remaining = resource.AvailableCapacity;

                return true;
            }
        }

        public void Reset()
        {
            lock (lockObject)
            {
                foreach (var resource in resources)
                {
                    resource.AvailableCapacity = resource.InitialCapacity;
                }

                foreach (var reservation in reservations)
                {
                    reservation.IsActive = false;
                }
            }
        }
    }
}
