using ConferenceBooking.Services.FeedbackAPI.Models.Dto;

namespace ConferenceBooking.Services.FeedbackAPI.Services.IService
{
    public interface IFeedbackConfigurationService
    {
        Task<FeedbackServiceResult<List<FeedbackApplicationDto>>>
            GetApplicationsAsync(bool includeInactive = false);

        Task<FeedbackServiceResult<FeedbackApplicationDto>>
            GetApplicationAsync(int id);

        Task<FeedbackServiceResult<FeedbackApplicationDto>>
            CreateApplicationAsync(FeedbackApplicationUpsertDto request);

        Task<FeedbackServiceResult<FeedbackApplicationDto>>
            UpdateApplicationAsync(
                int id,
                FeedbackApplicationUpsertDto request);

        Task<FeedbackServiceResult<bool>>
            SetApplicationStatusAsync(int id, bool isActive);

        Task<FeedbackServiceResult<List<FeedbackModuleDto>>>
            GetModulesAsync(
                int applicationId,
                bool includeInactive = false);

        Task<FeedbackServiceResult<FeedbackModuleDto>>
            CreateModuleAsync(
                int applicationId,
                FeedbackModuleUpsertDto request);

        Task<FeedbackServiceResult<FeedbackModuleDto>>
            UpdateModuleAsync(
                int id,
                FeedbackModuleUpsertDto request);

        Task<FeedbackServiceResult<bool>>
            SetModuleStatusAsync(int id, bool isActive);
    }
}