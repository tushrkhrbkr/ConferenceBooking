
using ConferenceBooking.Services.FeedbackAPI.Models.Dto;
using ConferenceBooking.Services.FeedbackAPI.Service.IService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConferenceBooking.Services.FeedbackAPI.Controllers
{
    [Route("api/feedback")]
    [ApiController]
    [Authorize]
    public class FeedbackAPIController : ControllerBase
    {
        private readonly IFeedbackAPIService _service;

        public FeedbackAPIController(
            IFeedbackAPIService service)
        {
            _service = service;
        }

        [HttpGet("users")]
        [Authorize(Policy = "FeedbackAdmin")]
        public async Task<IActionResult> GetActiveUsers()
        {
            var result = await _service.GetActiveUsersAsync();

            return StatusCode(result.StatusCode, result);
        }

        [HttpPost("submissions")]
        [Authorize(Policy = "AuthenticatedUser")]
        public async Task<IActionResult> CreateSubmission(
            [FromBody] FeedbackSubmissionCreateDto request)
        {
            var result = await _service.CreateSubmissionAsync(request);

            return StatusCode(result.StatusCode, result);
        }

        [HttpGet("submissions/mine")]
        [Authorize(Policy = "AuthenticatedUser")]
        public async Task<IActionResult> GetMySubmissions()
        {
            var result = await _service.GetMySubmissionsAsync();

            return StatusCode(result.StatusCode, result);
        }

        [HttpGet("submissions/{feedbackSubmissionId:long}")]
        [Authorize(Policy = "AuthenticatedUser")]
        public async Task<IActionResult> GetMySubmissionById(
            long feedbackSubmissionId)
        {
            var result = await _service.GetMySubmissionByIdAsync(
                feedbackSubmissionId);

            return StatusCode(result.StatusCode, result);
        }
    }
}
