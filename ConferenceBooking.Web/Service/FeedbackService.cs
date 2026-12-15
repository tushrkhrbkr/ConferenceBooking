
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
    }
}
