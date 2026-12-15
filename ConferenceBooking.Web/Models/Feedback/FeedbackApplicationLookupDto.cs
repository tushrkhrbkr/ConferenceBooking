namespace ConferenceBooking.Web.Models.Feedback
{
    public class FeedbackApplicationLookupDto
    {
        public int FeedbackApplicationId { get; set; }
        public string ApplicationCode { get; set; } = string.Empty;
        public string ApplicationName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool IsActive { get; set; }
    }
}