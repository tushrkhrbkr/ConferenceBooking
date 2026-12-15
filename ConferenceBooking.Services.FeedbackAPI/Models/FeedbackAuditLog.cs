
namespace ConferenceBooking.Services.FeedbackAPI.Models;

public class FeedbackAuditLog
{
    public long FeedbackAuditLogId { get; set; }
    public string EntityName { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string ActionType { get; set; } = string.Empty;
    public string? OldValuesJson { get; set; }
    public string? NewValuesJson { get; set; }
    public string? ActionByUserId { get; set; }
    public DateTime ActionAtUtc { get; set; }
}
