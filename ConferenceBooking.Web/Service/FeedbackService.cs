
using ConferenceBooking.Web.Models;
using ConferenceBooking.Web.Models.Feedback;
using ConferenceBooking.Web.Service.IService;
using ConferenceBooking.Web.Utility;

namespace ConferenceBooking.Web.Service
{
    public class FeedbackService : IFeedbackService
    {
        private readonly IBaseService _baseService;

        public FeedbackService(IBaseService baseService)
        {
            _baseService = baseService;
        }

        public async Task<ResponseDto?> GetApplicationsAsync(
            bool includeInactive = false)
        {
            return await _baseService.SendAsync(new RequestDto
            {
                ApiType = SD.ApiType.GET,
                Url = SD.FeedbackAPIBase +
                      "/api/feedback/configuration/applications" +
                      (includeInactive ? "?includeInactive=true" : "")
            });
        }

        public async Task<ResponseDto?> GetModulesAsync(
            int feedbackApplicationId,
            bool includeInactive = false)
        {
            return await _baseService.SendAsync(new RequestDto
            {
                ApiType = SD.ApiType.GET,
                Url = SD.FeedbackAPIBase +
                      $"/api/feedback/configuration/applications/{feedbackApplicationId}/modules" +
                      (includeInactive ? "?includeInactive=true" : "")
            });
        }

        public async Task<ResponseDto?> CreateSubmissionAsync(
            FeedbackSubmissionCreateDto request)
        {
            return await _baseService.SendAsync(new RequestDto
            {
                ApiType = SD.ApiType.POST,
                Url = SD.FeedbackAPIBase +
                      "/api/feedback/submissions",
                Data = request
            });
        }

        public async Task<ResponseDto?> GetMySubmissionsAsync()
        {
            return await _baseService.SendAsync(new RequestDto
            {
                ApiType = SD.ApiType.GET,
                Url = SD.FeedbackAPIBase +
                      "/api/feedback/submissions/mine"
            });
        }

        public async Task<ResponseDto?> GetMySubmissionByIdAsync(
            long feedbackSubmissionId)
        {
            return await _baseService.SendAsync(new RequestDto
            {
                ApiType = SD.ApiType.GET,
                Url = SD.FeedbackAPIBase +
                      $"/api/feedback/submissions/{feedbackSubmissionId}"
            });
        }

        public async Task<ResponseDto?> GetSubmissionHistoryAsync(
            long feedbackSubmissionId)
        {
            return await _baseService.SendAsync(new RequestDto
            {
                ApiType = SD.ApiType.GET,
                Url = SD.FeedbackAPIBase +
                      $"/api/feedback/submissions/{feedbackSubmissionId}/history"
            });
        }

        public async Task<ResponseDto?> GetMonitorSubmissionsAsync(
    int? feedbackApplicationId = null,
    string? status = null,
    string? category = null,
    string? searchTerm = null,
    DateTime? fromDate = null,
    DateTime? toDate = null,
    int pageNumber = 1,
    int pageSize = 20)
        {
            var query = System.Web.HttpUtility.ParseQueryString(string.Empty);

            if (feedbackApplicationId.HasValue)
                query["feedbackApplicationId"] = feedbackApplicationId.Value.ToString();

            if (!string.IsNullOrWhiteSpace(status))
                query["status"] = status;

            if (!string.IsNullOrWhiteSpace(category))
                query["category"] = category;

            if (!string.IsNullOrWhiteSpace(searchTerm))
                query["searchTerm"] = searchTerm;

            if (fromDate.HasValue)
                query["fromDate"] = fromDate.Value.ToString("yyyy-MM-dd");

            if (toDate.HasValue)
                query["toDate"] = toDate.Value.ToString("yyyy-MM-dd");

            query["pageNumber"] = pageNumber.ToString();
            query["pageSize"] = pageSize.ToString();

            return await _baseService.SendAsync(new RequestDto
            {
                ApiType = SD.ApiType.GET,
                Url = SD.FeedbackAPIBase +
                      "/api/feedback/monitor/submissions?" + query
            });
        }

        public async Task<ResponseDto?> GetMonitorSubmissionByIdAsync(long id)
        {
            return await _baseService.SendAsync(new RequestDto
            {
                ApiType = SD.ApiType.GET,
                Url = SD.FeedbackAPIBase +
                      $"/api/feedback/monitor/submissions/{id}"
            });
        }

        public async Task<ResponseDto?> GetDashboardSummaryAsync(
            int? feedbackApplicationId = null)
        {
            var url = SD.FeedbackAPIBase +
                      "/api/feedback/monitor/dashboard-summary";

            if (feedbackApplicationId.HasValue)
                url += $"?feedbackApplicationId={feedbackApplicationId.Value}";

            return await _baseService.SendAsync(new RequestDto
            {
                ApiType = SD.ApiType.GET,
                Url = url
            });
        }


        public async Task<ResponseDto?> GetApplicationStatisticsAsync()
        {
            return await _baseService.SendAsync(new RequestDto
            {
                ApiType = SD.ApiType.GET,
                Url = SD.FeedbackAPIBase +
                      "/api/feedback/monitor/application-statistics"
            });
        }

        public async Task<ResponseDto?> UpdateSubmissionWorkflowAsync(
            long id,
            FeedbackSubmissionWorkflowUpdateDto request)
        {
            return await _baseService.SendAsync(new RequestDto
            {
                ApiType = SD.ApiType.PUT,
                Url = SD.FeedbackAPIBase +
                      $"/api/feedback/monitor/submissions/{id}/workflow",
                Data = request
            });
        }

        public async Task<ResponseDto?> GetSubmissionDocumentsAsync(
    long feedbackSubmissionId)
        {
            return await _baseService.SendAsync(new RequestDto
            {
                ApiType = SD.ApiType.GET,
                Url = SD.FeedbackAPIBase +
                      $"/api/feedback/submissions/{feedbackSubmissionId}/documents"
            });
        }

        public async Task<ResponseDto?> DownloadSubmissionDocumentAsync(
            long feedbackSubmissionId,
            Guid documentId)
        {
            return await _baseService.SendAsync(new RequestDto
            {
                ApiType = SD.ApiType.GET,
                Url = SD.FeedbackAPIBase +
                      $"/api/feedback/submissions/{feedbackSubmissionId}/documents/{documentId}"
            });
        }

            public async Task<ResponseDto?> CreateApplicationAsync(
    FeedbackApplicationUpsertDto request)
        {
            return await _baseService.SendAsync(new RequestDto
            {
                ApiType = SD.ApiType.POST,
                Url = SD.FeedbackAPIBase +
                      "/api/feedback/configuration/applications",
                Data = request
            });
        }

        public async Task<ResponseDto?> UpdateApplicationAsync(
            int id,
            FeedbackApplicationUpsertDto request)
        {
            return await _baseService.SendAsync(new RequestDto
            {
                ApiType = SD.ApiType.PUT,
                Url = SD.FeedbackAPIBase +
                      $"/api/feedback/configuration/applications/{id}",
                Data = request
            });
        }

        public async Task<ResponseDto?> SetApplicationStatusAsync(
            int id,
            bool isActive)
        {
            return await _baseService.SendAsync(new RequestDto
            {
                ApiType = SD.ApiType.PUT,
                Url = SD.FeedbackAPIBase +
                      $"/api/feedback/configuration/applications/{id}/status",
                Data = new { IsActive = isActive }
            });
        }

        public async Task<ResponseDto?> CreateModuleAsync(
            int applicationId,
            FeedbackModuleUpsertDto request)
        {
            return await _baseService.SendAsync(new RequestDto
            {
                ApiType = SD.ApiType.POST,
                Url = SD.FeedbackAPIBase +
                      $"/api/feedback/configuration/applications/{applicationId}/modules",
                Data = request
            });
        }

        public async Task<ResponseDto?> UpdateModuleAsync(
            int id,
            FeedbackModuleUpsertDto request)
        {
            return await _baseService.SendAsync(new RequestDto
            {
                ApiType = SD.ApiType.PUT,
                Url = SD.FeedbackAPIBase +
                      $"/api/feedback/configuration/modules/{id}",
                Data = request
            });
        }

        public async Task<ResponseDto?> SetModuleStatusAsync(
            int id,
            bool isActive)
        {
            return await _baseService.SendAsync(new RequestDto
            {
                ApiType = SD.ApiType.PUT,
                Url = SD.FeedbackAPIBase +
                      $"/api/feedback/configuration/modules/{id}/status",
                Data = new { IsActive = isActive }
            });
        }


        public async Task<ResponseDto?> GetActiveFeedbackUsersAsync()
        {
            return await _baseService.SendAsync(new RequestDto
            {
                ApiType = SD.ApiType.GET,
                Url = SD.FeedbackAPIBase +
                      "/api/feedback/users"
            });
        }

        public async Task<ResponseDto?> GetMonitorAllocationsAsync(
            int feedbackApplicationId,
            bool includeInactive = false)
        {
            return await _baseService.SendAsync(new RequestDto
            {
                ApiType = SD.ApiType.GET,
                Url = SD.FeedbackAPIBase +
                      $"/api/feedback/monitor-allocations/application/{feedbackApplicationId}" +
                      (includeInactive ? "?includeInactive=true" : "")
            });
        }

        public async Task<ResponseDto?> CreateMonitorAllocationAsync(
            int feedbackApplicationId,
            FeedbackMonitorAllocationCreateDto request)
        {
            return await _baseService.SendAsync(new RequestDto
            {
                ApiType = SD.ApiType.POST,
                Url = SD.FeedbackAPIBase +
                      $"/api/feedback/monitor-allocations/application/{feedbackApplicationId}",
                Data = request
            });
        }

        public async Task<ResponseDto?> UpdateMonitorAllocationAsync(
    long applicationMonitorAllocationId,
    FeedbackMonitorAllocationUpdateDto request)
        {
            return await _baseService.SendAsync(new RequestDto
            {
                ApiType = SD.ApiType.PUT,
                Url = SD.FeedbackAPIBase +
                      $"/api/feedback/monitor-allocations/{applicationMonitorAllocationId}",
                Data = request
            });
        }

        public async Task<ResponseDto?> EndMonitorAllocationAsync(
            long applicationMonitorAllocationId)
        {
            return await _baseService.SendAsync(new RequestDto
            {
                ApiType = SD.ApiType.PUT,
                Url = SD.FeedbackAPIBase +
                      $"/api/feedback/monitor-allocations/{applicationMonitorAllocationId}/end"
            });
        }

    }
}
