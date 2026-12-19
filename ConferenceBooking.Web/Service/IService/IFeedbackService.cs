
using ConferenceBooking.Web.Models;
using ConferenceBooking.Web.Models.Feedback;

namespace ConferenceBooking.Web.Service.IService
{
    public interface IFeedbackService
    {
        Task<ResponseDto?> GetApplicationsAsync(
            bool includeInactive = false);

        Task<ResponseDto?> GetModulesAsync(
            int feedbackApplicationId,
            bool includeInactive = false);

        Task<ResponseDto?> CreateSubmissionAsync(
            FeedbackSubmissionCreateDto request);

        Task<ResponseDto?> GetMySubmissionsAsync();

        Task<ResponseDto?> GetMySubmissionByIdAsync(
            long feedbackSubmissionId);

        Task<ResponseDto?> GetSubmissionHistoryAsync(
            long feedbackSubmissionId);

        Task<ResponseDto?> GetMonitorSubmissionsAsync(
            int? feedbackApplicationId = null,
            string? status = null,
            string? category = null,
            string? searchTerm = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            int pageNumber = 1,
            int pageSize = 20);

        Task<ResponseDto?> GetMonitorSubmissionByIdAsync(long id);

        Task<ResponseDto?> GetDashboardSummaryAsync(
            int? feedbackApplicationId = null);

        Task<ResponseDto?> UpdateSubmissionWorkflowAsync(
            long id,
            FeedbackSubmissionWorkflowUpdateDto request);

        Task<ResponseDto?> GetSubmissionDocumentsAsync(
    long feedbackSubmissionId);

        Task<ResponseDto?> DownloadSubmissionDocumentAsync(
            long feedbackSubmissionId,
            Guid documentId);

        Task<ResponseDto?> CreateApplicationAsync(
    FeedbackApplicationUpsertDto request);

        Task<ResponseDto?> UpdateApplicationAsync(
            int id,
            FeedbackApplicationUpsertDto request);

        Task<ResponseDto?> SetApplicationStatusAsync(
            int id,
            bool isActive);

        Task<ResponseDto?> CreateModuleAsync(
            int applicationId,
            FeedbackModuleUpsertDto request);

        Task<ResponseDto?> UpdateModuleAsync(
            int id,
            FeedbackModuleUpsertDto request);

        Task<ResponseDto?> SetModuleStatusAsync(
            int id,
            bool isActive);

        Task<ResponseDto?> GetActiveFeedbackUsersAsync();

        Task<ResponseDto?> GetMonitorAllocationsAsync(
            int feedbackApplicationId,
            bool includeInactive = false);

        Task<ResponseDto?> CreateMonitorAllocationAsync(
            int feedbackApplicationId,
            FeedbackMonitorAllocationCreateDto request);

        Task<ResponseDto?> EndMonitorAllocationAsync(
            long applicationMonitorAllocationId);

        Task<ResponseDto?> UpdateMonitorAllocationAsync(
    long applicationMonitorAllocationId,
    FeedbackMonitorAllocationUpdateDto request);

        Task<ResponseDto?> GetApplicationStatisticsAsync();

    }
}
