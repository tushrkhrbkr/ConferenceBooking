using System.Text.Json;
using ConferenceBooking.Services.FeedbackAPI.Data;
using ConferenceBooking.Services.FeedbackAPI.Models;
using ConferenceBooking.Services.FeedbackAPI.Models.Dto;
using ConferenceBooking.Services.FeedbackAPI.Service.IService;
using Microsoft.EntityFrameworkCore;

namespace ConferenceBooking.Services.FeedbackAPI.Service
{
    public class FeedbackAPIService : IFeedbackAPIService
    {
        private readonly ApplicationDbContext _db;
        private readonly ILogger<FeedbackAPIService> _logger;
        private readonly ICurrentUserService _currentUser;

        public FeedbackAPIService(
            ApplicationDbContext db,
            ILogger<FeedbackAPIService> logger,
            ICurrentUserService currentUser)
        {
            _db = db;
            _logger = logger;
            _currentUser = currentUser;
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

                if (subject.Length > 250)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Subject cannot exceed 250 characters.";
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

                         SubmittedAtUtc = submission.SubmittedAtUtc,

                         CurrentStatus = submission.CurrentStatus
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

                         SubmittedAtUtc = item.SubmittedAtUtc,

                         CurrentStatus = item.CurrentStatus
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

                        CurrentStatus = submission.CurrentStatus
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
    }
}