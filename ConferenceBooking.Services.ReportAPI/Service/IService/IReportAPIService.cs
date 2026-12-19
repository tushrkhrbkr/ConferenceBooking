        
using ConferenceBooking.Services.ReportAPI.Models.Dto;

namespace ConferenceBooking.Services.ReportAPI.Service.IService
{
    public interface IReportAPIService
    {
        Task<ResponseDto> CreateReportAsync(
            ReportConfigurationRequestDto request);

        Task<ResponseDto> UpdateReportAsync(
            int reportId,
            ReportConfigurationRequestDto request,
            byte[] rowVersion);

        Task<ResponseDto> SetReportStatusAsync(
            int reportId,
            bool isActive,
            byte[] rowVersion);

        Task<ResponseDto> GetReportByIdAsync(int reportId);

        Task<ResponseDto> GetAllReportsAsync(bool activeOnly);

        Task<ResponseDto> CreateFrequencyRuleAsync(int reportId, ReportFrequencyRuleRequestDto request);

        Task<ResponseDto> UpdateFrequencyRuleAsync(
            long frequencyRuleId,
            ReportFrequencyRuleRequestDto request,
            byte[] rowVersion);

        Task<ResponseDto> SetFrequencyRuleStatusAsync(
            long frequencyRuleId,
            bool isActive,
            byte[] rowVersion);

        Task<ResponseDto> GetFrequencyRuleByIdAsync(long frequencyRuleId);

        Task<ResponseDto> GetFrequencyRulesByReportAsync(
            int reportId,
            bool activeOnly);
    }
}