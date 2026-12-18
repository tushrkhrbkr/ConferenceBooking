using ConferenceBooking.Services.FeedbackAPI.Data;
using ConferenceBooking.Services.FeedbackAPI.Models;
using ConferenceBooking.Services.FeedbackAPI.Models.Dto;
using ConferenceBooking.Services.FeedbackAPI.Service.IService;
using Microsoft.EntityFrameworkCore;
using System.Net.Http;
using System.Text.Json;

namespace ConferenceBooking.Services.FeedbackAPI.Service
{
    public class FeedbackAPIService : IFeedbackAPIService
    {
        private readonly ApplicationDbContext _db;
        private readonly ILogger<FeedbackAPIService> _logger;
        private readonly ICurrentUserService _currentUser;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IConfiguration _configuration;

        public FeedbackAPIService(
            ApplicationDbContext db,
            ILogger<FeedbackAPIService> logger,
            ICurrentUserService currentUser,
            IHttpClientFactory httpClientFactory,
            IHttpContextAccessor httpContextAccessor,
            IConfiguration configuration)
        {
            _db = db;
            _logger = logger;
            _currentUser = currentUser;
            _httpClientFactory = httpClientFactory;
            _httpContextAccessor = httpContextAccessor;
            _configuration = configuration;
        }

        public async Task<ResponseDto> GetActiveUsersAsync()
        {
            var response = new ResponseDto();

            try
            {
                var now = DateTime.UtcNow;

                var users = await _db.UserProfiles
                    .AsNoTracking()
                    .Where(user => user.IsActive)
                    .OrderBy(user => user.DisplayName)
                    .Select(user => new UserProfileDto
                    {
                        Id = user.Id,
                        UserId = user.UserId,
                        Username = user.Username,
                        DisplayName = user.DisplayName,
                        Designation = user.Designation,
                        EmailAddress = user.EmailAddress,
                        MobileNumber = user.MobileNumber,
                        DeskPhone = user.DeskPhone,
                        DepartmentId = user.DepartmentId,
                        IsActive = user.IsActive,

                        IsSubadmin = _db.FeedbackApplicationMonitorAllocations
                            .Any(allocation =>
                                allocation.SubAdminUserId == user.UserId &&
                                allocation.IsActive &&
                                allocation.EffectiveFromUtc <= now &&
                                (!allocation.EffectiveToUtc.HasValue ||
                                 allocation.EffectiveToUtc.Value > now)),

                        CreatedAtUtc = user.CreatedAtUtc,
                        UpdatedAtUtc = user.UpdatedAtUtc,
                        RowVersion = user.RowVersion
                    })
                    .ToListAsync();

                response.Result = users;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error retrieving active Feedback users.");

                response.IsSuccess = false;
                response.Message =
                    "Unable to retrieve active users.";
                response.StatusCode = 500;
            }

            return response;
        }

        public async Task<ResponseDto> CreateSubmissionAsync(
            FeedbackSubmissionCreateDto request)
        {
            var response = new ResponseDto();

            try
            {
                var userId = _currentUser.UserId;

                if (string.IsNullOrWhiteSpace(userId))
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Authenticated user could not be identified.";
                    response.StatusCode = 401;
                    return response;
                }

                if (request == null ||
                    request.FeedbackApplicationId <= 0 ||
                    string.IsNullOrWhiteSpace(request.Subject) ||
                    string.IsNullOrWhiteSpace(request.Description))
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Application, subject and description are required.";
                    response.StatusCode = 400;
                    return response;
                }

                var subject = request.Subject.Trim();
                var description = request.Description.Trim();

                if (subject.Length > 200)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Subject cannot exceed 200 characters.";
                    response.StatusCode = 400;
                    return response;
                }

                if (description.Length == 0)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Feedback description is required.";
                    response.StatusCode = 400;
                    return response;
                }

                if (description.Length > 5000)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Feedback description cannot exceed 5000 characters.";
                    response.StatusCode = 400;
                    return response;
                }

                var userExists = await _db.UserProfiles
                    .AnyAsync(x =>
                        x.UserId == userId &&
                        x.IsActive);

                if (!userExists)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Active user profile not found.";
                    response.StatusCode = 404;
                    return response;
                }

                var application = await _db.FeedbackApplications
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x =>
                        x.FeedbackApplicationId ==
                            request.FeedbackApplicationId &&
                        x.IsActive);

                if (application == null)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Active Feedback application not found.";
                    response.StatusCode = 404;
                    return response;
                }

                FeedbackModule? module = null;

                if (request.FeedbackModuleId.HasValue)
                {
                    module = await _db.FeedbackModules
                        .AsNoTracking()
                        .FirstOrDefaultAsync(x =>
                            x.FeedbackModuleId ==
                                request.FeedbackModuleId.Value &&
                            x.FeedbackApplicationId ==
                                request.FeedbackApplicationId &&
                            x.IsActive);

                    if (module == null)
                    {
                        response.IsSuccess = false;
                        response.Message =
                            "Active Feedback module not found in the selected application.";
                        response.StatusCode = 404;
                        return response;
                    }
                }

                var now = DateTime.UtcNow;

                var feedbackNumber =
                    $"FB-{now:yyyyMMdd}-{Guid.NewGuid():N}"[..21];

                await using var transaction =
                    await _db.Database.BeginTransactionAsync();

                var submission = new FeedbackSubmission
                {
                    FeedbackNumber = feedbackNumber,
                    FeedbackApplicationId =
                        request.FeedbackApplicationId,
                    FeedbackModuleId = request.FeedbackModuleId,
                    Subject = subject,
                    Description = description,
                    SubmittedByUserId = userId,
                    SubmittedAtUtc = now,
                    CurrentStatus = "Open",
                    IsActive = true
                };

                _db.FeedbackSubmissions.Add(submission);

                await _db.SaveChangesAsync();

                var statusHistory = new FeedbackStatusHistory
                {
                    FeedbackSubmissionId =
                        submission.FeedbackSubmissionId,
                    PreviousStatus = null,
                    NewStatus = "Open",
                    ActionRemarks = "Feedback submitted.",
                    ActionByUserId = userId,
                    ActionAtUtc = now
                };

                _db.FeedbackStatusHistories.Add(statusHistory);

                var auditLog = new FeedbackAuditLog
                {
                    EntityName = "FeedbackSubmission",
                    EntityId =
                        submission.FeedbackSubmissionId.ToString(),
                    ActionType = "CREATE",
                    OldValuesJson = null,
                    NewValuesJson = JsonSerializer.Serialize(new
                    {
                        submission.FeedbackNumber,
                        submission.FeedbackApplicationId,
                        submission.FeedbackModuleId,
                        submission.Subject,
                        submission.CurrentStatus
                    }),
                    ActionByUserId = userId,
                    ActionAtUtc = now
                };

                _db.FeedbackAuditLogs.Add(auditLog);

                await _db.SaveChangesAsync();

                await transaction.CommitAsync();

                response.Result = new FeedbackSubmissionDto
                {
                    FeedbackSubmissionId =
                        submission.FeedbackSubmissionId,

                    FeedbackNumber = submission.FeedbackNumber,

                    FeedbackApplicationId =
                        submission.FeedbackApplicationId,

                    ApplicationName = application.ApplicationName,

                    FeedbackModuleId = submission.FeedbackModuleId,

                    ModuleName = module?.ModuleName,

                    Subject = submission.Subject,

                    Description = submission.Description,

                    SubmittedByUserId =
                        submission.SubmittedByUserId,

                    SubmittedAtUtc = submission.SubmittedAtUtc,

                    CurrentStatus = submission.CurrentStatus
                };

                response.Message =
                    "Feedback submitted successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error creating Feedback submission.");

                response.IsSuccess = false;
                response.Message =
                    "An error occurred while submitting feedback.";
                response.StatusCode = 500;
            }

            return response;
        }

        public async Task<ResponseDto> GetMySubmissionsAsync()
        {
            var response = new ResponseDto();

            try
            {
                var userId = _currentUser.UserId;

                if (string.IsNullOrWhiteSpace(userId))
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Authenticated user could not be identified.";
                    response.StatusCode = 401;
                    return response;
                }

                var submissions = await
                    (from submission in _db.FeedbackSubmissions.AsNoTracking()
                     join application in _db.FeedbackApplications.AsNoTracking()
                         on submission.FeedbackApplicationId
                         equals application.FeedbackApplicationId
                     join module in _db.FeedbackModules.AsNoTracking()
                         on submission.FeedbackModuleId
                         equals (int?)module.FeedbackModuleId into moduleGroup
                     from module in moduleGroup.DefaultIfEmpty()
                     join user in _db.UserProfiles.AsNoTracking()
                        on submission.SubmittedByUserId equals user.UserId
                     where submission.SubmittedByUserId == userId
                           && submission.IsActive
                     orderby submission.SubmittedAtUtc descending
                     select new FeedbackSubmissionDto
                     {
                         FeedbackSubmissionId =
                             submission.FeedbackSubmissionId,

                         FeedbackNumber = submission.FeedbackNumber,

                         FeedbackApplicationId =
                             submission.FeedbackApplicationId,

                         ApplicationName = application.ApplicationName,

                         FeedbackModuleId = submission.FeedbackModuleId,

                         ModuleName = module != null
                             ? module.ModuleName
                             : null,

                         Subject = submission.Subject,

                         Description = submission.Description,

                         SubmittedByUserId =
                             submission.SubmittedByUserId,

                         SubmittedByName = user.DisplayName,
                         Designation = user.Designation,
                         EmailAddress = user.EmailAddress,
                         MobileNumber = user.MobileNumber,

                         SubmittedAtUtc = submission.SubmittedAtUtc,

                         CurrentStatus = submission.CurrentStatus,

                         FeedbackCategory = submission.FeedbackCategory
                     })
                    .ToListAsync();

                response.Result = submissions;
                response.Message =
                    "Your Feedback submissions retrieved successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error retrieving Feedback submissions for the logged-in user.");

                response.IsSuccess = false;
                response.Message =
                    "Unable to retrieve your Feedback submissions.";
                response.StatusCode = 500;
            }

            return response;
        }

        public async Task<ResponseDto> GetMySubmissionByIdAsync(
    long feedbackSubmissionId)
        {
            var response = new ResponseDto();

            try
            {
                var userId = _currentUser.UserId;

                if (string.IsNullOrWhiteSpace(userId))
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Authenticated user could not be identified.";
                    response.StatusCode = 401;
                    return response;
                }

                if (feedbackSubmissionId <= 0)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Invalid Feedback submission ID.";
                    response.StatusCode = 400;
                    return response;
                }

                var submission = await
                    (from item in _db.FeedbackSubmissions.AsNoTracking()
                     join application in _db.FeedbackApplications.AsNoTracking()
                         on item.FeedbackApplicationId
                         equals application.FeedbackApplicationId
                     join module in _db.FeedbackModules.AsNoTracking()
                         on item.FeedbackModuleId
                         equals (int?)module.FeedbackModuleId into moduleGroup
                     from module in moduleGroup.DefaultIfEmpty()
                     join user in _db.UserProfiles.AsNoTracking()
                           on item.SubmittedByUserId equals user.UserId
                     where item.FeedbackSubmissionId == feedbackSubmissionId
                           && item.SubmittedByUserId == userId
                           && item.IsActive
                     select new FeedbackSubmissionDto
                     {
                         FeedbackSubmissionId =
                             item.FeedbackSubmissionId,

                         FeedbackNumber = item.FeedbackNumber,

                         FeedbackApplicationId =
                             item.FeedbackApplicationId,

                         ApplicationName = application.ApplicationName,

                         FeedbackModuleId = item.FeedbackModuleId,

                         ModuleName = module != null
                             ? module.ModuleName
                             : null,

                         Subject = item.Subject,

                         Description = item.Description,

                         SubmittedByUserId = item.SubmittedByUserId,

                         SubmittedByName = user.DisplayName,
                         Designation = user.Designation,
                         EmailAddress = user.EmailAddress,
                         MobileNumber = user.MobileNumber,

                         SubmittedAtUtc = item.SubmittedAtUtc,

                         CurrentStatus = item.CurrentStatus,

                         FeedbackCategory = item.FeedbackCategory
                     })
                    .FirstOrDefaultAsync();

                if (submission == null)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Feedback submission not found.";
                    response.StatusCode = 404;
                    return response;
                }

                response.Result = submission;
                response.Message =
                    "Feedback submission retrieved successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error retrieving Feedback submission {SubmissionId}.",
                    feedbackSubmissionId);

                response.IsSuccess = false;
                response.Message =
                    "Unable to retrieve the Feedback submission.";
                response.StatusCode = 500;
            }

            return response;
        }

        public async Task<ResponseDto> GetMonitorSubmissionsAsync(
            int? feedbackApplicationId,
            string? status,
            string? category,
            string? searchTerm,
            DateTime? fromDate,
            DateTime? toDate,
            int pageNumber,
            int pageSize)
        {
            var response = new ResponseDto();

            try
            {
                var userId = _currentUser.UserId;

                if (string.IsNullOrWhiteSpace(userId))
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Authenticated user could not be identified.";
                    response.StatusCode = 401;
                    return response;
                }

                var isAdmin = _currentUser.IsInRole("AdminF");
                var isSubAdmin = _currentUser.IsInRole("SubAdminF");

                if (!isAdmin && !isSubAdmin)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "You are not authorized to monitor Feedback submissions.";
                    response.StatusCode = 403;
                    return response;
                }

                if (feedbackApplicationId.HasValue &&
                    feedbackApplicationId.Value <= 0)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Invalid Feedback application ID.";
                    response.StatusCode = 400;
                    return response;
                }

                if (pageNumber < 1 || pageSize < 1 || pageSize > 100)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Page number must be positive and page size must be between 1 and 100.";
                    response.StatusCode = 400;
                    return response;
                }

                var allowedStatuses = new[]
                {
            "Open",
            "Stashed",
            "Resolved",
            "Trash"
        };

                if (!string.IsNullOrWhiteSpace(status) &&
                    !allowedStatuses.Contains(
                        status.Trim(),
                        StringComparer.OrdinalIgnoreCase))
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Invalid Feedback status.";
                    response.StatusCode = 400;
                    return response;
                }

                var allowedCategories = new[]
                    {
                        "Troubleshooting",
                        "FeatureUpgrade"
                    };

                if (!string.IsNullOrWhiteSpace(category) &&
                    !allowedCategories.Contains(
                        category.Trim(),
                        StringComparer.OrdinalIgnoreCase))
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Invalid Feedback category. Allowed values are Troubleshooting and FeatureUpgrade.";
                    response.StatusCode = 400;
                    return response;
                }

                if (!string.IsNullOrWhiteSpace(searchTerm) &&
                    searchTerm.Trim().Length > 100)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Search term cannot exceed 100 characters.";
                    response.StatusCode = 400;
                    return response;
                }

                if (fromDate.HasValue && toDate.HasValue &&
                    fromDate.Value.Date > toDate.Value.Date)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "From date cannot be later than To date.";
                    response.StatusCode = 400;
                    return response;
                }

                if ((fromDate.HasValue && fromDate.Value == DateTime.MinValue) ||
                    (toDate.HasValue && toDate.Value == DateTime.MinValue))
                {
                    response.IsSuccess = false;
                    response.Message = "Invalid date range.";
                    response.StatusCode = 400;
                    return response;
                }

                var query =
                    from submission in _db.FeedbackSubmissions.AsNoTracking()

                    join application in _db.FeedbackApplications.AsNoTracking()
                        on submission.FeedbackApplicationId
                        equals application.FeedbackApplicationId

                    join module in _db.FeedbackModules.AsNoTracking()
                        on submission.FeedbackModuleId
                        equals (int?)module.FeedbackModuleId into moduleGroup

                    from module in moduleGroup.DefaultIfEmpty()

                    join user in _db.UserProfiles.AsNoTracking()
                        on submission.SubmittedByUserId
                        equals user.UserId

                    where submission.IsActive

                    select new FeedbackMonitorSubmissionDto
                    {
                        FeedbackSubmissionId =
                            submission.FeedbackSubmissionId,

                        FeedbackNumber = submission.FeedbackNumber,

                        FeedbackApplicationId =
                            submission.FeedbackApplicationId,

                        ApplicationName = application.ApplicationName,

                        FeedbackModuleId = submission.FeedbackModuleId,

                        ModuleName = module != null
                            ? module.ModuleName
                            : null,

                        Subject = submission.Subject,

                        Description = submission.Description,

                        SubmittedByUserId =
                            submission.SubmittedByUserId,

                        SubmittedByName = user.DisplayName,

                        Designation = user.Designation,

                        EmailAddress = user.EmailAddress,

                        MobileNumber = user.MobileNumber,

                        SubmittedAtUtc = submission.SubmittedAtUtc,

                        CurrentStatus = submission.CurrentStatus,

                        FeedbackCategory = submission.FeedbackCategory
                    };

                // SubAdminF can monitor only currently allocated applications.
                if (!isAdmin)
                {
                    var now = DateTime.UtcNow;

                    var allocatedApplicationIds =
                        _db.FeedbackApplicationMonitorAllocations
                            .AsNoTracking()
                            .Where(allocation =>
                                allocation.SubAdminUserId == userId &&
                                allocation.IsActive &&
                                allocation.EffectiveFromUtc <= now &&
                                (!allocation.EffectiveToUtc.HasValue ||
                                 allocation.EffectiveToUtc.Value > now))
                            .Select(allocation =>
                                allocation.FeedbackApplicationId);

                    query = query.Where(submission =>
                        allocatedApplicationIds.Contains(
                            submission.FeedbackApplicationId));
                }

                if (feedbackApplicationId.HasValue)
                {
                    query = query.Where(submission =>
                        submission.FeedbackApplicationId ==
                        feedbackApplicationId.Value);
                }

                if (!string.IsNullOrWhiteSpace(status))
                {
                    var selectedStatus = status.Trim();

                    query = query.Where(submission =>
                        submission.CurrentStatus == selectedStatus);
                }

                if (!string.IsNullOrWhiteSpace(category))
                {
                    var selectedCategory = category.Trim();

                    query = query.Where(submission =>
                        submission.FeedbackCategory == selectedCategory);
                }

                if (!string.IsNullOrWhiteSpace(searchTerm))
                {
                    var keyword = searchTerm.Trim();

                    query = query.Where(submission =>
                        submission.FeedbackNumber.Contains(keyword) ||
                        submission.Subject.Contains(keyword) ||
                        submission.Description.Contains(keyword) ||
                        submission.SubmittedByName.Contains(keyword) ||
                        submission.SubmittedByUserId.Contains(keyword) ||
                        (submission.EmailAddress != null &&
                         submission.EmailAddress.Contains(keyword)));
                }

                if (fromDate.HasValue)
                {
                    var startDate = fromDate.Value.Date;

                    query = query.Where(submission =>
                        submission.SubmittedAtUtc >= startDate);
                }

                if (toDate.HasValue)
                {
                    var endDateExclusive = toDate.Value.Date.AddDays(1);

                    query = query.Where(submission =>
                        submission.SubmittedAtUtc < endDateExclusive);
                }

                var totalCount = await query.CountAsync();

                var submissions = await query
                    .OrderByDescending(submission =>
                        submission.SubmittedAtUtc)
                    .ThenByDescending(submission =>
                        submission.FeedbackSubmissionId)
                    .Skip((pageNumber - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync();

                response.Result = new
                {
                    TotalCount = totalCount,
                    PageNumber = pageNumber,
                    PageSize = pageSize,
                    TotalPages = (int)Math.Ceiling(
                        totalCount / (double)pageSize),
                    Submissions = submissions
                };

                response.Message =
                    "Feedback monitoring submissions retrieved successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error retrieving Feedback monitoring submissions.");

                response.IsSuccess = false;
                response.Message =
                    "Unable to retrieve Feedback monitoring submissions.";
                response.StatusCode = 500;
            }

            return response;
        }

        public async Task<ResponseDto> UpdateSubmissionWorkflowAsync(
    long feedbackSubmissionId,
    FeedbackSubmissionWorkflowUpdateDto request)
        {
            var response = new ResponseDto();

            try
            {
                var userId = _currentUser.UserId;

                if (string.IsNullOrWhiteSpace(userId))
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Authenticated user could not be identified.";
                    response.StatusCode = 401;
                    return response;
                }

                var isAdmin = _currentUser.IsInRole("AdminF");
                var isSubAdmin = _currentUser.IsInRole("SubAdminF");

                if (!isAdmin && !isSubAdmin)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "You are not authorized to update Feedback submissions.";
                    response.StatusCode = 403;
                    return response;
                }

                if (feedbackSubmissionId <= 0 || request == null)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Invalid Feedback submission or request.";
                    response.StatusCode = 400;
                    return response;
                }

                var hasStatusUpdate =
                    !string.IsNullOrWhiteSpace(request.NewStatus);

                var hasCategoryUpdate =
                    !string.IsNullOrWhiteSpace(request.FeedbackCategory);

                if (!hasStatusUpdate && !hasCategoryUpdate)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Provide a new status or Feedback classification.";
                    response.StatusCode = 400;
                    return response;
                }

                if (hasStatusUpdate)
                {
                    var allowedStatuses = new[]
                    {
                "Open",
                "Stashed",
                "Resolved",
                "Trash"
            };

                    if (!allowedStatuses.Contains(
                        request.NewStatus!.Trim(),
                        StringComparer.OrdinalIgnoreCase))
                    {
                        response.IsSuccess = false;
                        response.Message =
                            "Invalid Feedback status.";
                        response.StatusCode = 400;
                        return response;
                    }
                }

                if (hasCategoryUpdate)
                {
                    var allowedCategories = new[]
                    {
                "Troubleshooting",
                "FeatureUpgrade"
            };

                    if (!allowedCategories.Contains(
                        request.FeedbackCategory!.Trim(),
                        StringComparer.OrdinalIgnoreCase))
                    {
                        response.IsSuccess = false;
                        response.Message =
                            "Invalid Feedback classification. Allowed values are Troubleshooting and FeatureUpgrade.";
                        response.StatusCode = 400;
                        return response;
                    }
                }

                if (request.ActionRemarks != null &&
                    request.ActionRemarks.Trim().Length > 1000)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Action remarks cannot exceed 1000 characters.";
                    response.StatusCode = 400;
                    return response;
                }

                var submission = await _db.FeedbackSubmissions
                    .FirstOrDefaultAsync(x =>
                        x.FeedbackSubmissionId == feedbackSubmissionId &&
                        x.IsActive);

                if (submission == null)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Feedback submission not found.";
                    response.StatusCode = 404;
                    return response;
                }

                // SubAdminF can update only submissions belonging
                // to applications currently allocated to that SubAdmin.
                if (!isAdmin)
                {
                    var now = DateTime.UtcNow;

                    var hasAllocation =
                        await _db.FeedbackApplicationMonitorAllocations
                            .AnyAsync(allocation =>
                                allocation.SubAdminUserId == userId &&
                                allocation.FeedbackApplicationId ==
                                    submission.FeedbackApplicationId &&
                                allocation.IsActive &&
                                allocation.EffectiveFromUtc <= now &&
                                (!allocation.EffectiveToUtc.HasValue ||
                                 allocation.EffectiveToUtc.Value > now));

                    if (!hasAllocation)
                    {
                        response.IsSuccess = false;
                        response.Message =
                            "You are not allocated to monitor this Feedback application.";
                        response.StatusCode = 403;
                        return response;
                    }
                }

                var nowUtc = DateTime.UtcNow;

                var oldStatus = submission.CurrentStatus;
                var oldCategory = submission.FeedbackCategory;

                string? newStatus = null;
                string? newCategory = null;

                var statusChanged = false;
                var categoryChanged = false;

                if (hasStatusUpdate)
                {
                    newStatus = request.NewStatus!.Trim();

                    // Normalize the status values.
                    newStatus = new[]
                        {
                            "Open",
                            "Stashed",
                            "Resolved",
                            "Trash"
                        }.First(x =>
                            x.Equals(
                                newStatus,
                                StringComparison.OrdinalIgnoreCase));

                    if (newStatus != oldStatus)
                    {
                        var allowedTransitions =
                            oldStatus switch
                            {
                                "Open" => new[]
                                {
                                    "Stashed",
                                    "Resolved",
                                    "Trash"
                                },

                                "Stashed" => new[]
                                {
                                    "Open",
                                    "Resolved",
                                    "Trash"
                                },

                                _ => Array.Empty<string>()
                            };

                        if (!allowedTransitions.Contains(newStatus))
                        {
                            response.IsSuccess = false;
                            response.Message =
                                $"Status cannot be changed from {oldStatus} to {newStatus}.";
                            response.StatusCode = 400;
                            return response;
                        }

                        statusChanged = true;
                    }
                }

                if (hasCategoryUpdate)
                {
                    newCategory = request.FeedbackCategory!.Trim();

                    newCategory = new[]
                    {
                "Troubleshooting",
                "FeatureUpgrade"
            }.First(x =>
                x.Equals(
                    newCategory,
                    StringComparison.OrdinalIgnoreCase));

                    if (newCategory == oldCategory)
                    {
                        newCategory = null;
                    }
                    else
                    {
                        categoryChanged = true;
                    }
                }

                if (!statusChanged && !categoryChanged)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "No changes were found in the submitted workflow request.";
                    response.StatusCode = 400;
                    return response;
                }

                await using var transaction =
                    await _db.Database.BeginTransactionAsync();

                if (statusChanged)
                {
                    submission.CurrentStatus = newStatus!;

                    if (newStatus == "Resolved")
                    {
                        submission.ResolvedByUserId = userId;
                        submission.ResolvedAtUtc = nowUtc;
                    }
                    else
                    {
                        submission.ResolvedByUserId = null;
                        submission.ResolvedAtUtc = null;
                    }

                    var statusHistory = new FeedbackStatusHistory
                    {
                        FeedbackSubmissionId =
                            submission.FeedbackSubmissionId,

                        PreviousStatus = oldStatus,

                        NewStatus = newStatus!,

                        ActionRemarks =
                            string.IsNullOrWhiteSpace(request.ActionRemarks)
                                ? null
                                : request.ActionRemarks.Trim(),

                        ActionByUserId = userId,
                        ActionAtUtc = nowUtc
                    };

                    _db.FeedbackStatusHistories.Add(statusHistory);

                    var statusAudit = new FeedbackAuditLog
                    {
                        EntityName = "FeedbackSubmission",
                        EntityId =
                            submission.FeedbackSubmissionId.ToString(),

                        ActionType = "STATUS_UPDATE",

                        OldValuesJson = JsonSerializer.Serialize(new
                        {
                            CurrentStatus = oldStatus
                        }),

                        NewValuesJson = JsonSerializer.Serialize(new
                        {
                            CurrentStatus = newStatus,
                            ActionRemarks = request.ActionRemarks
                        }),

                        ActionByUserId = userId,
                        ActionAtUtc = nowUtc
                    };

                    _db.FeedbackAuditLogs.Add(statusAudit);
                }

                if (categoryChanged)
                {
                    submission.FeedbackCategory = newCategory;

                    var categoryAudit = new FeedbackAuditLog
                    {
                        EntityName = "FeedbackSubmission",
                        EntityId =
                            submission.FeedbackSubmissionId.ToString(),

                        ActionType = "CATEGORY_UPDATE",

                        OldValuesJson = JsonSerializer.Serialize(new
                        {
                            FeedbackCategory = oldCategory
                        }),

                        NewValuesJson = JsonSerializer.Serialize(new
                        {
                            FeedbackCategory = newCategory
                        }),

                        ActionByUserId = userId,
                        ActionAtUtc = nowUtc
                    };

                    _db.FeedbackAuditLogs.Add(categoryAudit);
                }

                await _db.SaveChangesAsync();

                await transaction.CommitAsync();

                response.Result = new
                {
                    submission.FeedbackSubmissionId,
                    submission.FeedbackNumber,
                    submission.CurrentStatus,
                    submission.FeedbackCategory,
                    submission.ResolvedByUserId,
                    submission.ResolvedAtUtc
                };

                response.Message =
                    "Feedback workflow updated successfully.";
            }
            catch (DbUpdateConcurrencyException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Concurrency conflict updating Feedback submission {SubmissionId}.",
                    feedbackSubmissionId);

                response.IsSuccess = false;
                response.Message =
                    "This Feedback submission was modified by another user. Refresh the submission and try again.";
                response.StatusCode = 409;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error updating Feedback workflow for submission {SubmissionId}.",
                    feedbackSubmissionId);

                response.IsSuccess = false;
                response.Message =
                    "Unable to update the Feedback workflow.";
                response.StatusCode = 500;
            }

            return response;
        }

        public async Task<ResponseDto> GetSubmissionHistoryAsync(
    long feedbackSubmissionId)
        {
            var response = new ResponseDto();

            try
            {
                var userId = _currentUser.UserId;

                if (string.IsNullOrWhiteSpace(userId))
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Authenticated user could not be identified.";
                    response.StatusCode = 401;
                    return response;
                }

                if (feedbackSubmissionId <= 0)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Invalid Feedback submission ID.";
                    response.StatusCode = 400;
                    return response;
                }

                var submission = await _db.FeedbackSubmissions
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x =>
                        x.FeedbackSubmissionId == feedbackSubmissionId &&
                        x.IsActive);

                if (submission == null)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Feedback submission not found.";
                    response.StatusCode = 404;
                    return response;
                }

                var isAdmin = _currentUser.IsInRole("AdminF");
                var isSubAdmin = _currentUser.IsInRole("SubAdminF");

                var isOwner = submission.SubmittedByUserId == userId;

                if (!isAdmin && !isSubAdmin && !isOwner)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "You are not authorized to view this Feedback history.";
                    response.StatusCode = 403;
                    return response;
                }

                // A SubAdmin viewing another user's submission
                // must have a current allocation for its application.
                if (isSubAdmin && !isAdmin && !isOwner)
                {
                    var now = DateTime.UtcNow;

                    var hasAllocation =
                        await _db.FeedbackApplicationMonitorAllocations
                            .AsNoTracking()
                            .AnyAsync(allocation =>
                                allocation.SubAdminUserId == userId &&
                                allocation.FeedbackApplicationId ==
                                    submission.FeedbackApplicationId &&
                                allocation.IsActive &&
                                allocation.EffectiveFromUtc <= now &&
                                (!allocation.EffectiveToUtc.HasValue ||
                                 allocation.EffectiveToUtc.Value > now));

                    if (!hasAllocation)
                    {
                        response.IsSuccess = false;
                        response.Message =
                            "You are not allocated to monitor this Feedback application.";
                        response.StatusCode = 403;
                        return response;
                    }
                }

                var statusHistory = await
    (from history in _db.FeedbackStatusHistories.AsNoTracking()
     join user in _db.UserProfiles.AsNoTracking()
         on history.ActionByUserId equals user.UserId
         into userGroup
     from user in userGroup.DefaultIfEmpty()
     where history.FeedbackSubmissionId == feedbackSubmissionId
     orderby history.ActionAtUtc descending,
             history.FeedbackStatusHistoryId descending
     select new FeedbackStatusHistoryItemDto
     {
         FeedbackStatusHistoryId =
             history.FeedbackStatusHistoryId,

         PreviousStatus = history.PreviousStatus,

         NewStatus = history.NewStatus,

         ActionRemarks = history.ActionRemarks,

         ActionByUserId = history.ActionByUserId,

         ActionByName = user != null
             ? user.DisplayName
             : history.ActionByUserId,

         ActionAtUtc = history.ActionAtUtc
     })
    .ToListAsync();

                var auditHistory = await
    (from audit in _db.FeedbackAuditLogs.AsNoTracking()
     join user in _db.UserProfiles.AsNoTracking()
         on audit.ActionByUserId equals user.UserId
         into userGroup
     from user in userGroup.DefaultIfEmpty()
     where audit.EntityName == "FeedbackSubmission" &&
           audit.EntityId == feedbackSubmissionId.ToString()
     orderby audit.ActionAtUtc descending,
             audit.FeedbackAuditLogId descending
     select new FeedbackAuditHistoryItemDto
     {
         FeedbackAuditLogId = audit.FeedbackAuditLogId,

         ActionType = audit.ActionType,

         OldValuesJson = audit.OldValuesJson,

         NewValuesJson = audit.NewValuesJson,

         ActionByUserId = audit.ActionByUserId,

         ActionByName = user != null
             ? user.DisplayName
             : audit.ActionByUserId,

         ActionAtUtc = audit.ActionAtUtc
     })
    .ToListAsync();

                response.Result = new FeedbackSubmissionHistoryDto
                {
                    FeedbackSubmissionId =
                        submission.FeedbackSubmissionId,

                    FeedbackNumber = submission.FeedbackNumber,

                    StatusHistory = statusHistory,

                    AuditHistory = auditHistory
                };

                response.Message =
                    "Feedback submission history retrieved successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error retrieving Feedback history for submission {SubmissionId}.",
                    feedbackSubmissionId);

                response.IsSuccess = false;
                response.Message =
                    "Unable to retrieve Feedback submission history.";
                response.StatusCode = 500;
            }

            return response;
        }

        public async Task<ResponseDto> GetSubmissionDocumentsAsync(
    long feedbackSubmissionId)
        {
            var response = new ResponseDto();

            try
            {
                var userId = _currentUser.UserId;

                if (string.IsNullOrWhiteSpace(userId))
                {
                    response.IsSuccess = false;
                    response.Message = "Authenticated user could not be identified.";
                    response.StatusCode = 401;
                    return response;
                }

                if (feedbackSubmissionId <= 0)
                {
                    response.IsSuccess = false;
                    response.Message = "Invalid Feedback submission ID.";
                    response.StatusCode = 400;
                    return response;
                }

                var submission = await _db.FeedbackSubmissions
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x =>
                        x.FeedbackSubmissionId == feedbackSubmissionId &&
                        x.IsActive);

                if (submission == null)
                {
                    response.IsSuccess = false;
                    response.Message = "Feedback submission not found.";
                    response.StatusCode = 404;
                    return response;
                }

                var isAdmin = _currentUser.IsInRole("AdminF");
                var isSubAdmin = _currentUser.IsInRole("SubAdminF");
                var isOwner = submission.SubmittedByUserId == userId;

                if (!isAdmin && !isSubAdmin && !isOwner)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "You are not authorized to view documents for this Feedback submission.";
                    response.StatusCode = 403;
                    return response;
                }

                if (isSubAdmin && !isAdmin && !isOwner)
                {
                    var now = DateTime.UtcNow;

                    var hasAllocation =
                        await _db.FeedbackApplicationMonitorAllocations
                            .AsNoTracking()
                            .AnyAsync(allocation =>
                                allocation.SubAdminUserId == userId &&
                                allocation.FeedbackApplicationId ==
                                    submission.FeedbackApplicationId &&
                                allocation.IsActive &&
                                allocation.EffectiveFromUtc <= now &&
                                (!allocation.EffectiveToUtc.HasValue ||
                                 allocation.EffectiveToUtc.Value > now));

                    if (!hasAllocation)
                    {
                        response.IsSuccess = false;
                        response.Message =
                            "You are not allocated to monitor this Feedback application.";
                        response.StatusCode = 403;
                        return response;
                    }
                }

                var authorizationHeader =
                    _httpContextAccessor.HttpContext?
                        .Request.Headers.Authorization.ToString();

                if (string.IsNullOrWhiteSpace(authorizationHeader))
                {
                    response.IsSuccess = false;
                    response.Message = "Authorization token is missing.";
                    response.StatusCode = 401;
                    return response;
                }

                var baseUrl = _configuration["UpDownloadAPI:BaseUrl"];

                if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri))
                {
                    response.IsSuccess = false;
                    response.Message =
                        "UpDownload API base URL is not configured correctly.";
                    response.StatusCode = 500;
                    return response;
                }

                using var httpClient = _httpClientFactory.CreateClient();

                httpClient.BaseAddress = new Uri(
                    baseUri.AbsoluteUri.TrimEnd('/') + "/");

                using var request = new HttpRequestMessage(
                    HttpMethod.Get,
                    $"api/updownload/GetFeedbackDocumentMetadata/{feedbackSubmissionId}");

                request.Headers.TryAddWithoutValidation(
                    "Authorization",
                    authorizationHeader);

                using var downstreamResponse =
                    await httpClient.SendAsync(request);

                var json = await downstreamResponse.Content.ReadAsStringAsync();

                ResponseDto? downstreamResult = null;

                if (!string.IsNullOrWhiteSpace(json))
                {
                    downstreamResult = JsonSerializer.Deserialize<ResponseDto>(
                        json,
                        new JsonSerializerOptions
                        {
                            PropertyNameCaseInsensitive = true
                        });
                }

                response.IsSuccess =
                    downstreamResponse.IsSuccessStatusCode &&
                    (downstreamResult?.IsSuccess ?? true);

                response.StatusCode = (int)downstreamResponse.StatusCode;

                response.Message = downstreamResult?.Message
                    ?? "Unable to retrieve Feedback document metadata.";

                response.Result = downstreamResult?.Result;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error retrieving documents for Feedback submission {SubmissionId}.",
                    feedbackSubmissionId);

                response.IsSuccess = false;
                response.Message =
                    "An error occurred while retrieving Feedback document metadata.";
                response.StatusCode = 500;
            }

            return response;
        }

        public async Task<ResponseDto> UploadSubmissionDocumentsAsync(
    long feedbackSubmissionId,
    FeedbackAttachmentUploadDto request)
        {
            var response = new ResponseDto();

            try
            {
                var userId = _currentUser.UserId;

                if (string.IsNullOrWhiteSpace(userId))
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Authenticated user could not be identified.";
                    response.StatusCode = 401;
                    return response;
                }

                if (feedbackSubmissionId <= 0)
                {
                    response.IsSuccess = false;
                    response.Message = "Invalid Feedback submission ID.";
                    response.StatusCode = 400;
                    return response;
                }

                if (request == null ||
                    request.Documents == null ||
                    request.Documents.Count == 0)
                {
                    response.IsSuccess = false;
                    response.Message = "At least one document is required.";
                    response.StatusCode = 400;
                    return response;
                }

                var submission = await _db.FeedbackSubmissions
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x =>
                        x.FeedbackSubmissionId == feedbackSubmissionId &&
                        x.IsActive);

                if (submission == null)
                {
                    response.IsSuccess = false;
                    response.Message = "Feedback submission not found.";
                    response.StatusCode = 404;
                    return response;
                }

                var isAdmin = _currentUser.IsInRole("AdminF");
                var isSubAdmin = _currentUser.IsInRole("SubAdminF");
                var isOwner = submission.SubmittedByUserId == userId;

                if (!isAdmin && !isSubAdmin && !isOwner)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "You are not authorized to upload documents for this Feedback submission.";
                    response.StatusCode = 403;
                    return response;
                }

                // SubAdminF must have an active allocation for this application,
                // unless the SubAdmin is also the submission owner.
                if (isSubAdmin && !isAdmin && !isOwner)
                {
                    var now = DateTime.UtcNow;

                    var hasAllocation =
                        await _db.FeedbackApplicationMonitorAllocations
                            .AsNoTracking()
                            .AnyAsync(allocation =>
                                allocation.SubAdminUserId == userId &&
                                allocation.FeedbackApplicationId ==
                                    submission.FeedbackApplicationId &&
                                allocation.IsActive &&
                                allocation.EffectiveFromUtc <= now &&
                                (!allocation.EffectiveToUtc.HasValue ||
                                 allocation.EffectiveToUtc.Value > now));

                    if (!hasAllocation)
                    {
                        response.IsSuccess = false;
                        response.Message =
                            "You are not allocated to monitor this Feedback application.";
                        response.StatusCode = 403;
                        return response;
                    }
                }

                var authorizationHeader =
                    _httpContextAccessor.HttpContext?
                        .Request.Headers.Authorization.ToString();

                if (string.IsNullOrWhiteSpace(authorizationHeader))
                {
                    response.IsSuccess = false;
                    response.Message = "Authorization token is missing.";
                    response.StatusCode = 401;
                    return response;
                }

                var baseUrl = _configuration["UpDownloadAPI:BaseUrl"];

                if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri))
                {
                    response.IsSuccess = false;
                    response.Message =
                        "UpDownload API base URL is not configured correctly.";
                    response.StatusCode = 500;
                    return response;
                }

                // ReferenceID is assigned by FeedbackAPI.
                // The client cannot upload a document against another submission ID.
                var uploadPayload = request.Documents.Select(document => new
                {
                    ReferenceID = feedbackSubmissionId,
                    DocumentName = document.DocumentName,
                    DocumentData = document.DocumentData,
                    DocumentType = document.DocumentType
                }).ToList();

                using var httpClient = _httpClientFactory.CreateClient();

                httpClient.BaseAddress = new Uri(
                    baseUri.AbsoluteUri.TrimEnd('/') + "/");

                using var httpRequest = new HttpRequestMessage(
                    HttpMethod.Post,
                    "api/updownload/UploadFeedbackDocs");

                httpRequest.Headers.TryAddWithoutValidation(
                    "Authorization",
                    authorizationHeader);

                httpRequest.Content = JsonContent.Create(uploadPayload);

                using var downstreamResponse =
                    await httpClient.SendAsync(httpRequest);

                var json = await downstreamResponse.Content.ReadAsStringAsync();

                ResponseDto? downstreamResult = null;

                if (!string.IsNullOrWhiteSpace(json))
                {
                    downstreamResult =
                        JsonSerializer.Deserialize<ResponseDto>(
                            json,
                            new JsonSerializerOptions
                            {
                                PropertyNameCaseInsensitive = true
                            });
                }

                response.IsSuccess =
                    downstreamResponse.IsSuccessStatusCode &&
                    (downstreamResult?.IsSuccess ?? true);

                response.StatusCode =
                    (int)downstreamResponse.StatusCode;

                response.Message = downstreamResult?.Message
                    ?? "Unable to upload Feedback documents.";

                response.Result = downstreamResult?.Result;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error uploading documents for Feedback submission {SubmissionId}.",
                    feedbackSubmissionId);

                response.IsSuccess = false;
                response.Message =
                    "An error occurred while uploading Feedback documents.";
                response.StatusCode = 500;
            }

            return response;
        }

        public async Task<ResponseDto> DownloadSubmissionDocumentAsync(
    long feedbackSubmissionId,
    Guid documentId)
        {
            var response = new ResponseDto();

            try
            {
                if (feedbackSubmissionId <= 0 || documentId == Guid.Empty)
                {
                    response.IsSuccess = false;
                    response.Message = "Invalid Feedback submission or document ID.";
                    response.StatusCode = 400;
                    return response;
                }

                // This also verifies the user's permission to access the submission.
                var metadataResponse =
                    await GetSubmissionDocumentsAsync(feedbackSubmissionId);

                if (!metadataResponse.IsSuccess)
                {
                    return metadataResponse;
                }

                if (metadataResponse.Result is not JsonElement metadataElement ||
                    metadataElement.ValueKind != JsonValueKind.Array)
                {
                    response.IsSuccess = false;
                    response.Message = "Document metadata could not be retrieved.";
                    response.StatusCode = 404;
                    return response;
                }

                // Verify that the requested document belongs to this submission.
                var documentBelongsToSubmission =
                    metadataElement.EnumerateArray().Any(document =>
                        document.ValueKind == JsonValueKind.Object &&
                        document.EnumerateObject().Any(property =>
                            string.Equals(
                                property.Name,
                                "DocumentID",
                                StringComparison.OrdinalIgnoreCase) &&
                            Guid.TryParse(
                                property.Value.GetString(),
                                out var existingDocumentId) &&
                            existingDocumentId == documentId));

                if (!documentBelongsToSubmission)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Document not found for this Feedback submission.";
                    response.StatusCode = 404;
                    return response;
                }

                var authorizationHeader =
                    _httpContextAccessor.HttpContext?
                        .Request.Headers.Authorization.ToString();

                if (string.IsNullOrWhiteSpace(authorizationHeader))
                {
                    response.IsSuccess = false;
                    response.Message = "Authorization token is missing.";
                    response.StatusCode = 401;
                    return response;
                }

                var baseUrl = _configuration["UpDownloadAPI:BaseUrl"];

                if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri))
                {
                    response.IsSuccess = false;
                    response.Message =
                        "UpDownload API base URL is not configured correctly.";
                    response.StatusCode = 500;
                    return response;
                }

                using var httpClient = _httpClientFactory.CreateClient();

                httpClient.BaseAddress = new Uri(
                    baseUri.AbsoluteUri.TrimEnd('/') + "/");

                using var request = new HttpRequestMessage(
                    HttpMethod.Get,
                    $"api/updownload/DownloadFeedbackDocument/{documentId}");

                request.Headers.TryAddWithoutValidation(
                    "Authorization",
                    authorizationHeader);

                using var downstreamResponse =
                    await httpClient.SendAsync(request);

                var json = await downstreamResponse.Content.ReadAsStringAsync();

                if (!downstreamResponse.IsSuccessStatusCode)
                {
                    response.IsSuccess = false;
                    response.StatusCode = (int)downstreamResponse.StatusCode;
                    response.Message = string.IsNullOrWhiteSpace(json)
                        ? "Unable to download Feedback document."
                        : json;

                    return response;
                }

                var downstreamResult =
                    JsonSerializer.Deserialize<ResponseDto>(
                        json,
                        new JsonSerializerOptions
                        {
                            PropertyNameCaseInsensitive = true
                        });

                response.IsSuccess = downstreamResult?.IsSuccess ?? false;
                response.StatusCode = (int)downstreamResponse.StatusCode;
                response.Message = downstreamResult?.Message
                    ?? "Feedback document downloaded successfully.";
                response.Result = downstreamResult?.Result;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error downloading document {DocumentId} for Feedback submission {SubmissionId}.",
                    documentId,
                    feedbackSubmissionId);

                response.IsSuccess = false;
                response.Message =
                    "An error occurred while downloading the Feedback document.";
                response.StatusCode = 500;
            }

            return response;
        }

        public async Task<ResponseDto> GetDashboardSummaryAsync(
    int? feedbackApplicationId)
        {
            var response = new ResponseDto();

            try
            {
                var userId = _currentUser.UserId;

                if (string.IsNullOrWhiteSpace(userId))
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Authenticated user could not be identified.";
                    response.StatusCode = 401;
                    return response;
                }

                var isAdmin = _currentUser.IsInRole("AdminF");
                var isSubAdmin = _currentUser.IsInRole("SubAdminF");

                if (!isAdmin && !isSubAdmin)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "You are not authorized to view Feedback dashboard statistics.";
                    response.StatusCode = 403;
                    return response;
                }

                if (feedbackApplicationId.HasValue &&
                    feedbackApplicationId.Value <= 0)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Invalid Feedback application ID.";
                    response.StatusCode = 400;
                    return response;
                }

                var query = _db.FeedbackSubmissions
                    .AsNoTracking()
                    .Where(submission => submission.IsActive);

                // SubAdminF can see statistics only for
                // currently allocated applications.
                if (!isAdmin)
                {
                    var now = DateTime.UtcNow;

                    var allocatedApplicationIds =
                        _db.FeedbackApplicationMonitorAllocations
                            .AsNoTracking()
                            .Where(allocation =>
                                allocation.SubAdminUserId == userId &&
                                allocation.IsActive &&
                                allocation.EffectiveFromUtc <= now &&
                                (!allocation.EffectiveToUtc.HasValue ||
                                 allocation.EffectiveToUtc.Value > now))
                            .Select(allocation =>
                                allocation.FeedbackApplicationId);

                    query = query.Where(submission =>
                        allocatedApplicationIds.Contains(
                            submission.FeedbackApplicationId));
                }

                if (feedbackApplicationId.HasValue)
                {
                    query = query.Where(submission =>
                        submission.FeedbackApplicationId ==
                        feedbackApplicationId.Value);
                }

                var summary = new FeedbackDashboardSummaryDto
                {
                    TotalCount = await query.CountAsync(),

                    OpenCount = await query.CountAsync(
                        submission => submission.CurrentStatus == "Open"),

                    StashedCount = await query.CountAsync(
                        submission => submission.CurrentStatus == "Stashed"),

                    ResolvedCount = await query.CountAsync(
                        submission => submission.CurrentStatus == "Resolved"),

                    TrashCount = await query.CountAsync(
                        submission => submission.CurrentStatus == "Trash")
                };

                response.Result = summary;
                response.Message =
                    "Feedback dashboard summary retrieved successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error retrieving Feedback dashboard summary.");

                response.IsSuccess = false;
                response.Message =
                    "Unable to retrieve Feedback dashboard summary.";
                response.StatusCode = 500;
            }

            return response;
        }

        public async Task<ResponseDto> GetApplicationStatisticsAsync()
        {
            var response = new ResponseDto();

            try
            {
                var userId = _currentUser.UserId;

                if (string.IsNullOrWhiteSpace(userId))
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Authenticated user could not be identified.";
                    response.StatusCode = 401;
                    return response;
                }

                var isAdmin = _currentUser.IsInRole("AdminF");
                var isSubAdmin = _currentUser.IsInRole("SubAdminF");

                if (!isAdmin && !isSubAdmin)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "You are not authorized to view Feedback application statistics.";
                    response.StatusCode = 403;
                    return response;
                }

                var applicationsQuery = _db.FeedbackApplications
                    .AsNoTracking()
                    .Where(application => application.IsActive);

                if (!isAdmin)
                {
                    var now = DateTime.UtcNow;

                    var allocatedApplicationIds =
                        _db.FeedbackApplicationMonitorAllocations
                            .AsNoTracking()
                            .Where(allocation =>
                                allocation.SubAdminUserId == userId &&
                                allocation.IsActive &&
                                allocation.EffectiveFromUtc <= now &&
                                (!allocation.EffectiveToUtc.HasValue ||
                                 allocation.EffectiveToUtc.Value > now))
                            .Select(allocation =>
                                allocation.FeedbackApplicationId);

                    applicationsQuery = applicationsQuery.Where(application =>
                        allocatedApplicationIds.Contains(
                            application.FeedbackApplicationId));
                }

                var applications = await applicationsQuery
                    .OrderBy(application => application.ApplicationName)
                    .Select(application => new
                    {
                        application.FeedbackApplicationId,
                        application.ApplicationCode,
                        application.ApplicationName
                    })
                    .ToListAsync();

                var applicationIds = applications
                    .Select(application => application.FeedbackApplicationId)
                    .ToList();

                var submissionCounts = await _db.FeedbackSubmissions
                    .AsNoTracking()
                    .Where(submission =>
                        submission.IsActive &&
                        applicationIds.Contains(submission.FeedbackApplicationId))
                    .GroupBy(submission => submission.FeedbackApplicationId)
                    .Select(group => new
                    {
                        FeedbackApplicationId = group.Key,
                        TotalCount = group.Count(),
                        OpenCount = group.Count(x => x.CurrentStatus == "Open"),
                        StashedCount = group.Count(x => x.CurrentStatus == "Stashed"),
                        ResolvedCount = group.Count(x => x.CurrentStatus == "Resolved"),
                        TrashCount = group.Count(x => x.CurrentStatus == "Trash")
                    })
                    .ToListAsync();

                var statisticsLookup = submissionCounts.ToDictionary(
                    item => item.FeedbackApplicationId);

                var result = applications.Select(application =>
                {
                    statisticsLookup.TryGetValue(
                        application.FeedbackApplicationId,
                        out var counts);

                    return new FeedbackApplicationStatisticsDto
                    {
                        FeedbackApplicationId =
                            application.FeedbackApplicationId,

                        ApplicationCode = application.ApplicationCode,

                        ApplicationName = application.ApplicationName,

                        TotalCount = counts?.TotalCount ?? 0,

                        OpenCount = counts?.OpenCount ?? 0,

                        StashedCount = counts?.StashedCount ?? 0,

                        ResolvedCount = counts?.ResolvedCount ?? 0,

                        TrashCount = counts?.TrashCount ?? 0
                    };
                }).ToList();

                response.Result = result;
                response.Message =
                    "Feedback application statistics retrieved successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error retrieving Feedback application statistics.");

                response.IsSuccess = false;
                response.Message =
                    "Unable to retrieve Feedback application statistics.";
                response.StatusCode = 500;
            }

            return response;
        }

        public async Task<ResponseDto> GetMonitorSubmissionByIdAsync(
    long feedbackSubmissionId)
        {
            var response = new ResponseDto();

            try
            {
                var userId = _currentUser.UserId;

                if (string.IsNullOrWhiteSpace(userId))
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Authenticated user could not be identified.";
                    response.StatusCode = 401;
                    return response;
                }

                if (feedbackSubmissionId <= 0)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Invalid Feedback submission ID.";
                    response.StatusCode = 400;
                    return response;
                }

                var isAdmin = _currentUser.IsInRole("AdminF");
                var isSubAdmin = _currentUser.IsInRole("SubAdminF");

                if (!isAdmin && !isSubAdmin)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "You are not authorized to view monitored Feedback submissions.";
                    response.StatusCode = 403;
                    return response;
                }

                var submission = await _db.FeedbackSubmissions
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x =>
                        x.FeedbackSubmissionId == feedbackSubmissionId &&
                        x.IsActive);

                if (submission == null)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Feedback submission not found.";
                    response.StatusCode = 404;
                    return response;
                }

                // SubAdminF must have a current allocation
                // for the application's submission.
                if (!isAdmin)
                {
                    var now = DateTime.UtcNow;

                    var hasAllocation =
                        await _db.FeedbackApplicationMonitorAllocations
                            .AsNoTracking()
                            .AnyAsync(allocation =>
                                allocation.SubAdminUserId == userId &&
                                allocation.FeedbackApplicationId ==
                                    submission.FeedbackApplicationId &&
                                allocation.IsActive &&
                                allocation.EffectiveFromUtc <= now &&
                                (!allocation.EffectiveToUtc.HasValue ||
                                 allocation.EffectiveToUtc.Value > now));

                    if (!hasAllocation)
                    {
                        response.IsSuccess = false;
                        response.Message =
                            "You are not allocated to monitor this Feedback application.";
                        response.StatusCode = 403;
                        return response;
                    }
                }

                var details = await
                    (from item in _db.FeedbackSubmissions.AsNoTracking()

                     join application in _db.FeedbackApplications.AsNoTracking()
                         on item.FeedbackApplicationId
                         equals application.FeedbackApplicationId

                     join module in _db.FeedbackModules.AsNoTracking()
                         on item.FeedbackModuleId
                         equals (int?)module.FeedbackModuleId into moduleGroup

                     from module in moduleGroup.DefaultIfEmpty()

                     join user in _db.UserProfiles.AsNoTracking()
                         on item.SubmittedByUserId
                         equals user.UserId

                     where item.FeedbackSubmissionId == feedbackSubmissionId
                           && item.IsActive

                     select new FeedbackMonitorSubmissionDto
                     {
                         FeedbackSubmissionId =
                             item.FeedbackSubmissionId,

                         FeedbackNumber = item.FeedbackNumber,

                         FeedbackApplicationId =
                             item.FeedbackApplicationId,

                         ApplicationName = application.ApplicationName,

                         FeedbackModuleId = item.FeedbackModuleId,

                         ModuleName = module != null
                             ? module.ModuleName
                             : null,

                         Subject = item.Subject,

                         Description = item.Description,

                         SubmittedByUserId = item.SubmittedByUserId,

                         SubmittedByName = user.DisplayName,

                         Designation = user.Designation,

                         EmailAddress = user.EmailAddress,

                         MobileNumber = user.MobileNumber,

                         SubmittedAtUtc = item.SubmittedAtUtc,

                         CurrentStatus = item.CurrentStatus,

                         FeedbackCategory = item.FeedbackCategory
                     })
                    .FirstOrDefaultAsync();

                if (details == null)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Feedback submission details could not be retrieved.";
                    response.StatusCode = 404;
                    return response;
                }

                response.Result = details;
                response.Message =
                    "Feedback submission details retrieved successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error retrieving monitored Feedback submission {SubmissionId}.",
                    feedbackSubmissionId);

                response.IsSuccess = false;
                response.Message =
                    "Unable to retrieve Feedback submission details.";
                response.StatusCode = 500;
            }

            return response;
        }
    }
}