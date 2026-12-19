namespace ConferenceBooking.Services.ReportAPI.Models.Dto
{
    public class ReportConfigurationRequestDto
    {
        public string ReportCode { get; set; } = string.Empty;
        public string ReportName { get; set; } = string.Empty;
        public string? Description { get; set; }
    }
}
