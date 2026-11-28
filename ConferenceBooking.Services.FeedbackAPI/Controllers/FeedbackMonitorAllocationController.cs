using ConferenceBooking.Services.FeedbackAPI.Models.Dto;
using ConferenceBooking.Services.FeedbackAPI.Services.IService;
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

        // GET: api/feedback/monitor-allocations/application/1
        // Get all monitoring allocations for an application.
        [HttpGet("application/{feedbackApplicationId:int}")]
        public async Task<IActionResult> GetAllocations(
            int feedbackApplicationId,
            [FromQuery] bool includeInactive = false)
        {
            var result = await _service.GetAllocationsAsync(
                feedbackApplicationId,
                includeInactive);

            return ProcessResult(result);
        }

        // POST: api/feedback/monitor-allocations/application/1
        // Allocate an application to a SubAdminF user.
        [HttpPost("application/{feedbackApplicationId:int}")]
        public async Task<IActionResult> CreateAllocation(
            int feedbackApplicationId,
            [FromBody] FeedbackMonitorAllocationCreateDto request)
        {
            var result = await _service.CreateAllocationAsync(
                feedbackApplicationId,
                request);

            return ProcessResult(result);
        }

        // PUT: api/feedback/monitor-allocations/100/end
        // End an existing monitoring allocation.
        [HttpPut("{applicationMonitorAllocationId:long}/end")]
        public async Task<IActionResult> EndAllocation(
            long applicationMonitorAllocationId)
        {
            var result = await _service.EndAllocationAsync(
                applicationMonitorAllocationId);

            return ProcessResult(result);
        }

        private IActionResult ProcessResult<T>(
            FeedbackServiceResult<T> result)
        {
            if (result.IsSuccess)
                return Ok(result);

            if (result.Message.Contains(
                "not found",
                StringComparison.OrdinalIgnoreCase))
            {
                return NotFound(result);
            }

            return BadRequest(result);
        }
    }
}