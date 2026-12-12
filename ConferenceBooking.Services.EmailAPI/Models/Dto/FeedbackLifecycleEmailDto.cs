
namespace ConferenceBooking.Services.EmailAPI.Models.Dto
{
    public class FeedbackLifecycleEmailDto
    {
        public string RecipientName { get; set; } = string.Empty;

        public string SubmittedByName { get; set; } = string.Empty;

        public string FeedbackNumber { get; set; } = string.Empty;

        public string ApplicationName { get; set; } = string.Empty;

        public string Subject { get; set; } = string.Empty;

        public string CurrentStatus { get; set; } = string.Empty;

        public string FeedbackCategory { get; set; } = string.Empty;

        public string ActionBy { get; set; } = string.Empty;

        public string ActionRemarks { get; set; } = string.Empty;

        public string SubmittedOn { get; set; } = string.Empty;
    }
}
