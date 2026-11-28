namespace ConferenceBooking.Services.FeedbackAPI.Models.Dto
{
    public class FeedbackModuleDto
    {
        public int FeedbackModuleId { get; set; }
        public int FeedbackApplicationId { get; set; }
        public string ModuleCode { get; set; } = string.Empty;
        public string ModuleName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public DateTime? UpdatedAtUtc { get; set; }
    }
}