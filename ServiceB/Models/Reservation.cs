
namespace ServiceB.Models
{
    public class Reservation
    {
        public string TransactionId { get; set; } = "";

        public string ResourceId { get; set; } = "";

        public int Quantity { get; set; }

        public bool IsActive { get; set; }
    }
}
