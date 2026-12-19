using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ConferenceBooking.Services.ReportAPI.Models.Dto;
using ConferenceBooking.Services.ReportAPI.Service.IService;

namespace ConferenceBooking.Services.ReportAPI.Controllers
{
    [Route("api/report")]
    [ApiController]
    [Authorize]
    public class ReportAPIController : ControllerBase
    {
        private readonly IReportAPIService _service;

        public ReportAPIController(IReportAPIService service)
        {
            _service = service;
        }

        [HttpPost("configuration")]
        [Authorize(Roles = "AdminR")]
        public async Task<IActionResult> CreateReport(
            [FromBody] ReportConfigurationRequestDto request)
        {
            var result = await _service.CreateReportAsync(request);
            return StatusCode(result.StatusCode, result);
        }

        [HttpPut("configuration/{reportId:int}")]
        [Authorize(Roles = "AdminR")]
        public async Task<IActionResult> UpdateReport(
            int reportId,
            [FromBody] ReportConfigurationRequestDto request,
            [FromQuery] string rowVersion)
        {
            byte[] version;

            try
            {
                version = Convert.FromBase64String(rowVersion);
            }
            catch
            {
                return BadRequest(new
                {
                    IsSuccess = false,
                    Message = "Invalid RowVersion."
                });
            }

            if (version.Length != 8)
                return BadRequest("RowVersion must contain 8 bytes.");

            var result = await _service.UpdateReportAsync(
                reportId, request, version);

            return StatusCode(result.StatusCode, result);
        }

        [HttpPut("configuration/{reportId:int}/status")]
        [Authorize(Roles = "AdminR")]
        public async Task<IActionResult> SetReportStatus(
            int reportId,
            [FromQuery] bool isActive,
            [FromQuery] string rowVersion)
        {
            byte[] version;

            try
            {
                version = Convert.FromBase64String(rowVersion);
            }
            catch
            {
                return BadRequest("Invalid RowVersion.");
            }

            if (version.Length != 8)
                return BadRequest("RowVersion must contain 8 bytes.");

            var result = await _service.SetReportStatusAsync(
                reportId, isActive, version);

            return StatusCode(result.StatusCode, result);
        }

        [HttpGet("configuration/{reportId:int}")]
        [Authorize(Roles = "AdminR,SubAdminR")]
        public async Task<IActionResult> GetReportById(int reportId)
        {
            var result = await _service.GetReportByIdAsync(reportId);
            return StatusCode(result.StatusCode, result);
        }

        [HttpGet("configuration")]
        [Authorize(Roles = "AdminR,SubAdminR")]
        public async Task<IActionResult> GetAllReports(
            [FromQuery] bool activeOnly = false)
        {
            var result = await _service.GetAllReportsAsync(activeOnly);
            return StatusCode(result.StatusCode, result);
        }

        [HttpPost("configuration/{reportId:int}/frequency-rules")]
        [Authorize(Roles = "AdminR")]
        public async Task<IActionResult> CreateFrequencyRule(
    int reportId,
    [FromBody] ReportFrequencyRuleRequestDto request)
        {
            var result = await _service.CreateFrequencyRuleAsync(reportId, request);
            return StatusCode(result.StatusCode, result);
        }

        [HttpPut("frequency-rules/{frequencyRuleId:long}")]
        [Authorize(Roles = "AdminR")]
        public async Task<IActionResult> UpdateFrequencyRule(
            long frequencyRuleId,
            [FromBody] ReportFrequencyRuleRequestDto request,
            [FromQuery] string rowVersion)
        {
            byte[] version;

            try
            {
                version = Convert.FromBase64String(rowVersion);
            }
            catch
            {
                return BadRequest("Invalid RowVersion.");
            }

            if (version.Length != 8)
                return BadRequest("RowVersion must contain 8 bytes.");

            var result = await _service.UpdateFrequencyRuleAsync(
                frequencyRuleId, request, version);

            return StatusCode(result.StatusCode, result);
        }

        [HttpPut("frequency-rules/{frequencyRuleId:long}/status")]
        [Authorize(Roles = "AdminR")]
        public async Task<IActionResult> SetFrequencyRuleStatus(
            long frequencyRuleId,
            [FromQuery] bool isActive,
            [FromQuery] string rowVersion)
        {
            byte[] version;

            try
            {
                version = Convert.FromBase64String(rowVersion);
            }
            catch
            {
                return BadRequest("Invalid RowVersion.");
            }

            if (version.Length != 8)
                return BadRequest("RowVersion must contain 8 bytes.");

            var result = await _service.SetFrequencyRuleStatusAsync(
                frequencyRuleId, isActive, version);

            return StatusCode(result.StatusCode, result);
        }

        [HttpGet("frequency-rules/{frequencyRuleId:long}")]
        [Authorize(Roles = "AdminR,SubAdminR")]
        public async Task<IActionResult> GetFrequencyRuleById(long frequencyRuleId)
        {
            var result = await _service.GetFrequencyRuleByIdAsync(frequencyRuleId);
            return StatusCode(result.StatusCode, result);
        }

        [HttpGet("configuration/{reportId:int}/frequency-rules")]
        [Authorize(Roles = "AdminR,SubAdminR")]
        public async Task<IActionResult> GetFrequencyRulesByReport(
            int reportId,
            [FromQuery] bool activeOnly = false)
        {
            var result = await _service.GetFrequencyRulesByReportAsync(
                reportId, activeOnly);

            return StatusCode(result.StatusCode, result);
        }
    }
}
