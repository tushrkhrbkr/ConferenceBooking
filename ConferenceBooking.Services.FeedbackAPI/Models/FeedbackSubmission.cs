
namespace ConferenceBooking.Services.FeedbackAPI.Models;

public class FeedbackSubmission
{
    public long FeedbackSubmissionId { get; set; }
    public string FeedbackNumber { get; set; } = string.Empty;
    public int FeedbackApplicationId { get; set; }
    public int? FeedbackModuleId { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string SubmittedByUserId { get; set; } = string.Empty;
    public DateTime SubmittedAtUtc { get; set; }
    public string CurrentStatus { get; set; } = "Open";
    public string? FeedbackCategory { get; set; }
    public string? ResolvedByUserId { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
    public bool IsActive { get; set; } = true;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}
