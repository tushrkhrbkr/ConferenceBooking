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


        [HttpGet]
        public async Task<IActionResult> Details(long id)
        {
            if (id <= 0)
                return BadRequest();

            try
            {
                var response =
                    await _feedbackService.GetMonitorSubmissionByIdAsync(id);

                if (response?.IsSuccess != true || response.Result == null)
                {
                    TempData["error"] =
                        response?.Message ?? "Feedback submission not found.";

                    return RedirectToAction(nameof(Index));
                }

                var submission =
                    JsonConvert.DeserializeObject<FeedbackMonitorSubmissionDto>(
                        JsonConvert.SerializeObject(response.Result));

                if (submission == null)
                    return NotFound();

                // Load submission history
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

                // Load attachments through the Feedback API.
                // The API verifies AdminF/SubAdminF access and allocation.
                var documentResponse =
                    await _feedbackService.GetSubmissionDocumentsAsync(id);

                var attachments =
                    documentResponse?.IsSuccess == true &&
                    documentResponse.Result != null
                        ? JsonConvert.DeserializeObject<List<FeedbackDocumentMetadataDto>>(
                            JsonConvert.SerializeObject(documentResponse.Result))
                          ?? new List<FeedbackDocumentMetadataDto>()
                        : new List<FeedbackDocumentMetadataDto>();

                ViewBag.Attachments = attachments;

                return View(new FeedbackMonitorDetailsVm
                {
                    Submission = submission,
                    NewStatus = submission.CurrentStatus,
                    FeedbackCategory = submission.FeedbackCategory
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Unable to retrieve monitored Feedback submission {Id}", id);

                TempData["error"] = "Unable to retrieve Feedback details.";
                return RedirectToAction(nameof(Index));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateWorkflow(
            FeedbackMonitorDetailsVm model)
        {
            if (model.Submission.FeedbackSubmissionId <= 0)
                return BadRequest();

            if (string.IsNullOrWhiteSpace(model.NewStatus) &&
                string.IsNullOrWhiteSpace(model.FeedbackCategory))
            {
                TempData["error"] =
                    "Please select a status or classification to update.";

                return RedirectToAction(
                    nameof(Details),
                    new { id = model.Submission.FeedbackSubmissionId });
            }

            if (model.ActionRemarks?.Length > 1000)
            {
                TempData["error"] =
                    "Action remarks cannot exceed 1000 characters.";

                return RedirectToAction(
                    nameof(Details),
                    new { id = model.Submission.FeedbackSubmissionId });
            }

            try
            {
                var request = new FeedbackSubmissionWorkflowUpdateDto
                {
                    NewStatus = model.NewStatus,
                    FeedbackCategory = model.FeedbackCategory,
                    ActionRemarks = model.ActionRemarks
                };

                var response =
                    await _feedbackService.UpdateSubmissionWorkflowAsync(
                        model.Submission.FeedbackSubmissionId,
                        request);

                if (response?.IsSuccess == true)
                {
                    TempData["success"] =
                        response.Message ?? "Feedback workflow updated successfully.";
                }
                else
                {
                    TempData["error"] =
                        response?.Message ?? "Unable to update Feedback workflow.";
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Unable to update Feedback workflow for submission {Id}",
                    model.Submission.FeedbackSubmissionId);

                TempData["error"] = "An error occurred while updating Feedback.";
            }

            return RedirectToAction(
                nameof(Details),
                new { id = model.Submission.FeedbackSubmissionId });
        }

        [HttpGet]
        public async Task<IActionResult> DownloadAttachment(
    long id,
    Guid documentId)
        {
            if (id <= 0 || documentId == Guid.Empty)
                return BadRequest();

            try
            {
                // The Feedback API validates:
                // 1. User role
                // 2. SubAdmin application allocation
                // 3. Document belongs to the requested submission
                var response =
                    await _feedbackService.DownloadSubmissionDocumentAsync(
                        id,
                        documentId);

                if (response?.IsSuccess != true ||
                    response.Result == null)
                {
                    TempData["error"] =
                        response?.Message ?? "Unable to download attachment.";

                    return RedirectToAction(nameof(Details), new { id });
                }

                var document =
                    JsonConvert.DeserializeObject<FeedbackDocumentDownloadDto>(
                        JsonConvert.SerializeObject(response.Result));

                if (document?.DocumentData == null ||
                    document.DocumentData.Length == 0)
                {
                    TempData["error"] = "Attachment data is unavailable.";

                    return RedirectToAction(nameof(Details), new { id });
                }

                var fileName = Path.GetFileName(
                    document.DocumentName ?? "attachment");

                var contentType =
                    string.IsNullOrWhiteSpace(document.DocumentType)
                        ? "application/octet-stream"
                        : document.DocumentType;

                return File(
                    document.DocumentData,
                    contentType,
                    fileName);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Unable to download Feedback attachment {DocumentId} for submission {SubmissionId}",
                    documentId,
                    id);

                TempData["error"] = "Unable to download attachment.";

                return RedirectToAction(nameof(Details), new { id });
            }
        }
    }
}