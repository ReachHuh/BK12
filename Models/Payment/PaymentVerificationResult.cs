namespace _bk12.Models.Payment
{
    public class PaymentVerificationResult
    {
        public bool Success { get; set; }
        public string Status { get; set; } = "Pending";
        public string Message { get; set; } = string.Empty;
        public string? ReceiptId { get; set; }
        public string? TransactionHash { get; set; }
        public decimal? OrderAmount { get; set; }
        public decimal? PaidAmount { get; set; }
        public string? Currency { get; set; }
        public DateTime? PaidAtUtc { get; set; }
        public int? MatchId { get; set; }
    }
}
