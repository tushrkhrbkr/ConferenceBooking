namespace ConferenceBooking.Web.Models.Feedback
{
    public class FeedbackModuleLookupDto
    {
        public int FeedbackModuleId { get; set; }
        public int FeedbackApplicationId { get; set; }
        public string ModuleCode { get; set; } = string.Empty;
        public string ModuleName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool IsActive { get; set; }
    }
}