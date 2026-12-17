
namespace ConferenceBooking.Web.Models.Feedback
{
    public class FeedbackReportData
    {
        public FeedbackSubmissionListDto Submission { get; set; } = new();

        public FeedbackMonitorSubmissionDto? MonitorSubmission { get; set; }

        public FeedbackSubmissionHistoryDto History { get; set; } = new();

        public List<FeedbackDocumentMetadataDto> Attachments { get; set; }
            = new();

        // Used when the report is generated from the user's own Details page.
        public string SubmittedByName { get; set; } = "-";
        public string Designation { get; set; } = "-";
        public string EmailAddress { get; set; } = "-";
        public string MobileNumber { get; set; } = "-";
    }
}
