using ConferenceBooking.Services.AuthAPI.Service.IService;
using ConferenceBooking.Services.FeedbackAPI.Service.IService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConferenceBooking.Services.FeedbackAPI.Controllers
{
    [Route("api/feedback")]
    [ApiController]
    [Authorize(Policy = "FeedbackAdmin")]
    public class FeedbackAPIController : ControllerBase
    {
        private readonly IFeedbackAPIService _service;
        private readonly IAuthService _authService;

        public FeedbackAPIController(
            IFeedbackAPIService service)
        {
            _service = service;
        }

        [HttpGet("users")]
        public async Task<IActionResult> GetActiveUsers()
        {
            var result = await _service.GetActiveUsersAsync();

            return StatusCode(result.StatusCode, result);
        }
    }
}