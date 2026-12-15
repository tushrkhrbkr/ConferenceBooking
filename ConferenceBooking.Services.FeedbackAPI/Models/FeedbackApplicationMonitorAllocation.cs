
namespace ConferenceBooking.Services.FeedbackAPI.Models;

public class FeedbackApplicationMonitorAllocation
{
    public long ApplicationMonitorAllocationId { get; set; }
    public int FeedbackApplicationId { get; set; }
    public string SubAdminUserId { get; set; } = string.Empty;
    public DateTime EffectiveFromUtc { get; set; }
    public DateTime? EffectiveToUtc { get; set; }
    public bool IsActive { get; set; } = true;
    public string? CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}
