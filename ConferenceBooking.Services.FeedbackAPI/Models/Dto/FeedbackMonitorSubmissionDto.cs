namespace ConferenceBooking.Services.FeedbackAPI.Models.Dto
{
    public class FeedbackMonitorSubmissionDto
    {
        public long FeedbackSubmissionId { get; set; }

        public string FeedbackNumber { get; set; } = string.Empty;

        public int FeedbackApplicationId { get; set; }

        public string ApplicationName { get; set; } = string.Empty;

        public int? FeedbackModuleId { get; set; }

        public string? ModuleName { get; set; }

        public string Subject { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public string SubmittedByUserId { get; set; } = string.Empty;

        public string SubmittedByName { get; set; } = string.Empty;

        public string Designation { get; set; } = string.Empty;

        public string EmailAddress { get; set; } = string.Empty;

        public string MobileNumber { get; set; } = string.Empty;

        public DateTime SubmittedAtUtc { get; set; }

        public string CurrentStatus { get; set; } = string.Empty;

        public string? FeedbackCategory { get; set; }
    }
}