using ConferenceBooking.Web.Models.Feedback;
using ConferenceBooking.Web.Service.IService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Newtonsoft.Json;

namespace ConferenceBooking.Web.Controllers
{
    [Authorize(Roles = "AdminF,SubAdminF")]
    public class FeedbackMonitorController : Controller
    {
        private readonly IFeedbackService _feedbackService;
        private readonly ILogger<FeedbackMonitorController> _logger;

        public FeedbackMonitorController(
            IFeedbackService feedbackService,
            ILogger<FeedbackMonitorController> logger)
        {
            _feedbackService = feedbackService;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            int? feedbackApplicationId,
            string? status,
            string? category,
            string? searchTerm,
            DateTime? fromDate,
            DateTime? toDate,
            int pageNumber = 1,
            int pageSize = 20)
        {
            var model = new FeedbackMonitorDashboardVm
            {
                FeedbackApplicationId = feedbackApplicationId,
                Status = status,
                Category = category,
                SearchTerm = searchTerm,
                FromDate = fromDate,
                ToDate = toDate,
                PageNumber = Math.Max(1, pageNumber),
                PageSize = pageSize is 10 or 20 or 50 ? pageSize : 20
            };

            try
            {
                // Load application filter options.
                var applicationResponse =
                    await _feedbackService.GetApplicationsAsync();

                if (applicationResponse?.IsSuccess == true &&
                    applicationResponse.Result != null)
                {
                    var applications =
                        JsonConvert.DeserializeObject<List<FeedbackApplicationLookupDto>>(
                            JsonConvert.SerializeObject(applicationResponse.Result))
                        ?? new List<FeedbackApplicationLookupDto>();

                    model.Applications = applications
                        .Select(x => new SelectListItem
                        {
                            Value = x.FeedbackApplicationId.ToString(),
                            Text = x.ApplicationName
                        })
                        .ToList();
                }

                // Load dashboard summary.
                var summaryResponse =
                    await _feedbackService.GetDashboardSummaryAsync(
                        feedbackApplicationId);

                if (summaryResponse?.IsSuccess == true &&
                    summaryResponse.Result != null)
                {
                    model.Summary =
                        JsonConvert.DeserializeObject<FeedbackDashboardSummaryDto>(
                            JsonConvert.SerializeObject(summaryResponse.Result))
                        ?? new FeedbackDashboardSummaryDto();
                }
                else
                {
                    TempData["warning"] =
                        summaryResponse?.Message ??
                        "Dashboard summary could not be loaded.";
                }

                // Load filtered submissions.
                var listResponse =
                    await _feedbackService.GetMonitorSubmissionsAsync(
                        feedbackApplicationId,
                        status,
                        category,
                        searchTerm,
                        fromDate,
                        toDate,
                        model.PageNumber,
                        model.PageSize);

                if (listResponse?.IsSuccess == true &&
                    listResponse.Result != null)
                {
                    var result =
                        JsonConvert.DeserializeObject<FeedbackMonitorListDto>(
                            JsonConvert.SerializeObject(listResponse.Result));

                    if (result != null)
                    {
                        model.Submissions = result.Submissions;
                        model.TotalCount = result.TotalCount;
                        model.PageNumber = result.PageNumber;
                        model.PageSize = result.PageSize;
                        model.TotalPages = result.TotalPages;
                    }
                }
                else
                {
                    TempData["error"] =
                        listResponse?.Message ??
                        "Unable to retrieve Feedback submissions.";
                }

                return View(model);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Unable to load Feedback monitoring dashboard.");

                TempData["error"] =
                    "Feedback monitoring dashboard is temporarily unavailable.";

                return View(model);
            }
        }
    }
}