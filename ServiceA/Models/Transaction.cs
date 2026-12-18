
namespace ServiceA.Models
{
    public class Transaction
    {
        public string TransactionId { get; set; } = "";

        public string ResourceId { get; set; } = "";

        public int Quantity { get; set; }

        public string Status { get; set; } = "Active";

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
