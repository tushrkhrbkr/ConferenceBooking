using ConferenceBooking.Web.Models.Feedback;
using ConferenceBooking.Web.Service;
using ConferenceBooking.Web.Service.IService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Newtonsoft.Json;
using System.IO.Compression;
using System.Text;

namespace ConferenceBooking.Web.Controllers
{
    [Authorize(Roles = "AdminF,SubAdminF")]
    public class FeedbackMonitorController : Controller
    {
        private readonly IFeedbackService _feedbackService;
        private readonly ILogger<FeedbackMonitorController> _logger;
        private readonly FeedbackReportGenerator _reportGenerator;
        private readonly IWebHostEnvironment _environment;

        public FeedbackMonitorController(
            IFeedbackService feedbackService,
            FeedbackReportGenerator reportGenerator,
            IWebHostEnvironment environment,
            ILogger<FeedbackMonitorController> logger)
        {
            _feedbackService = feedbackService;
            _reportGenerator = reportGenerator;
            _environment = environment;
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
        public async Task<IActionResult> DownloadSummary(int? feedbackApplicationId)
        {
            try
            {
                var response =
                    await _feedbackService.GetDashboardSummaryAsync(
                        feedbackApplicationId);

                if (response?.IsSuccess != true || response.Result == null)
                {
                    TempData["error"] =
                        response?.Message ?? "Unable to generate statistical summary.";

                    return RedirectToAction(nameof(Index));
                }

                var summary =
                    JsonConvert.DeserializeObject<FeedbackDashboardSummaryDto>(
                        JsonConvert.SerializeObject(response.Result));

                if (summary == null)
                    return StatusCode(500, "Unable to generate statistical summary.");

                var csv = new StringBuilder();

                csv.AppendLine("Feedback Statistical Summary");
                csv.AppendLine($"Generated On,{DateTime.Now:dd-MMM-yyyy HH:mm}");
                csv.AppendLine();

                csv.AppendLine("Category,Count");
                csv.AppendLine($"Total Feedback,{summary.TotalCount}");
                csv.AppendLine($"Open,{summary.OpenCount}");
                csv.AppendLine($"Stashed,{summary.StashedCount}");
                csv.AppendLine($"Resolved,{summary.ResolvedCount}");
                csv.AppendLine($"Trash,{summary.TrashCount}");

                var bytes = Encoding.UTF8.GetPreamble()
                    .Concat(Encoding.UTF8.GetBytes(csv.ToString()))
                    .ToArray();

                var fileName =
                    $"Feedback-Statistical-Summary-{DateTime.Now:yyyyMMdd-HHmmss}.csv";

                return File(bytes, "text/csv; charset=utf-8", fileName);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Unable to download Feedback statistical summary.");

                TempData["error"] =
                    "Unable to generate statistical summary.";

                return RedirectToAction(nameof(Index));
            }
        }

        [HttpGet]
        public async Task<IActionResult> Details(
                long id,
                int? feedbackApplicationId,
                string? status,
                string? category,
                string? searchTerm,
                DateTime? fromDate,
                DateTime? toDate,
                int pageNumber = 1,
                int pageSize = 20)

        {
            if (id <= 0)
                return BadRequest();

            ViewBag.ReturnFilters = new
            {
                FeedbackApplicationId = feedbackApplicationId,
                Status = status,
                Category = category,
                SearchTerm = searchTerm,
                FromDate = fromDate?.ToString("yyyy-MM-dd"),
                ToDate = toDate?.ToString("yyyy-MM-dd"),
                PageNumber = pageNumber,
                PageSize = pageSize
            };

            try
            {
                var response =
                    await _feedbackService.GetMonitorSubmissionByIdAsync(id);

                if (response?.IsSuccess != true || response.Result == null)
                {
                    TempData["error"] =
                        response?.Message ?? "Feedback submission not found.";

                        return RedirectToAction(
                             nameof(Index),
                             new
                             {
                                 feedbackApplicationId,
                                 status,
                                 category,
                                 searchTerm,
                                 fromDate,
                                 toDate,
                                 pageNumber,
                                 pageSize
                             });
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
                    FeedbackCategory = submission.FeedbackCategory,

                    ReturnFeedbackApplicationId = feedbackApplicationId,
                    ReturnStatus = status,
                    ReturnCategory = category,
                    ReturnSearchTerm = searchTerm,
                    ReturnFromDate = fromDate,
                    ReturnToDate = toDate,
                    ReturnPageNumber = pageNumber,
                    ReturnPageSize = pageSize
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Unable to retrieve monitored Feedback submission {Id}", id);

                TempData["error"] = "Unable to retrieve Feedback details.";

                return RedirectToAction(
                    nameof(Index),
                    new
                    {
                        feedbackApplicationId,
                        status,
                        category,
                        searchTerm,
                        fromDate,
                        toDate,
                        pageNumber,
                        pageSize
                    });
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
                    new
                    {
                        id = model.Submission.FeedbackSubmissionId,
                        feedbackApplicationId = model.ReturnFeedbackApplicationId,
                        status = model.ReturnStatus,
                        category = model.ReturnCategory,
                        searchTerm = model.ReturnSearchTerm,
                        fromDate = model.ReturnFromDate,
                        toDate = model.ReturnToDate,
                        pageNumber = model.ReturnPageNumber,
                        pageSize = model.ReturnPageSize
                    });
            }

            if (model.ActionRemarks?.Length > 1000)
            {
                TempData["error"] =
                    "Action remarks cannot exceed 1000 characters.";

                return RedirectToAction(
                    nameof(Details),
                    new
                    {
                        id = model.Submission.FeedbackSubmissionId,
                        feedbackApplicationId = model.ReturnFeedbackApplicationId,
                        status = model.ReturnStatus,
                        category = model.ReturnCategory,
                        searchTerm = model.ReturnSearchTerm,
                        fromDate = model.ReturnFromDate,
                        toDate = model.ReturnToDate,
                        pageNumber = model.ReturnPageNumber,
                        pageSize = model.ReturnPageSize
                    });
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
                new
                {
                    id = model.Submission.FeedbackSubmissionId,
                    feedbackApplicationId = model.ReturnFeedbackApplicationId,
                    status = model.ReturnStatus,
                    category = model.ReturnCategory,
                    searchTerm = model.ReturnSearchTerm,
                    fromDate = model.ReturnFromDate,
                    toDate = model.ReturnToDate,
                    pageNumber = model.ReturnPageNumber,
                    pageSize = model.ReturnPageSize
                });
        }

        [HttpGet]
        public async Task<IActionResult> DownloadAttachment(
                    long id,
                    Guid documentId,
                    int? feedbackApplicationId,
                    string? status,
                    string? category,
                    string? searchTerm,
                    DateTime? fromDate,
                    DateTime? toDate,
                    int pageNumber = 1,
                    int pageSize = 20)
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

                    return RedirectToAction(
                        nameof(Details),
                        new
                        {
                            id,
                            feedbackApplicationId,
                            status,
                            category,
                            searchTerm,
                            fromDate,
                            toDate,
                            pageNumber,
                            pageSize
                        });
                }

                var document =
                    JsonConvert.DeserializeObject<FeedbackDocumentDownloadDto>(
                        JsonConvert.SerializeObject(response.Result));

                if (document?.DocumentData == null ||
                    document.DocumentData.Length == 0)
                {
                    TempData["error"] = "Attachment data is unavailable.";

                    return RedirectToAction(
                        nameof(Details),
                        new
                        {
                            id,
                            feedbackApplicationId,
                            status,
                            category,
                            searchTerm,
                            fromDate,
                            toDate,
                            pageNumber,
                            pageSize
                        });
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

                return RedirectToAction(
                    nameof(Details),
                    new
                    {
                        id,
                        feedbackApplicationId,
                        status,
                        category,
                        searchTerm,
                        fromDate,
                        toDate,
                        pageNumber,
                        pageSize
                    });
            }
        }


        [HttpGet]
        public async Task<IActionResult> DownloadReport(long id)
        {
            if (id <= 0)
                return BadRequest();

            try
            {
                // Retrieve submission through the existing authorized endpoint.
                var response =
                    await _feedbackService.GetMonitorSubmissionByIdAsync(id);

                if (response?.IsSuccess != true || response.Result == null)
                    return NotFound("Feedback submission not found.");

                var submission =
                    JsonConvert.DeserializeObject<FeedbackMonitorSubmissionDto>(
                        JsonConvert.SerializeObject(response.Result));

                if (submission == null)
                    return NotFound();

                // Retrieve history through the existing Feedback API.
                var historyResponse =
                    await _feedbackService.GetSubmissionHistoryAsync(id);

                if (historyResponse?.IsSuccess != true ||
                    historyResponse.Result == null)
                {
                    return StatusCode(502, "Unable to retrieve submission history.");
                }

                var history =
                    JsonConvert.DeserializeObject<FeedbackSubmissionHistoryDto>(
                        JsonConvert.SerializeObject(historyResponse.Result))
                    ?? new FeedbackSubmissionHistoryDto();

                // Retrieve attachment metadata through the existing authorized API.
                var documentResponse =
                    await _feedbackService.GetSubmissionDocumentsAsync(id);

                if (documentResponse?.IsSuccess != true)
                    return StatusCode(502, "Unable to retrieve attachment metadata.");

                var attachments =
                    documentResponse.Result == null
                        ? new List<FeedbackDocumentMetadataDto>()
                        : JsonConvert.DeserializeObject<List<FeedbackDocumentMetadataDto>>(
                            JsonConvert.SerializeObject(documentResponse.Result))
                          ?? new List<FeedbackDocumentMetadataDto>();

                var reportData = new FeedbackReportData
                {
                    MonitorSubmission = submission,
                    History = history,
                    Attachments = attachments
                };

                var templatePath = Path.Combine(
                    _environment.ContentRootPath,
                    "Reports",
                    "Feedback",
                    "FeedbackReport.frx");

                var pdfBytes = _reportGenerator.GeneratePdf(
                    reportData,
                    templatePath);

                var safeNumber = string.Concat(
                    submission.FeedbackNumber.Select(c =>
                        Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));

                var pdfFileName = $"Feedback-{safeNumber}.pdf";

                // No attachments: return PDF directly.
                if (!attachments.Any())
                {
                    return File(
                        pdfBytes,
                        "application/pdf",
                        pdfFileName);
                }

                // Attachments exist: create ZIP with PDF and original files.
                using var zipStream = new MemoryStream();

                using (var archive = new ZipArchive(
                           zipStream,
                           ZipArchiveMode.Create,
                           leaveOpen: true))
                {
                    var pdfEntry = archive.CreateEntry(
                        pdfFileName,
                        CompressionLevel.Optimal);

                    using (var entryStream = pdfEntry.Open())
                    {
                        await entryStream.WriteAsync(
                            pdfBytes, 0, pdfBytes.Length);
                    }
                    // Avoid duplicate ZIP entry names.
                    var addedEntryNames = new HashSet<string>(
                        StringComparer.OrdinalIgnoreCase);

                    foreach (var attachment in attachments)
                    {
                        // This API validates role, allocation and document ownership.
                        var downloadResponse =
                            await _feedbackService.DownloadSubmissionDocumentAsync(
                                id,
                                attachment.DocumentID);

                        if (downloadResponse?.IsSuccess != true ||
                            downloadResponse.Result == null)
                        {
                            throw new InvalidOperationException(
                                $"Unable to retrieve attachment: {attachment.DocumentName}");
                        }

                        var document =
                            JsonConvert.DeserializeObject<FeedbackDocumentDownloadDto>(
                                JsonConvert.SerializeObject(downloadResponse.Result));

                        if (document?.DocumentData == null ||
                            document.DocumentData.Length == 0)
                        {
                            throw new InvalidOperationException(
                                $"Attachment data is unavailable: {attachment.DocumentName}");
                        }

                        var originalName = Path.GetFileName(document.DocumentName ?? "attachment");

                        var nameWithoutExtension =
                            Path.GetFileNameWithoutExtension(originalName);

                        var extension = Path.GetExtension(originalName);

                        var entryName = $"Attachments/{originalName}";

                        var duplicateCount = 1;

                        while (!addedEntryNames.Add(entryName))
                        {
                            entryName =
                                $"Attachments/{nameWithoutExtension}_{duplicateCount++}{extension}";
                        }

                        var fileEntry = archive.CreateEntry(
                            entryName,
                            CompressionLevel.Optimal);

                        using var fileStream = fileEntry.Open();

                        await fileStream.WriteAsync(
                            document.DocumentData,
                            0,
                            document.DocumentData.Length);
                    }
                }

                zipStream.Position = 0;

                return File(
                    zipStream.ToArray(),
                    "application/zip",
                    $"Feedback-{safeNumber}.zip");
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Feedback report generation failed. SubmissionId: {Id}. Exception: {ExceptionDetails}",
                    id,
                    ex.ToString());

                return StatusCode(
                    500,
                    "Unable to generate the Feedback report. Please check the application logs.");
            }
        }

        [HttpGet]
        public async Task<IActionResult> ApplicationStatistics()
        {
            try
            {
                var response =
                    await _feedbackService.GetApplicationStatisticsAsync();

                if (response?.IsSuccess != true)
                {
                    TempData["error"] =
                        response?.Message ??
                        "Unable to retrieve application-wise statistics.";

                    return View(
                        new FeedbackApplicationStatisticsVm());
                }

                var statistics =
                    response.Result == null
                        ? new List<FeedbackApplicationStatisticsDto>()
                        : JsonConvert.DeserializeObject<
                            List<FeedbackApplicationStatisticsDto>>(
                            JsonConvert.SerializeObject(response.Result))
                          ?? new List<FeedbackApplicationStatisticsDto>();

                var model = new FeedbackApplicationStatisticsVm
                {
                    Statistics = statistics
                };

                return View(model);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Unable to load Feedback application-wise statistics.");

                TempData["error"] =
                    "An error occurred while retrieving application-wise statistics.";

                return View(
                    new FeedbackApplicationStatisticsVm());
            }
        }


    }
}