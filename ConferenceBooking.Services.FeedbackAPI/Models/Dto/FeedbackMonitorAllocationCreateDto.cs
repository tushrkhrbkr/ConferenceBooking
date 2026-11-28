namespace ConferenceBooking.Services.FeedbackAPI.Models.Dto
{
    public class FeedbackMonitorAllocationCreateDto
    {
        public string SubAdminUserId { get; set; } = string.Empty;

        // If omitted, the allocation starts immediately.
        public DateTime? EffectiveFromUtc { get; set; }

        // Null means no planned end date.
        public DateTime? EffectiveToUtc { get; set; }
    }
}