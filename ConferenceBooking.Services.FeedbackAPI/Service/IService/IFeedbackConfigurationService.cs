using ConferenceBooking.Services.FeedbackAPI.Models.Dto;

namespace ConferenceBooking.Services.FeedbackAPI.Service.IService
{
    public interface IFeedbackConfigurationService
    {
        Task<ResponseDto> GetApplicationsAsync(
            bool includeInactive = false);

        Task<ResponseDto> GetApplicationAsync(
            int id,
            bool includeInactive = false);


        Task<ResponseDto> CreateApplicationAsync(
            FeedbackApplicationUpsertDto request);

        Task<ResponseDto> UpdateApplicationAsync(
            int id,
            FeedbackApplicationUpsertDto request);

        Task<ResponseDto> SetApplicationStatusAsync(
            int id,
            bool isActive);

        Task<ResponseDto> GetModulesAsync(
            int applicationId,
            bool includeInactive = false);

        Task<ResponseDto> CreateModuleAsync(
            int applicationId,
            FeedbackModuleUpsertDto request);

        Task<ResponseDto> UpdateModuleAsync(
            int id,
            FeedbackModuleUpsertDto request);

        Task<ResponseDto> SetModuleStatusAsync(
            int id,
            bool isActive);
    }
}