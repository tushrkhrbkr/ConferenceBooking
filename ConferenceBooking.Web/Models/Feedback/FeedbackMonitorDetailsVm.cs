namespace ConferenceBooking.Web.Models.Feedback
{
    public class FeedbackMonitorDetailsVm
    {
        public FeedbackMonitorSubmissionDto Submission { get; set; } = new();

        public string? NewStatus { get; set; }

        public string? FeedbackCategory { get; set; }

        public string? ActionRemarks { get; set; }
        public int? ReturnFeedbackApplicationId { get; set; }
        public string? ReturnStatus { get; set; }
        public string? ReturnCategory { get; set; }
        public string? ReturnSearchTerm { get; set; }
        public DateTime? ReturnFromDate { get; set; }
        public DateTime? ReturnToDate { get; set; }
        public int ReturnPageNumber { get; set; } = 1;
        public int ReturnPageSize { get; set; } = 20;
    }
}