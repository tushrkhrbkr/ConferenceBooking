namespace ConferenceBooking.Services.FeedbackAPI.Models.Dto
{
    public class FeedbackSubmissionCreateDto
    {
        public int FeedbackApplicationId { get; set; }

        public int? FeedbackModuleId { get; set; }

        public string Subject { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;
    }
}