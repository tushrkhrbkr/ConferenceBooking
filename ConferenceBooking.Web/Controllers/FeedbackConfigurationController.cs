using ConferenceBooking.Web.Models.Feedback;
using ConferenceBooking.Web.Service.IService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;

namespace ConferenceBooking.Web.Controllers
{
    [Authorize(Roles = "AdminF")]
    public class FeedbackConfigurationController : Controller
    {
        private readonly IFeedbackService _feedbackService;
        private readonly ILogger<FeedbackConfigurationController> _logger;

        public FeedbackConfigurationController(
            IFeedbackService feedbackService,
            ILogger<FeedbackConfigurationController> logger)
        {
            _feedbackService = feedbackService;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Index(int? applicationId)
        {
            var model = new FeedbackConfigurationVm();

            try
            {
                await LoadApplicationsAsync(model);

                if (applicationId.HasValue &&
                    model.Applications.Any(x =>
                        x.FeedbackApplicationId == applicationId.Value))
                {
                    model.SelectedApplicationId = applicationId;

                    var response = await _feedbackService.GetModulesAsync(
                        applicationId.Value,
                        includeInactive: true);

                    if (response?.IsSuccess == true)
                    {
                        model.Modules =
                            JsonConvert.DeserializeObject<List<FeedbackModuleLookupDto>>(
                                JsonConvert.SerializeObject(response.Result))
                            ?? new List<FeedbackModuleLookupDto>();
                    }
                    else
                    {
                        TempData["error"] =
                            response?.Message ?? "Unable to load modules.";
                    }
                }

                return View(model);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Unable to load Feedback configuration.");

                TempData["error"] =
                    "Unable to load Feedback configuration.";

                return View(model);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveApplication(
            FeedbackConfigurationVm model)
        {
            if (!ModelState.IsValid)
                return RedirectToAction(nameof(Index));

            try
            {
                var response = model.EditApplicationId.HasValue
                    ? await _feedbackService.UpdateApplicationAsync(
                        model.EditApplicationId.Value,
                        model.Application)
                    : await _feedbackService.CreateApplicationAsync(
                        model.Application);

                if (response?.IsSuccess == true)
                    TempData["success"] = "Application saved successfully.";
                else
                    TempData["error"] =
                        response?.Message ?? "Unable to save application.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unable to save Feedback application.");
                TempData["error"] = "Unable to save application.";
            }

            return RedirectToAction(nameof(Index),
                new { applicationId = model.SelectedApplicationId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetApplicationStatus(
            int id,
            bool isActive)
        {
            try
            {
                var response =
                    await _feedbackService.SetApplicationStatusAsync(
                        id, isActive);

                if (response?.IsSuccess == true)
                    TempData["success"] = isActive
                        ? "Application activated successfully."
                        : "Application deactivated successfully.";
                else
                    TempData["error"] =
                        response?.Message ?? "Unable to update application status.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Unable to update application status for {Id}.", id);

                TempData["error"] = "Unable to update application status.";
            }

            return RedirectToAction(nameof(Index),
                new { applicationId = id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveModule(
            FeedbackConfigurationVm model)
        {
            if (!model.SelectedApplicationId.HasValue ||
                model.SelectedApplicationId.Value <= 0)
            {
                TempData["error"] = "Please select an application.";

                return RedirectToAction(nameof(Index));
            }

            try
            {
                var response = model.EditModuleId.HasValue
                    ? await _feedbackService.UpdateModuleAsync(
                        model.EditModuleId.Value,
                        model.Module)
                    : await _feedbackService.CreateModuleAsync(
                        model.SelectedApplicationId.Value,
                        model.Module);

                if (response?.IsSuccess == true)
                    TempData["success"] = "Module saved successfully.";
                else
                    TempData["error"] =
                        response?.Message ?? "Unable to save module.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Unable to save Feedback module.");

                TempData["error"] = "Unable to save module.";
            }

            return RedirectToAction(nameof(Index),
                new { applicationId = model.SelectedApplicationId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetModuleStatus(
            int id,
            int applicationId,
            bool isActive)
        {
            try
            {
                var response =
                    await _feedbackService.SetModuleStatusAsync(
                        id, isActive);

                if (response?.IsSuccess == true)
                    TempData["success"] = isActive
                        ? "Module activated successfully."
                        : "Module deactivated successfully.";
                else
                    TempData["error"] =
                        response?.Message ?? "Unable to update module status.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Unable to update module status for {Id}.", id);

                TempData["error"] = "Unable to update module status.";
            }

            return RedirectToAction(nameof(Index),
                new { applicationId });
        }

        private async Task LoadApplicationsAsync(
            FeedbackConfigurationVm model)
        {
            var response =
                await _feedbackService.GetApplicationsAsync(
                    includeInactive: true);

            if (response?.IsSuccess != true)
            {
                TempData["error"] =
                    response?.Message ?? "Unable to load applications.";

                return;
            }

            model.Applications =
                JsonConvert.DeserializeObject<List<FeedbackApplicationLookupDto>>(
                    JsonConvert.SerializeObject(response.Result))
                ?? new List<FeedbackApplicationLookupDto>();
        }
    }
}