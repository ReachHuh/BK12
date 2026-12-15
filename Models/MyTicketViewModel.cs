namespace _bk12.Models
{
    public class MyTicketViewModel
    {
        public int Sale_ID { get; set; }
        public Guid Ticket_UID { get; set; }

        public string? HomeClubName { get; set; }
        public string? HomeLogoURL { get; set; }
        public DateTime? Used_At { get; set; }
        public string? AwayClubName { get; set; }
        public string? AwayLogoURL { get; set; }

        public DateTime? Paid_At { get; set; }
    }
}
