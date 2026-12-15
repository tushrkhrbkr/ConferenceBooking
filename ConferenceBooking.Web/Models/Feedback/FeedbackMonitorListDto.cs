namespace ConferenceBooking.Web.Models.Feedback
{
    public class FeedbackMonitorListDto
    {
        public int TotalCount { get; set; }
        public int PageNumber { get; set; }
        public int PageSize { get; set; }
        public int TotalPages { get; set; }

        public List<FeedbackMonitorSubmissionDto> Submissions { get; set; }
            = new();
    }
}