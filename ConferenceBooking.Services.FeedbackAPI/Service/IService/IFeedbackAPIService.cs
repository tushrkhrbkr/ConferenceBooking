using ConferenceBooking.Services.FeedbackAPI.Models.Dto;

namespace ConferenceBooking.Services.FeedbackAPI.Service.IService
{
    public interface IFeedbackAPIService
    {
        Task<ResponseDto> GetActiveUsersAsync();

        Task<ResponseDto> CreateSubmissionAsync(
            FeedbackSubmissionCreateDto request);
    }
}