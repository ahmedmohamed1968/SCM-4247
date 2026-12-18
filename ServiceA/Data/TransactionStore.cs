
using ServiceA.Models;

namespace ServiceA.Data
{
    public class TransactionStore
    {
        private readonly List<Transaction> transactions = new List<Transaction>();

        private readonly object lockObject = new object();

        public bool Exists(string transactionId)
        {
            lock (lockObject)
            {
                return transactions.Any(t =>
                    t.TransactionId == transactionId);
            }
        }

        public Transaction? GetById(string transactionId)
        {
            lock (lockObject)
            {
                return transactions.FirstOrDefault(t =>
                    t.TransactionId == transactionId);
            }
        }

        public void Add(Transaction transaction)
        {
            lock (lockObject)
            {
                transactions.Add(transaction);
            }
        }

        public void Update(string transactionId, int newQuantity)
        {
            lock (lockObject)
            {
                Transaction? transaction = transactions.FirstOrDefault(t =>
                    t.TransactionId == transactionId);

                if (transaction != null)
                {
                    transaction.Quantity = newQuantity;
                    transaction.UpdatedAt = DateTime.UtcNow;
                }
            }
        }
        public List<Transaction> GetAll()
        {
            lock (lockObject)
            {
                return transactions.ToList();
            }
        }
        public void Cancel(string transactionId)
        {
            lock (lockObject)
            {
                Transaction? transaction = transactions.FirstOrDefault(t =>
                    t.TransactionId == transactionId);

                if (transaction != null)
                {
                    transaction.Status = "Cancelled";
                    transaction.UpdatedAt = DateTime.UtcNow;
                }
            }
        }
    }
}
