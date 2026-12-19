        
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
    }
}