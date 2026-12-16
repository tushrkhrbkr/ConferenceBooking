namespace ConferenceBooking.Web.Models.Feedback
{
    public class FeedbackMonitorDetailsVm
    {
        public FeedbackMonitorSubmissionDto Submission { get; set; } = new();

        public string? NewStatus { get; set; }

        public string? FeedbackCategory { get; set; }

        public string? ActionRemarks { get; set; }
    }
}