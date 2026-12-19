namespace ConferenceBooking.Web.Models.Feedback
{
    public class FeedbackApplicationUpsertDto
    {
        public string ApplicationCode { get; set; } = string.Empty;
        public string ApplicationName { get; set; } = string.Empty;
        public string? Description { get; set; }
    }
}