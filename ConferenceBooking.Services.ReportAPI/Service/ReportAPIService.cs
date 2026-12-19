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

        public async Task<ResponseDto> CreateFrequencyRuleAsync(
    int reportId,
    ReportFrequencyRuleRequestDto request)
        {
            var response = new ResponseDto();

            if (request.DueDateOffsetDays < 0)
            {
                response.IsSuccess = false;
                response.Message = "Due date offset cannot be negative.";
                response.StatusCode = 400;
                return response;
            }

            try
            {
                using var connection = CreateConnection();

                var result = await connection.QuerySingleAsync<ReportFrequencyRuleDto>(
                    "dbo.usp_ReportFrequency_Create",
                    new
                    {
                        ReportId = reportId,
                        request.FrequencyType,
                        request.PeriodMode,
                        request.DueDateOffsetDays,
                        request.ScheduleConfigJson,
                        request.EffectiveFromUtc,
                        request.EffectiveToUtc,
                        request.VersionNo,
                        CreatedByUserId = (string?)null
                    },
                    commandType: CommandType.StoredProcedure);

                response.Result = result;
                response.Message = "Frequency rule created successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Error creating frequency rule for report {ReportId}.", reportId);

                response.IsSuccess = false;
                response.Message = ex.Message;
                response.StatusCode = 400;
            }

            return response;
        }

        public async Task<ResponseDto> UpdateFrequencyRuleAsync(
            long frequencyRuleId,
            ReportFrequencyRuleRequestDto request,
            byte[] rowVersion)
        {
            var response = new ResponseDto();

            if (request.DueDateOffsetDays < 0)
            {
                response.IsSuccess = false;
                response.Message = "Due date offset cannot be negative.";
                response.StatusCode = 400;
                return response;
            }

            try
            {
                using var connection = CreateConnection();

                var result = await connection.QuerySingleAsync<ReportFrequencyRuleDto>(
                    "dbo.usp_ReportFrequency_Update",
                    new
                    {
                        FrequencyRuleId = frequencyRuleId,
                        request.FrequencyType,
                        request.PeriodMode,
                        request.DueDateOffsetDays,
                        request.ScheduleConfigJson,
                        request.EffectiveFromUtc,
                        request.EffectiveToUtc,
                        //UpdatedByUserId = (string?)null,
                        RowVersion = rowVersion
                    },
                    commandType: CommandType.StoredProcedure);

                response.Result = result;
                response.Message = "Frequency rule updated successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Error updating frequency rule {FrequencyRuleId}.", frequencyRuleId);

                response.IsSuccess = false;
                response.Message = ex.Message;
                response.StatusCode = 400;
            }

            return response;
        }

        public async Task<ResponseDto> SetFrequencyRuleStatusAsync(
            long frequencyRuleId,
            bool isActive,
            byte[] rowVersion)
        {
            var response = new ResponseDto();

            try
            {
                using var connection = CreateConnection();

                var result = await connection.QuerySingleAsync<ReportFrequencyRuleDto>(
                    "dbo.usp_ReportFrequency_SetStatus",
                    new
                    {
                        FrequencyRuleId = frequencyRuleId,
                        IsActive = isActive,
                        //UpdatedByUserId = (string?)null,
                        RowVersion = rowVersion
                    },
                    commandType: CommandType.StoredProcedure);

                response.Result = result;
                response.Message = "Frequency rule status updated successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Error updating frequency rule status {FrequencyRuleId}.",
                    frequencyRuleId);

                response.IsSuccess = false;
                response.Message = ex.Message;
                response.StatusCode = 400;
            }

            return response;
        }

        public async Task<ResponseDto> GetFrequencyRuleByIdAsync(long frequencyRuleId)
        {
            var response = new ResponseDto();

            try
            {
                using var connection = CreateConnection();

                var result = await connection.QueryFirstOrDefaultAsync<ReportFrequencyRuleDto>(
                    "dbo.usp_ReportFrequency_GetById",
                    new { FrequencyRuleId = frequencyRuleId },
                    commandType: CommandType.StoredProcedure);

                if (result == null)
                {
                    response.IsSuccess = false;
                    response.Message = "Frequency rule not found.";
                    response.StatusCode = 404;
                    return response;
                }

                response.Result = result;
                response.Message = "Frequency rule retrieved successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Error retrieving frequency rule {FrequencyRuleId}.", frequencyRuleId);

                response.IsSuccess = false;
                response.Message = "Unable to retrieve frequency rule.";
                response.StatusCode = 500;
            }

            return response;
        }

        public async Task<ResponseDto> GetFrequencyRulesByReportAsync(
            int reportId,
            bool activeOnly)
        {
            var response = new ResponseDto();

            try
            {
                using var connection = CreateConnection();

                var result = await connection.QueryAsync<ReportFrequencyRuleDto>(
                    "dbo.usp_ReportFrequency_GetByReport",
                    new
                    {
                        ReportId = reportId,
                        ActiveOnly = activeOnly
                    },
                    commandType: CommandType.StoredProcedure);

                response.Result = result;
                response.Message = "Frequency rules retrieved successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Error retrieving frequency rules for report {ReportId}.", reportId);

                response.IsSuccess = false;
                response.Message = "Unable to retrieve frequency rules.";
                response.StatusCode = 500;
            }

            return response;
        }
    }
}
