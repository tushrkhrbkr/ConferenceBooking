using ConferenceBooking.Services.FeedbackAPI.Models.Dto;

namespace ConferenceBooking.Services.FeedbackAPI.Service.IService
{
    public interface IFeedbackMonitorAllocationService
    {
        Task<ResponseDto> GetAllocationsAsync(
            int feedbackApplicationId,
            bool includeInactive = false);

        Task<ResponseDto> CreateAllocationAsync(
            int feedbackApplicationId,
            FeedbackMonitorAllocationCreateDto request);

        Task<ResponseDto> EndAllocationAsync(
            long applicationMonitorAllocationId);

        Task<ResponseDto> UpdateAllocationAsync(
    long applicationMonitorAllocationId,
    FeedbackMonitorAllocationUpdateDto request);

        Task<ResponseDto> ExpireDueAllocationsAsync();

    }
}