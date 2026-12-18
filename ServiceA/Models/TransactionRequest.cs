
namespace ServiceA.Models
{
    public class TransactionRequest
    {
        public string TransactionId { get; set; } = "";

        public string ResourceId { get; set; } = "";

        public int Quantity { get; set; }
    }
}
