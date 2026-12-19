using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;
using ConferenceBooking.Services.ReportAPI.Models.Dto;
using ConferenceBooking.Services.ReportAPI.Service.IService;

namespace ConferenceBooking.Services.ReportAPI.Service
{
    public class ReportAPIService : IReportAPIService
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<ReportAPIService> _logger;

        public ReportAPIService(
            IConfiguration configuration,
            ILogger<ReportAPIService> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        private IDbConnection CreateConnection()
        {
            return new SqlConnection(
                _configuration.GetConnectionString("DefaultConnection"));
        }

        public async Task<ResponseDto> CreateReportAsync(
            ReportConfigurationRequestDto request)
        {
            var response = new ResponseDto();

            try
            {
                using var connection = CreateConnection();

                var result = await connection.QuerySingleAsync<ReportConfigurationDto>(
                    "dbo.usp_Report_Create",
                    new
                    {
                        request.ReportCode,
                        request.ReportName,
                        request.Description,
                        CreatedByUserId = (string?)null
                    },
                    commandType: CommandType.StoredProcedure);

                response.Result = result;
                response.Message = "Report created successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating report.");

                response.IsSuccess = false;
                response.Message = ex.Message;
                response.StatusCode = 400;
            }

            return response;
        }

        public async Task<ResponseDto> UpdateReportAsync(
            int reportId,
            ReportConfigurationRequestDto request,
            byte[] rowVersion)
        {
            var response = new ResponseDto();

            try
            {
                using var connection = CreateConnection();

                var result = await connection.QuerySingleAsync<ReportConfigurationDto>(
                    "dbo.usp_Report_Update",
                    new
                    {
                        ReportId = reportId,
                        request.ReportCode,
                        request.ReportName,
                        request.Description,
                        UpdatedByUserId = (string?)null,
                        RowVersion = rowVersion
                    },
                    commandType: CommandType.StoredProcedure);

                response.Result = result;
                response.Message = "Report updated successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Error updating report {ReportId}.", reportId);

                response.IsSuccess = false;
                response.Message = ex.Message;
                response.StatusCode = 400;
            }

            return response;
        }

        public async Task<ResponseDto> SetReportStatusAsync(
            int reportId,
            bool isActive,
            byte[] rowVersion)
        {
            var response = new ResponseDto();

            try
            {
                using var connection = CreateConnection();

                var result = await connection.QuerySingleAsync<ReportConfigurationDto>(
                    "dbo.usp_Report_SetStatus",
                    new
                    {
                        ReportId = reportId,
                        IsActive = isActive,
                        UpdatedByUserId = (string?)null,
                        RowVersion = rowVersion
                    },
                    commandType: CommandType.StoredProcedure);

                response.Result = result;
                response.Message = "Report status updated successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Error updating report status for {ReportId}.", reportId);

                response.IsSuccess = false;
                response.Message = ex.Message;
                response.StatusCode = 400;
            }

            return response;
        }

        public async Task<ResponseDto> GetReportByIdAsync(int reportId)
        {
            var response = new ResponseDto();

            try
            {
                using var connection = CreateConnection();

                var result = await connection.QueryFirstOrDefaultAsync<ReportConfigurationDto>(
                    "dbo.usp_Report_GetById",
                    new { ReportId = reportId },
                    commandType: CommandType.StoredProcedure);

                if (result == null)
                {
                    response.IsSuccess = false;
                    response.Message = "Report not found.";
                    response.StatusCode = 404;
                    return response;
                }

                response.Result = result;
                response.Message = "Report retrieved successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Error retrieving report {ReportId}.", reportId);

                response.IsSuccess = false;
                response.Message = "Unable to retrieve report.";
                response.StatusCode = 500;
            }

            return response;
        }

        public async Task<ResponseDto> GetAllReportsAsync(bool activeOnly)
        {
            var response = new ResponseDto();

            try
            {
                using var connection = CreateConnection();

                var result = await connection.QueryAsync<ReportConfigurationDto>(
                    "dbo.usp_Report_GetAll",
                    new { ActiveOnly = activeOnly },
                    commandType: CommandType.StoredProcedure);

                response.Result = result;
                response.Message = "Reports retrieved successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving reports.");

                response.IsSuccess = false;
                response.Message = "Unable to retrieve reports.";
                response.StatusCode = 500;
            }

            return response;
        }
    }
}
