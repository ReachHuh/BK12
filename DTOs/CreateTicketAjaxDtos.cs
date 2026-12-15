using System.ComponentModel.DataAnnotations;

namespace _bk12.DTOs
{
    public sealed class CreateTicketListJsonDto
    {
        [Range(1, int.MaxValue)]
        public int Page { get; set; } = 1;

        [Range(1, 100)]
        public int PageSize { get; set; } = 10;

        [StringLength(100)]
        public string Search { get; set; } = string.Empty;

        [StringLength(20)]
        public string Status { get; set; } = "all";
    }

    public sealed class RefundInactiveMatchJsonDto
    {
        [Range(1, int.MaxValue)]
        public int MatchId { get; set; }
    }

    public sealed class ReceiptTicketJsonDto
    {
        [Required, StringLength(100)]
        public string ReceiptId { get; set; } = string.Empty;
    }

    public sealed class ExternalRefLookupJsonDto
    {
        [Required, StringLength(150)]
        public string ExternalRef { get; set; } = string.Empty;
    }

    public sealed class AssignExternalRefTicketJsonDto
    {
        [Required, StringLength(150)]
        public string ExternalRef { get; set; } = string.Empty;

        [Range(1, int.MaxValue)]
        public int SaleId { get; set; }

        [Required]
        public string UserId { get; set; } = string.Empty;
    }
}
