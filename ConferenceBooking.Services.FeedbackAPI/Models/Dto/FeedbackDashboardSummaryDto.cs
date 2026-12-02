namespace ConferenceBooking.Services.FeedbackAPI.Models.Dto
{
    public class FeedbackDashboardSummaryDto
    {
        public int TotalCount { get; set; }
        public int OpenCount { get; set; }
        public int StashedCount { get; set; }
        public int ResolvedCount { get; set; }
        public int TrashCount { get; set; }
    }
}