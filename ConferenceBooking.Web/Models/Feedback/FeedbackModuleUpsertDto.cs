namespace ConferenceBooking.Web.Models.Feedback
{
    public class FeedbackModuleUpsertDto
    {
        public string ModuleCode { get; set; } = string.Empty;
        public string ModuleName { get; set; } = string.Empty;
        public string? Description { get; set; }
    }
}