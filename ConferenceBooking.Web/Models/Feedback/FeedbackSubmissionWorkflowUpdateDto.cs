namespace ConferenceBooking.Web.Models.Feedback
{
    public class FeedbackSubmissionWorkflowUpdateDto
    {
        public string? NewStatus { get; set; }
        public string? FeedbackCategory { get; set; }
        public string? ActionRemarks { get; set; }
    }
}