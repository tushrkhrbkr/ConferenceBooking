
using ConferenceBooking.Web.Models;
using ConferenceBooking.Web.Models.Feedbaack;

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
    }
}
