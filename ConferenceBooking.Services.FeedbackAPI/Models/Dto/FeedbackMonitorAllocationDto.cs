namespace ConferenceBooking.Services.FeedbackAPI.Models.Dto
{
    public class FeedbackMonitorAllocationDto
    {
        public long ApplicationMonitorAllocationId { get; set; }
        public int FeedbackApplicationId { get; set; }
        public string ApplicationName { get; set; } = string.Empty;
        public string SubAdminUserId { get; set; } = string.Empty;
        public DateTime EffectiveFromUtc { get; set; }
        public DateTime? EffectiveToUtc { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAtUtc { get; set; }
    }
}