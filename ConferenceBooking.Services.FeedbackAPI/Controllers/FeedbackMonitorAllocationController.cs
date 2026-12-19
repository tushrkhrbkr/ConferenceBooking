using ConferenceBooking.Services.FeedbackAPI.Models.Dto;
using ConferenceBooking.Services.FeedbackAPI.Service.IService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConferenceBooking.Services.FeedbackAPI.Controllers
{
    [Route("api/feedback/monitor-allocations")]
    [ApiController]
    [Authorize(Policy = "FeedbackAdmin")]
    public class FeedbackMonitorAllocationController : ControllerBase
    {
        private readonly IFeedbackMonitorAllocationService _service;

        public FeedbackMonitorAllocationController(
            IFeedbackMonitorAllocationService service)
        {
            _service = service;
        }

        [HttpGet("application/{feedbackApplicationId:int}")]
        public async Task<IActionResult> GetAllocations(
            int feedbackApplicationId,
            [FromQuery] bool includeInactive = false)
        {
            var result = await _service.GetAllocationsAsync(
                feedbackApplicationId,
                includeInactive);

            return StatusCode(result.StatusCode, result);
        }

        [HttpPost("application/{feedbackApplicationId:int}")]
        public async Task<IActionResult> CreateAllocation(
            int feedbackApplicationId,
            [FromBody] FeedbackMonitorAllocationCreateDto request)
        {
            var result = await _service.CreateAllocationAsync(
                feedbackApplicationId,
                request);

            return StatusCode(result.StatusCode, result);
        }

        [HttpPut("{applicationMonitorAllocationId:long}/end")]
        public async Task<IActionResult> EndAllocation(
            long applicationMonitorAllocationId)
        {
            var result = await _service.EndAllocationAsync(
                applicationMonitorAllocationId);

            return StatusCode(result.StatusCode, result);
        }

        [HttpPut("{applicationMonitorAllocationId:long}")]
        public async Task<IActionResult> UpdateAllocation(
    long applicationMonitorAllocationId,
    [FromBody] FeedbackMonitorAllocationUpdateDto request)
        {
            var result = await _service.UpdateAllocationAsync(
                applicationMonitorAllocationId,
                request);

            return StatusCode(result.StatusCode, result);
        }
    }
}