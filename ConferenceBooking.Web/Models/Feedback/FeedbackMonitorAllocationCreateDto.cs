
namespace ConferenceBooking.Web.Models.Feedback
{
    public class FeedbackMonitorAllocationCreateDto
    {
        public string SubAdminUserId { get; set; } = string.Empty;
        public DateTime? EffectiveFromUtc { get; set; }
        public DateTime? EffectiveToUtc { get; set; }
    }
}
