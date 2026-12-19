namespace ConferenceBooking.Services.ReportAPI.Models.Dto
{
    public class ReportFrequencyRuleRequestDto
    {
        public string FrequencyType { get; set; } = string.Empty;
        public string PeriodMode { get; set; } = string.Empty;
        public int DueDateOffsetDays { get; set; }
        public string? ScheduleConfigJson { get; set; }
        public DateTime EffectiveFromUtc { get; set; }
        public DateTime? EffectiveToUtc { get; set; }
        public int VersionNo { get; set; }
    }
}