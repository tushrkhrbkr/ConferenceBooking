
using ConferenceBooking.Web.Models.Feedback;
using ConferenceBooking.Web.Service.IService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;

namespace ConferenceBooking.Web.Controllers
{
    [Authorize(Roles = "AdminF")]
    public class FeedbackAllocationController : Controller
    {
        private readonly IFeedbackService _feedbackService;
        private readonly ILogger<FeedbackAllocationController> _logger;

        public FeedbackAllocationController(
            IFeedbackService feedbackService,
            ILogger<FeedbackAllocationController> logger)
        {
            _feedbackService = feedbackService;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            int? applicationId,
            bool includeInactive = false)
        {
            var model = new FeedbackMonitorAllocationVm
            {
                SelectedApplicationId = applicationId,
                IncludeInactive = includeInactive
            };

            try
            {
                var applicationsResponse =
                    await _feedbackService.GetApplicationsAsync(true);

                if (applicationsResponse?.IsSuccess == true)
                {
                    model.Applications =
                        JsonConvert.DeserializeObject<
                            List<FeedbackApplicationLookupDto>>(
                            JsonConvert.SerializeObject(
                                applicationsResponse.Result))
                        ?? new();
                }

                var usersResponse =
                    await _feedbackService.GetActiveFeedbackUsersAsync();

                if (usersResponse?.IsSuccess == true)
                {
                    model.Users =
                        JsonConvert.DeserializeObject<
                            List<FeedbackUserLookupDto>>(
                            JsonConvert.SerializeObject(
                                usersResponse.Result))
                        ?? new();
                }

                if (applicationId.HasValue && applicationId.Value > 0)
                {
                    var allocationResponse =
                        await _feedbackService.GetMonitorAllocationsAsync(
                            applicationId.Value,
                            includeInactive);

                    if (allocationResponse?.IsSuccess == true)
                    {
                        model.Allocations =
                            JsonConvert.DeserializeObject<
                                List<FeedbackMonitorAllocationDto>>(
                                JsonConvert.SerializeObject(
                                    allocationResponse.Result))
                            ?? new();
                    }
                    else
                    {
                        TempData["error"] =
                            allocationResponse?.Message
                            ?? "Unable to load monitor allocations.";
                    }
                }

                return View(model);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Unable to load Feedback monitor allocations.");

                TempData["error"] =
                    "Unable to load monitor allocations.";

                return View(model);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            FeedbackMonitorAllocationVm model)
        {
            if (!model.SelectedApplicationId.HasValue ||
                model.SelectedApplicationId.Value <= 0)
            {
                TempData["error"] = "Please select an application.";

                return RedirectToAction(nameof(Index));
            }

            if (string.IsNullOrWhiteSpace(
                model.NewAllocation.SubAdminUserId))
            {
                TempData["error"] = "Please select a Sub-admin.";

                return RedirectToAction(nameof(Index),
                    new
                    {
                        applicationId = model.SelectedApplicationId
                    });
            }

            try
            {
                var response =
                    await _feedbackService.CreateMonitorAllocationAsync(
                        model.SelectedApplicationId.Value,
                        model.NewAllocation);

                if (response?.IsSuccess == true)
                {
                    TempData["success"] =
                        "Sub-admin allocation created successfully.";
                }
                else
                {
                    TempData["error"] =
                        response?.Message
                        ?? "Unable to create allocation.";
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Unable to create monitor allocation.");

                TempData["error"] =
                    "Unable to create allocation.";
            }

            return RedirectToAction(nameof(Index),
                new
                {
                    applicationId = model.SelectedApplicationId,
                    includeInactive = model.IncludeInactive
                });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateEndDate(
    long id,
    int applicationId,
    bool includeInactive = false,
    DateTime? effectiveToUtc = null)
        {
            try
            {
                var request = new FeedbackMonitorAllocationUpdateDto
                {
                    EffectiveToUtc = effectiveToUtc
                };

                var response =
                    await _feedbackService.UpdateMonitorAllocationAsync(
                        id,
                        request);

                if (response?.IsSuccess == true)
                {
                    TempData["success"] =
                        "Allocation end date updated successfully.";
                }
                else
                {
                    TempData["error"] =
                        response?.Message
                        ?? "Unable to update allocation end date.";
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Unable to update allocation end date for {AllocationId}.",
                    id);

                TempData["error"] =
                    "Unable to update allocation end date.";
            }

            return RedirectToAction(nameof(Index), new
            {
                applicationId,
                includeInactive
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> End(
            long id,
            int applicationId,
            bool includeInactive = false)
        {
            try
            {
                var response =
                    await _feedbackService.EndMonitorAllocationAsync(id);

                if (response?.IsSuccess == true)
                {
                    TempData["success"] =
                        "Monitor allocation ended successfully.";
                }
                else
                {
                    TempData["error"] =
                        response?.Message
                        ?? "Unable to end allocation.";
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Unable to end monitor allocation {AllocationId}.",
                    id);

                TempData["error"] =
                    "Unable to end allocation.";
            }

            return RedirectToAction(nameof(Index),
                new
                {
                    applicationId,
                    includeInactive
                });
        }
    }
}
