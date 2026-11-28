using ConferenceBooking.Services.FeedbackAPI.Data;
using ConferenceBooking.Services.FeedbackAPI.Models;
using ConferenceBooking.Services.FeedbackAPI.Models.Dto;
using ConferenceBooking.Services.FeedbackAPI.Service.IService;
using Microsoft.EntityFrameworkCore;

namespace ConferenceBooking.Services.FeedbackAPI.Service
{
    public class FeedbackMonitorAllocationService
        : IFeedbackMonitorAllocationService
    {
        private readonly ApplicationDbContext _db;
        private readonly ICurrentUserService _currentUser;
        private readonly ILogger<FeedbackMonitorAllocationService> _logger;

        public FeedbackMonitorAllocationService(
            ApplicationDbContext db,
            ICurrentUserService currentUser,
            ILogger<FeedbackMonitorAllocationService> logger)
        {
            _db = db;
            _currentUser = currentUser;
            _logger = logger;
        }

        private string? CurrentUserId => _currentUser.UserId;

        // GET ALLOCATIONS

        public async Task<ResponseDto> GetAllocationsAsync(
            int feedbackApplicationId,
            bool includeInactive = false)
        {
            var response = new ResponseDto();

            try
            {
                var applicationExists = await _db.FeedbackApplications
                    .AnyAsync(x =>
                        x.FeedbackApplicationId == feedbackApplicationId);

                if (!applicationExists)
                {
                    response.IsSuccess = false;
                    response.Message = "Feedback application not found.";
                    response.StatusCode = 404;
                    return response;
                }

                var query =
                    from allocation in _db.FeedbackApplicationMonitorAllocations
                        .AsNoTracking()
                    join application in _db.FeedbackApplications.AsNoTracking()
                        on allocation.FeedbackApplicationId
                        equals application.FeedbackApplicationId
                    where allocation.FeedbackApplicationId == feedbackApplicationId
                    select new { allocation, application };

                if (!includeInactive)
                {
                    query = query.Where(x => x.allocation.IsActive);
                }

                var allocations = await query
                    .OrderBy(x => x.allocation.EffectiveFromUtc)
                    .Select(x => new FeedbackMonitorAllocationDto
                    {
                        ApplicationMonitorAllocationId =
                            x.allocation.ApplicationMonitorAllocationId,

                        FeedbackApplicationId =
                            x.allocation.FeedbackApplicationId,

                        ApplicationName = x.application.ApplicationName,

                        SubAdminUserId = x.allocation.SubAdminUserId,

                        EffectiveFromUtc = x.allocation.EffectiveFromUtc,

                        EffectiveToUtc = x.allocation.EffectiveToUtc,

                        IsActive = x.allocation.IsActive,

                        CreatedAtUtc = x.allocation.CreatedAtUtc
                    })
                    .ToListAsync();

                response.Result = allocations;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error retrieving Feedback monitor allocations for application {ApplicationId}.",
                    feedbackApplicationId);

                response.IsSuccess = false;
                response.Message = "An error occurred while retrieving monitor allocations.";
                response.StatusCode = 500;
            }

            return response;
        }

        // CREATE ALLOCATION

        public async Task<ResponseDto> CreateAllocationAsync(
            int feedbackApplicationId,
            FeedbackMonitorAllocationCreateDto request)
        {
            var response = new ResponseDto();

            try
            {
                if (string.IsNullOrWhiteSpace(CurrentUserId))
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Authenticated user could not be identified.";
                    response.StatusCode = 401;
                    return response;
                }

                if (string.IsNullOrWhiteSpace(request.SubAdminUserId))
                {
                    response.IsSuccess = false;
                    response.Message = "SubAdmin user ID is required.";
                    response.StatusCode = 400;
                    return response;
                }

                var subAdminUserId = request.SubAdminUserId.Trim();

                if (subAdminUserId.Length > 450)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "SubAdmin user ID exceeds the permitted length.";
                    response.StatusCode = 400;
                    return response;
                }

                var application = await _db.FeedbackApplications
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x =>
                        x.FeedbackApplicationId == feedbackApplicationId &&
                        x.IsActive);

                if (application == null)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Active feedback application not found.";
                    response.StatusCode = 404;
                    return response;
                }

                var effectiveFromUtc =
                    request.EffectiveFromUtc ?? DateTime.UtcNow;

                var effectiveToUtc = request.EffectiveToUtc;

                if (effectiveToUtc.HasValue &&
                    effectiveToUtc.Value <= effectiveFromUtc)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Effective To must be later than Effective From.";
                    response.StatusCode = 400;
                    return response;
                }

                // Prevent overlapping allocations for the same
                // application and SubAdmin user.

                var overlappingAllocation =
                    await _db.FeedbackApplicationMonitorAllocations
                        .AnyAsync(x =>
                            x.FeedbackApplicationId == feedbackApplicationId &&
                            x.SubAdminUserId == subAdminUserId &&
                            x.IsActive &&
                            (!x.EffectiveToUtc.HasValue ||
                             x.EffectiveToUtc.Value > effectiveFromUtc) &&
                            (!effectiveToUtc.HasValue ||
                             x.EffectiveFromUtc < effectiveToUtc.Value));

                if (overlappingAllocation)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "An active or overlapping allocation already exists for this SubAdmin.";
                    response.StatusCode = 409;
                    return response;
                }

                var allocation = new FeedbackApplicationMonitorAllocation
                {
                    FeedbackApplicationId = feedbackApplicationId,
                    SubAdminUserId = subAdminUserId,
                    EffectiveFromUtc = effectiveFromUtc,
                    EffectiveToUtc = effectiveToUtc,
                    IsActive = true,
                    CreatedByUserId = CurrentUserId,
                    CreatedAtUtc = DateTime.UtcNow
                };

                _db.FeedbackApplicationMonitorAllocations.Add(allocation);

                await _db.SaveChangesAsync();

                var result = new FeedbackMonitorAllocationDto
                {
                    ApplicationMonitorAllocationId =
                        allocation.ApplicationMonitorAllocationId,

                    FeedbackApplicationId =
                        allocation.FeedbackApplicationId,

                    ApplicationName = application.ApplicationName,

                    SubAdminUserId = allocation.SubAdminUserId,

                    EffectiveFromUtc = allocation.EffectiveFromUtc,

                    EffectiveToUtc = allocation.EffectiveToUtc,

                    IsActive = allocation.IsActive,

                    CreatedAtUtc = allocation.CreatedAtUtc
                };

                response.Result = result;
                response.Message =
                    "SubAdmin monitoring allocation created successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error creating Feedback monitor allocation for application {ApplicationId}.",
                    feedbackApplicationId);

                response.IsSuccess = false;
                response.Message =
                    "An error occurred while creating the monitor allocation.";
                response.StatusCode = 500;
            }

            return response;
        }

        // END ALLOCATION

        public async Task<ResponseDto> EndAllocationAsync(
            long applicationMonitorAllocationId)
        {
            var response = new ResponseDto();

            try
            {
                if (string.IsNullOrWhiteSpace(CurrentUserId))
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Authenticated user could not be identified.";
                    response.StatusCode = 401;
                    return response;
                }

                var allocation =
                    await _db.FeedbackApplicationMonitorAllocations
                        .FirstOrDefaultAsync(x =>
                            x.ApplicationMonitorAllocationId ==
                            applicationMonitorAllocationId);

                if (allocation == null)
                {
                    response.IsSuccess = false;
                    response.Message = "Monitoring allocation not found.";
                    response.StatusCode = 404;
                    return response;
                }

                if (!allocation.IsActive)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Monitoring allocation is already inactive.";
                    response.StatusCode = 400;
                    return response;
                }

                var now = DateTime.UtcNow;

                allocation.IsActive = false;

                // Avoid an end date earlier than the start date
                // when cancelling a future-dated allocation.

                allocation.EffectiveToUtc =
                    now < allocation.EffectiveFromUtc
                        ? allocation.EffectiveFromUtc
                        : now;

                await _db.SaveChangesAsync();

                response.Result = true;
                response.Message =
                    "SubAdmin monitoring allocation ended successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error ending Feedback monitor allocation {AllocationId}.",
                    applicationMonitorAllocationId);

                response.IsSuccess = false;
                response.Message =
                    "An error occurred while ending the monitor allocation.";
                response.StatusCode = 500;
            }

            return response;
        }
    }
}