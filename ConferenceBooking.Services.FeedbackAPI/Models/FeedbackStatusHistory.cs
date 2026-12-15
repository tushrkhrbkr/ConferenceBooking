
namespace ConferenceBooking.Services.FeedbackAPI.Models;

public class FeedbackStatusHistory
{
    public long FeedbackStatusHistoryId { get; set; }
    public long FeedbackSubmissionId { get; set; }
    public string? PreviousStatus { get; set; }
    public string NewStatus { get; set; } = string.Empty;
    public string? ActionRemarks { get; set; }
    public string ActionByUserId { get; set; } = string.Empty;
    public DateTime ActionAtUtc { get; set; }
}
