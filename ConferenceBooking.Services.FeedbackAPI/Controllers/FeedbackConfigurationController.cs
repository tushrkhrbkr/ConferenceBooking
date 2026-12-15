
using ConferenceBooking.Services.FeedbackAPI.Models.Dto;
using ConferenceBooking.Services.FeedbackAPI.Service.IService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConferenceBooking.Services.FeedbackAPI.Controllers
{
    [Route("api/feedback/configuration")]
    [ApiController]
    [Authorize]
    public class FeedbackConfigurationController : ControllerBase
    {
        private readonly IFeedbackConfigurationService _service;

        public FeedbackConfigurationController(
            IFeedbackConfigurationService service)
        {
            _service = service;
        }

        [HttpGet("applications")]
        public async Task<IActionResult> GetApplications(
            [FromQuery] bool includeInactive = false)
        {
            if (includeInactive && !User.IsInRole("AdminF"))
                return Forbid();

            var result = await _service.GetApplicationsAsync(includeInactive);
            return ProcessResult(result);
        }

        [HttpGet("applications/{feedbackApplicationId:int}")]
        public async Task<IActionResult> GetApplication(
            int feedbackApplicationId,
            [FromQuery] bool includeInactive = false)
        {
            if (includeInactive && !User.IsInRole("AdminF"))
                return Forbid();

            var result = await _service.GetApplicationAsync(
                feedbackApplicationId,
                includeInactive);

            return ProcessResult(result);
        }

        [HttpPost("applications")]
        [Authorize(Policy = "FeedbackAdmin")]
        public async Task<IActionResult> CreateApplication(
            [FromBody] FeedbackApplicationUpsertDto request)
        {
            var result = await _service.CreateApplicationAsync(request);
            return ProcessResult(result);
        }

        [HttpPut("applications/{feedbackApplicationId:int}")]
        [Authorize(Policy = "FeedbackAdmin")]
        public async Task<IActionResult> UpdateApplication(
            int feedbackApplicationId,
            [FromBody] FeedbackApplicationUpsertDto request)
        {
            var result = await _service.UpdateApplicationAsync(
                feedbackApplicationId,
                request);

            return ProcessResult(result);
        }

        [HttpPut("applications/{feedbackApplicationId:int}/status")]
        [Authorize(Policy = "FeedbackAdmin")]
        public async Task<IActionResult> SetApplicationStatus(
            int feedbackApplicationId,
            [FromBody] FeedbackStatusUpdateDto request)
        {
            var result = await _service.SetApplicationStatusAsync(
                feedbackApplicationId,
                request.IsActive);

            return ProcessResult(result);
        }

        [HttpGet("applications/{feedbackApplicationId:int}/modules")]
        public async Task<IActionResult> GetModules(
            int feedbackApplicationId,
            [FromQuery] bool includeInactive = false)
        {
            if (includeInactive && !User.IsInRole("AdminF"))
                return Forbid();

            var result = await _service.GetModulesAsync(
                feedbackApplicationId,
                includeInactive);

            return ProcessResult(result);
        }

        [HttpPost("applications/{feedbackApplicationId:int}/modules")]
        [Authorize(Policy = "FeedbackAdmin")]
        public async Task<IActionResult> CreateModule(
            int feedbackApplicationId,
            [FromBody] FeedbackModuleUpsertDto request)
        {
            var result = await _service.CreateModuleAsync(
                feedbackApplicationId,
                request);

            return ProcessResult(result);
        }

        [HttpPut("modules/{feedbackModuleId:int}")]
        [Authorize(Policy = "FeedbackAdmin")]
        public async Task<IActionResult> UpdateModule(
            int feedbackModuleId,
            [FromBody] FeedbackModuleUpsertDto request)
        {
            var result = await _service.UpdateModuleAsync(
                feedbackModuleId,
                request);

            return ProcessResult(result);
        }

        [HttpPut("modules/{feedbackModuleId:int}/status")]
        [Authorize(Policy = "FeedbackAdmin")]
        public async Task<IActionResult> SetModuleStatus(
            int feedbackModuleId,
            [FromBody] FeedbackStatusUpdateDto request)
        {
            var result = await _service.SetModuleStatusAsync(
                feedbackModuleId,
                request.IsActive);

            return ProcessResult(result);
        }

        private IActionResult ProcessResult(ResponseDto result)
        {
            if (result.IsSuccess)
                return Ok(result);

            if (result.Message.Contains(
                "not found",
                StringComparison.OrdinalIgnoreCase))
            {
                return NotFound(result);
            }

            return StatusCode(result.StatusCode, result);
        }
    }
}
