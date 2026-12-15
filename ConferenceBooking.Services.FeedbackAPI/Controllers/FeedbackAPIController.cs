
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

        [HttpGet("monitor/submissions")]
        [Authorize(Policy = "FeedbackAccess")]
        public async Task<IActionResult> GetMonitorSubmissions(
            [FromQuery] int? feedbackApplicationId = null,
            [FromQuery] string? status = null,
            [FromQuery] string? category = null,
            [FromQuery] string? searchTerm = null,
            [FromQuery] DateTime? fromDate = null,
            [FromQuery] DateTime? toDate = null,
            [FromQuery] int pageNumber = 1,
            [FromQuery] int pageSize = 20)
        {
            var result = await _service.GetMonitorSubmissionsAsync(
                feedbackApplicationId,
                status,
                category,
                searchTerm,
                fromDate,
                toDate,
                pageNumber,
                pageSize);

            return StatusCode(result.StatusCode, result);
        }

        [HttpPut("monitor/submissions/{feedbackSubmissionId:long}/workflow")]
        [Authorize(Policy = "FeedbackAccess")]
        public async Task<IActionResult> UpdateSubmissionWorkflow(
    long feedbackSubmissionId,
    [FromBody] FeedbackSubmissionWorkflowUpdateDto request)
        {
            var result = await _service.UpdateSubmissionWorkflowAsync(
                feedbackSubmissionId,
                request);

            return StatusCode(result.StatusCode, result);
        }

        [HttpGet("submissions/{feedbackSubmissionId:long}/history")]
        [Authorize(Policy = "AuthenticatedUser")]
        public async Task<IActionResult> GetSubmissionHistory(
    long feedbackSubmissionId)
        {
            var result = await _service.GetSubmissionHistoryAsync(
                feedbackSubmissionId);

            return StatusCode(result.StatusCode, result);
        }

        [HttpGet("submissions/{feedbackSubmissionId:long}/documents")]
        [Authorize(Policy = "AuthenticatedUser")]
        public async Task<IActionResult> GetSubmissionDocuments(
    long feedbackSubmissionId)
        {
            var result = await _service.GetSubmissionDocumentsAsync(
                feedbackSubmissionId);

            return StatusCode(result.StatusCode, result);
        }

        [HttpPost("submissions/{feedbackSubmissionId:long}/documents")]
        [Authorize(Policy = "AuthenticatedUser")]
        public async Task<IActionResult> UploadSubmissionDocuments(
    long feedbackSubmissionId,
    [FromBody] FeedbackAttachmentUploadDto request)
        {
            var result = await _service.UploadSubmissionDocumentsAsync(
                feedbackSubmissionId,
                request);

            return StatusCode(result.StatusCode, result);
        }

        [HttpGet("submissions/{feedbackSubmissionId:long}/documents/{documentId:guid}")]
        [Authorize(Policy = "AuthenticatedUser")]
        public async Task<IActionResult> DownloadSubmissionDocument(
    long feedbackSubmissionId,
    Guid documentId)
        {
            var result = await _service.DownloadSubmissionDocumentAsync(
                feedbackSubmissionId,
                documentId);

            return StatusCode(result.StatusCode, result);
        }

        [HttpGet("monitor/dashboard-summary")]
        [Authorize(Policy = "FeedbackAccess")]
        public async Task<IActionResult> GetDashboardSummary(
    [FromQuery] int? feedbackApplicationId = null)
        {
            var result = await _service.GetDashboardSummaryAsync(
                feedbackApplicationId);

            return StatusCode(result.StatusCode, result);
        }

        [HttpGet("monitor/application-statistics")]
        [Authorize(Policy = "FeedbackAccess")]
        public async Task<IActionResult> GetApplicationStatistics()
        {
            var result = await _service.GetApplicationStatisticsAsync();

            return StatusCode(result.StatusCode, result);
        }

        [HttpGet("monitor/submissions/{feedbackSubmissionId:long}")]
        [Authorize(Policy = "FeedbackAccess")]
        public async Task<IActionResult> GetMonitorSubmissionById(
    long feedbackSubmissionId)
        {
            var result = await _service.GetMonitorSubmissionByIdAsync(
                feedbackSubmissionId);

            return StatusCode(result.StatusCode, result);
        }
    }
}
