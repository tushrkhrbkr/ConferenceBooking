namespace ConferenceBooking.Services.FeedbackAPI.Models.Dto
{
    public class FeedbackApplicationUpsertDto
    {
        public string ApplicationCode { get; set; } = string.Empty;
        public string ApplicationName { get; set; } = string.Empty;
        public string? Description { get; set; }
    }
}