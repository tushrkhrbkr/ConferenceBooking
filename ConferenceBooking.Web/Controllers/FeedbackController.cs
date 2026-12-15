using ConferenceBooking.Web.Models.Feedback;
using ConferenceBooking.Web.Service.IService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;

namespace ConferenceBooking.Web.Controllers
{
    [Authorize]
    public class FeedbackController : Controller
    {
        private readonly IFeedbackService _feedbackService;
        private readonly ILogger<FeedbackController> _logger;

        public FeedbackController(
            IFeedbackService feedbackService,
            ILogger<FeedbackController> logger)
        {
            _feedbackService = feedbackService;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            try
            {
                var response =
                    await _feedbackService.GetApplicationsAsync();

                if (response?.IsSuccess != true)
                {
                    TempData["error"] =
                        response?.Message ??
                        "Unable to load feedback applications.";

                    return View(new FeedbackSubmissionCreateDto());
                }

                var applications =
                    JsonConvert.DeserializeObject<List<FeedbackApplicationLookupDto>>(
                        JsonConvert.SerializeObject(response.Result))
                    ?? new List<FeedbackApplicationLookupDto>();

                ViewBag.Applications = applications;

                return View(new FeedbackSubmissionCreateDto());
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Unable to load feedback submission page.");

                TempData["error"] =
                    "Feedback applications are temporarily unavailable.";

                ViewBag.Applications =
                    new List<FeedbackApplicationLookupDto>();

                return View(new FeedbackSubmissionCreateDto());
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetModules(int applicationId)
        {
            if (applicationId <= 0)
                return BadRequest();

            try
            {
                var response =
                    await _feedbackService.GetModulesAsync(applicationId);

                if (response?.IsSuccess != true)
                {
                    return StatusCode(
                        502,
                        new
                        {
                            message = response?.Message ??
                                      "Unable to load modules."
                        });
                }

                var modules =
                    JsonConvert.DeserializeObject<List<FeedbackModuleLookupDto>>(
                        JsonConvert.SerializeObject(response.Result))
                    ?? new List<FeedbackModuleLookupDto>();

                return Json(modules);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Unable to load feedback modules for application {ApplicationId}.",
                    applicationId);

                return StatusCode(
                    500,
                    new { message = "Unable to load feedback modules." });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            FeedbackSubmissionCreateDto request)
        {
            if (request.FeedbackApplicationId <= 0)
                ModelState.AddModelError(
                    nameof(request.FeedbackApplicationId),
                    "Please select an application.");

            if (string.IsNullOrWhiteSpace(request.Subject) ||
                request.Subject.Trim().Length > 200)
            {
                ModelState.AddModelError(
                    nameof(request.Subject),
                    "Subject is required and must not exceed 200 characters.");
            }

            if (string.IsNullOrWhiteSpace(request.Description) ||
                request.Description.Trim().Length > 5000)
            {
                ModelState.AddModelError(
                    nameof(request.Description),
                    "Description is required and must not exceed 5000 characters.");
            }

            if (!ModelState.IsValid)
            {
                await LoadApplicationsAsync();
                return View(request);
            }

            request.Subject = request.Subject.Trim();
            request.Description = request.Description.Trim();

            try
            {
                var response =
                    await _feedbackService.CreateSubmissionAsync(request);

                if (response?.IsSuccess == true)
                {
                    TempData["success"] =
                        "Your feedback has been submitted successfully.";

                    return RedirectToAction(nameof(Create));
                }

                TempData["error"] =
                    response?.Message ??
                    "Unable to submit feedback.";

                await LoadApplicationsAsync();
                return View(request);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Feedback submission failed.");

                TempData["error"] =
                    "An error occurred while submitting feedback.";

                await LoadApplicationsAsync();
                return View(request);
            }
        }

        [HttpGet]
        public async Task<IActionResult> MyFeedback()
        {
            try
            {
                var response =
                    await _feedbackService.GetMySubmissionsAsync();

                if (response?.IsSuccess != true)
                {
                    TempData["error"] =
                        response?.Message ??
                        "Unable to retrieve your feedback submissions.";

                    return View(new List<FeedbackSubmissionListDto>());
                }

                var submissions =
                    JsonConvert.DeserializeObject<List<FeedbackSubmissionListDto>>(
                        JsonConvert.SerializeObject(response.Result))
                    ?? new List<FeedbackSubmissionListDto>();

                return View(submissions);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Unable to retrieve feedback submissions for the current user.");

                TempData["error"] =
                    "Your feedback submissions are temporarily unavailable.";

                return View(new List<FeedbackSubmissionListDto>());
            }
        }


        [HttpGet]
        public async Task<IActionResult> Details(long id)
        {
            if (id <= 0)
                return BadRequest();

            try
            {
                var response =
                    await _feedbackService.GetMySubmissionByIdAsync(id);

                if (response?.IsSuccess != true || response.Result == null)
                {
                    TempData["error"] =
                        response?.Message ?? "Feedback submission not found.";

                    return RedirectToAction(nameof(MyFeedback));
                }

                var submission =
                    JsonConvert.DeserializeObject<FeedbackSubmissionListDto>(
                        JsonConvert.SerializeObject(response.Result));

                if (submission == null)
                    return NotFound();

                var historyResponse =
                    await _feedbackService.GetSubmissionHistoryAsync(id);

                FeedbackSubmissionHistoryDto? history = null;

                if (historyResponse?.IsSuccess == true &&
                    historyResponse.Result != null)
                {
                    history =
                        JsonConvert.DeserializeObject<FeedbackSubmissionHistoryDto>(
                            JsonConvert.SerializeObject(historyResponse.Result));
                }

                ViewBag.History = history;

                return View(submission);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Unable to retrieve feedback details for {Id}", id);

                TempData["error"] =
                    "Unable to retrieve feedback details.";

                return RedirectToAction(nameof(MyFeedback));
            }
        }


        private async Task LoadApplicationsAsync()
        {
            var response =
                await _feedbackService.GetApplicationsAsync();

            var applications =
                response?.IsSuccess == true
                    ? JsonConvert.DeserializeObject<List<FeedbackApplicationLookupDto>>(
                        JsonConvert.SerializeObject(response.Result))
                      ?? new List<FeedbackApplicationLookupDto>()
                    : new List<FeedbackApplicationLookupDto>();

            ViewBag.Applications = applications;
        }
    }
}