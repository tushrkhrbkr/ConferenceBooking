namespace ConferenceBooking.Services.FeedbackAPI.Models.Dto
{
    public class FeedbackSubmissionHistoryDto
    {
        public long FeedbackSubmissionId { get; set; }

        public string FeedbackNumber { get; set; } = string.Empty;

        public List<FeedbackStatusHistoryItemDto> StatusHistory { get; set; }
            = new();

        public List<FeedbackAuditHistoryItemDto> AuditHistory { get; set; }
            = new();
    }

    public class FeedbackStatusHistoryItemDto
    {
        public long FeedbackStatusHistoryId { get; set; }

        public string? PreviousStatus { get; set; }

        public string NewStatus { get; set; } = string.Empty;

        public string? ActionRemarks { get; set; }

        public string ActionByUserId { get; set; } = string.Empty;
        public string? ActionByName { get; set; }

        public DateTime ActionAtUtc { get; set; }
    }

    public class FeedbackAuditHistoryItemDto
    {
        public long FeedbackAuditLogId { get; set; }

        public string ActionType { get; set; } = string.Empty;

        public string? OldValuesJson { get; set; }

        public string? NewValuesJson { get; set; }

        public string? ActionByUserId { get; set; }

        public string? ActionByName { get; set; }

        public DateTime ActionAtUtc { get; set; }
    }
}