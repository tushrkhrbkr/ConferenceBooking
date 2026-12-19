using ConferenceBooking.Web.Models;
using ConferenceBooking.Web.Models.Feedback;
using ConferenceBooking.Web.Service;
using ConferenceBooking.Web.Service.IService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using System.IO.Compression;

namespace ConferenceBooking.Web.Controllers
{
    [Authorize]
    public class FeedbackController : Controller
    {
        private readonly IFeedbackService _feedbackService;
        private readonly IUpDownloadService _upDownloadService;
        private readonly ILogger<FeedbackController> _logger;
        private readonly FeedbackReportGenerator _reportGenerator;
        private readonly IWebHostEnvironment _environment;

        public FeedbackController(
            IFeedbackService feedbackService,
            IUpDownloadService upDownloadService,
            FeedbackReportGenerator reportGenerator,
            IWebHostEnvironment environment,
            ILogger<FeedbackController> logger)
        {
            _feedbackService = feedbackService;
            _upDownloadService = upDownloadService;
            _reportGenerator = reportGenerator;
            _environment = environment;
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

            var allowedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                                        {
                                            ".pdf",
                                            ".doc",
                                            ".docx",
                                            ".xls",
                                            ".xlsx",
                                            ".jpg",
                                            ".jpeg",
                                            ".png"
                                };

            var uploadedFiles = request.Attachments?
                .Where(x => x != null && x.Length > 0)
                .ToList() ?? new List<IFormFile>();

            foreach (var file in uploadedFiles)
            {
                var extension = Path.GetExtension(file.FileName);

                if (string.IsNullOrWhiteSpace(extension) ||
                    !allowedExtensions.Contains(extension))
                {
                    ModelState.AddModelError(
                        nameof(request.Attachments),
                        $"File type not allowed: {Path.GetFileName(file.FileName)}");
                }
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
                // Step 1: Create feedback submission
                var response =
                    await _feedbackService.CreateSubmissionAsync(request);

                if (response?.IsSuccess != true || response.Result == null)
                {
                    TempData["error"] =
                        response?.Message ?? "Unable to submit feedback.";

                    await LoadApplicationsAsync();
                    return View(request);
                }

                var submission =
                    JsonConvert.DeserializeObject<FeedbackSubmissionListDto>(
                        JsonConvert.SerializeObject(response.Result));

                if (submission == null ||
                    submission.FeedbackSubmissionId <= 0)
                {
                    TempData["error"] =
                        "Feedback was submitted, but its reference could not be retrieved.";

                    return RedirectToAction(nameof(MyFeedback));
                }

                // Step 2: Upload attachments, if provided
                var files = request.Attachments?
                    .Where(x => x != null && x.Length > 0)
                    .ToList() ?? new List<IFormFile>();

                if (files.Any())
                {
                    var documents = new List<FeedbackDocumentsDto>();

                    foreach (var file in files)
                    {
                        using var memoryStream = new MemoryStream();

                        await file.CopyToAsync(memoryStream);

                        documents.Add(new FeedbackDocumentsDto
                        {
                            ReferenceID = submission.FeedbackSubmissionId,
                            DocumentName = Path.GetFileName(file.FileName),
                            DocumentData = memoryStream.ToArray(),
                            DocumentType = file.ContentType
                        });
                    }

                    var uploadResponse =
                        await _upDownloadService.UploadFeedbackDocument(documents);

                    if (uploadResponse?.IsSuccess != true)
                    {
                        _logger.LogWarning(
                            "Feedback {FeedbackId} was created, but attachment upload failed: {Message}",
                            submission.FeedbackSubmissionId,
                            uploadResponse?.Message);

                        TempData["warning"] =
                            $"Feedback {submission.FeedbackNumber} was submitted, " +
                            "but one or more attachments could not be uploaded. " +
                            "Please contact the administrator.";

                        return RedirectToAction(nameof(MyFeedback));
                    }
                }

                TempData["success"] =
                    files.Any()
                        ? $"Feedback {submission.FeedbackNumber} submitted successfully with attachments."
                        : $"Feedback {submission.FeedbackNumber} submitted successfully.";

                return RedirectToAction(nameof(MyFeedback));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Feedback submission failed.");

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

                var documentResponse =  await _upDownloadService.GetFeedbackDocumentMetadata(id, "Tbl_Feedback_DocumentRepository");

                var attachments =
                    documentResponse?.IsSuccess == true &&
                    documentResponse.Result != null
                        ? JsonConvert.DeserializeObject<List<FeedbackDocumentMetadataDto>>(
                            JsonConvert.SerializeObject(documentResponse.Result))
                          ?? new List<FeedbackDocumentMetadataDto>()
                        : new List<FeedbackDocumentMetadataDto>();

                ViewBag.Attachments = attachments;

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

        [HttpGet]
        public async Task<IActionResult> DownloadAttachment(Guid documentId)
        {
            if (documentId == Guid.Empty)
                return BadRequest();

            try
            {
                // Retrieve the document first, then verify ownership.
                var documentResponse =
                    await _upDownloadService.GetFeedbackDocumentById(documentId);

                if (documentResponse?.IsSuccess != true ||
                    documentResponse.Result == null)
                {
                    return NotFound("Attachment not found.");
                }

                var document =
                    JsonConvert.DeserializeObject<FeedbackDocumentDownloadDto>(
                        JsonConvert.SerializeObject(documentResponse.Result));

                if (document == null ||
                    document.DocumentData == null ||
                    document.DocumentData.Length == 0)
                {
                    return NotFound("Attachment data is unavailable.");
                }

                // Do not use a client-supplied submission ID for authorization.
                // Resolve the document's ReferenceID from the returned document.
                var fullDocument =
                    JsonConvert.DeserializeObject<FeedbackDocumentsDto>(
                        JsonConvert.SerializeObject(documentResponse.Result));

                if (fullDocument == null || fullDocument.ReferenceID <= 0)
                    return NotFound();

                var ownerResponse =
                    await _feedbackService.GetMySubmissionByIdAsync(
                        fullDocument.ReferenceID);

                if (ownerResponse?.IsSuccess != true ||
                    ownerResponse.Result == null)
                    return Forbid();

                var fileName = Path.GetFileName(
                    document.DocumentName ?? "attachment");

                var contentType = document.DocumentType;

                if (string.IsNullOrWhiteSpace(contentType) ||
                    contentType == "application/octet-stream")
                {
                    contentType = "application/octet-stream";
                }

                return File(
                    document.DocumentData,
                    contentType,
                    fileName);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Unable to download feedback attachment {DocumentId}",
                    documentId);

                return StatusCode(500, "Unable to download attachment.");
            }
        }


        [HttpGet]
        public async Task<IActionResult> DownloadReport(long id)
        {
            if (id <= 0)
                return BadRequest();

            try
            {
                // Retrieve submission. The API returns only the current user's submission.
                var response =
                    await _feedbackService.GetMySubmissionByIdAsync(id);

                if (response?.IsSuccess != true || response.Result == null)
                    return NotFound("Feedback submission not found.");

                var submission =
                    JsonConvert.DeserializeObject<FeedbackSubmissionListDto>(
                        JsonConvert.SerializeObject(response.Result));

                if (submission == null)
                    return NotFound();

                // Retrieve history using the existing endpoint.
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

                history.AuditHistory = new List<FeedbackAuditHistoryItemDto>();

                // Retrieve metadata using the existing UpDownload service.
                var documentResponse =
                    await _upDownloadService.GetFeedbackDocumentMetadata(
                        id,
                        "Tbl_Feedback_DocumentRepository");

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
                    Submission = submission,
                    History = history,
                    Attachments = attachments
                };

                var templatePath = Path.Combine(
                    _environment.ContentRootPath,
                    "Reports",
                    "Feedback",
                    "FeedbackReportUser.frx");

                var pdfBytes = _reportGenerator.GeneratePdf(
                    reportData,
                    templatePath);

                var safeNumber = string.Concat(
                    submission.FeedbackNumber.Select(c =>
                        Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));

                var pdfFileName = $"Feedback-{safeNumber}.pdf";

                if (!attachments.Any())
                {
                    return File(
                        pdfBytes,
                        "application/pdf",
                        pdfFileName);
                }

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
                    // ZipArchiveMode.Create does not support GetEntry().
                    var addedEntryNames = new HashSet<string>(
                        StringComparer.OrdinalIgnoreCase);

                    foreach (var attachment in attachments)
                    {
                        // Download document and resolve its actual owning submission.
                        var downloadResponse =
                            await _upDownloadService.GetFeedbackDocumentById(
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

                        var fullDocument =
                            JsonConvert.DeserializeObject<FeedbackDocumentsDto>(
                                JsonConvert.SerializeObject(downloadResponse.Result));

                        if (document?.DocumentData == null ||
                            document.DocumentData.Length == 0 ||
                            fullDocument == null ||
                            fullDocument.ReferenceID != id)
                        {
                            throw new InvalidOperationException(
                                $"Attachment ownership or data validation failed: {attachment.DocumentName}");
                        }

                        // Verify that this submission belongs to the current user.
                        var ownerResponse =
                            await _feedbackService.GetMySubmissionByIdAsync(
                                fullDocument.ReferenceID);

                        if (ownerResponse?.IsSuccess != true ||
                            ownerResponse.Result == null)
                        {
                            throw new UnauthorizedAccessException(
                                "Attachment does not belong to the current user.");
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
            catch (UnauthorizedAccessException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Unauthorized Feedback report download attempt for {Id}",
                    id);

                return Forbid();
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Unable to generate Feedback report for {Id}",
                    id);

                return StatusCode(
                    500,
                    "Unable to generate the Feedback report. Please try again.");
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