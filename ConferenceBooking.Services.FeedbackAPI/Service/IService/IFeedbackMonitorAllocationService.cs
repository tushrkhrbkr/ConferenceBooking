using ConferenceBooking.Services.FeedbackAPI.Models.Dto;

namespace ConferenceBooking.Services.FeedbackAPI.Services.IService
{
    public interface IFeedbackMonitorAllocationService
    {
        Task<FeedbackServiceResult<List<FeedbackMonitorAllocationDto>>>
            GetAllocationsAsync(
                int feedbackApplicationId,
                bool includeInactive = false);

        Task<FeedbackServiceResult<FeedbackMonitorAllocationDto>>
            CreateAllocationAsync(
                int feedbackApplicationId,
                FeedbackMonitorAllocationCreateDto request);

        Task<FeedbackServiceResult<bool>>
            EndAllocationAsync(long applicationMonitorAllocationId);
    }
}