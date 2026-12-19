namespace ConferenceBooking.Services.ReportAPI.Models.Dto
{
    public class ReportFrequencyRuleDto
    {
        public long FrequencyRuleId { get; set; }
        public int ReportId { get; set; }
        public string FrequencyType { get; set; } = string.Empty;
        public string PeriodMode { get; set; } = string.Empty;
        public int DueDateOffsetDays { get; set; }
        public string? ScheduleConfigJson { get; set; }
        public DateTime EffectiveFromUtc { get; set; }
        public DateTime? EffectiveToUtc { get; set; }
        public int VersionNo { get; set; }
        public bool IsActive { get; set; }
        public string? CreatedByUserId { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    }
}