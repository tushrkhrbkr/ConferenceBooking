namespace ConferenceBooking.Services.FeedbackAPI.Models.Dto
{
    public class FeedbackApplicationDto
    {
        public int FeedbackApplicationId { get; set; }
        public string ApplicationCode { get; set; } = string.Empty;
        public string ApplicationName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public DateTime? UpdatedAtUtc { get; set; }
    }
}