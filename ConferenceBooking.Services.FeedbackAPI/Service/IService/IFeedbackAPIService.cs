using ConferenceBooking.Services.FeedbackAPI.Models.Dto;

namespace ConferenceBooking.Services.FeedbackAPI.Service.IService
{
    public interface IFeedbackAPIService
    {
        Task<ResponseDto> GetActiveUsersAsync();

        Task<ResponseDto> CreateSubmissionAsync(
            FeedbackSubmissionCreateDto request);

        Task<ResponseDto> GetMySubmissionsAsync();

        Task<ResponseDto> GetMySubmissionByIdAsync(long feedbackSubmissionId);

        Task<ResponseDto> GetMonitorSubmissionsAsync(
            int? feedbackApplicationId,
            string? status,
            string? category,
            string? searchTerm,
            DateTime? fromDate,
            DateTime? toDate,
            int pageNumber,
            int pageSize);

        Task<ResponseDto> UpdateSubmissionWorkflowAsync(
    long feedbackSubmissionId,
    FeedbackSubmissionWorkflowUpdateDto request);

        Task<ResponseDto> GetSubmissionHistoryAsync(
    long feedbackSubmissionId);

        Task<ResponseDto> GetSubmissionDocumentsAsync(
    long feedbackSubmissionId);

        Task<ResponseDto> UploadSubmissionDocumentsAsync(
    long feedbackSubmissionId,
    FeedbackAttachmentUploadDto request);

        Task<ResponseDto> DownloadSubmissionDocumentAsync(
    long feedbackSubmissionId,
    Guid documentId);

        Task<ResponseDto> GetDashboardSummaryAsync(
    int? feedbackApplicationId);

        Task<ResponseDto> GetApplicationStatisticsAsync();

        Task<ResponseDto> GetMonitorSubmissionByIdAsync(
    long feedbackSubmissionId);
    }
}