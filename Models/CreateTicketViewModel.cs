namespace _bk12.Models
{
    public sealed class CreateTicketViewModel
    {
        public List<CreateTicketTransactionRow> Transactions { get; set; } = new();
    }

    public sealed class CreateTicketTransactionRow
    {
        public int SaleId { get; set; }
        public string ReceiptId { get; set; } = string.Empty;
        public string ExternalRef { get; set; } = string.Empty;
        public string UserId { get; set; } = string.Empty;
        public string Customer { get; set; } = string.Empty;
        public int MatchId { get; set; }
        public int MatchInactive { get; set; }
        public string Status { get; set; } = string.Empty;
        public int TicketCount { get; set; }
        public decimal Amount { get; set; }
    }
}