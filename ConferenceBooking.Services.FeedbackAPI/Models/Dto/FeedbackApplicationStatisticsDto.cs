namespace ConferenceBooking.Services.FeedbackAPI.Models.Dto
{
    public class FeedbackApplicationStatisticsDto
    {
        public int FeedbackApplicationId { get; set; }
        public string ApplicationCode { get; set; } = string.Empty;
        public string ApplicationName { get; set; } = string.Empty;

        public int TotalCount { get; set; }
        public int OpenCount { get; set; }
        public int StashedCount { get; set; }
        public int ResolvedCount { get; set; }
        public int TrashCount { get; set; }
    }
}