using ConferenceBooking.Services.FeedbackAPI.Data;
using ConferenceBooking.Services.FeedbackAPI.Models;
using ConferenceBooking.Services.FeedbackAPI.Models.Dto;
using ConferenceBooking.Services.FeedbackAPI.Services.IService;
using Microsoft.EntityFrameworkCore;

namespace ConferenceBooking.Services.FeedbackAPI.Services
{
    public class FeedbackMonitorAllocationService
        : IFeedbackMonitorAllocationService
    {
        private readonly ApplicationDbContext _db;
        private readonly ICurrentUserService _currentUser;

        public FeedbackMonitorAllocationService(
            ApplicationDbContext db,
            ICurrentUserService currentUser)
        {
            _db = db;
            _currentUser = currentUser;
        }

        private string? CurrentUserId => _currentUser.UserId;

        public async Task<FeedbackServiceResult<List<FeedbackMonitorAllocationDto>>>
            GetAllocationsAsync(
                int feedbackApplicationId,
                bool includeInactive = false)
        {
            var applicationExists = await _db.FeedbackApplications
                .AnyAsync(x =>
                    x.FeedbackApplicationId == feedbackApplicationId);

            if (!applicationExists)
            {
                return FeedbackServiceResult<List<FeedbackMonitorAllocationDto>>
                    .Failure("Feedback application not found.");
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

            return FeedbackServiceResult<List<FeedbackMonitorAllocationDto>>
                .Success(allocations);
        }

        public async Task<FeedbackServiceResult<FeedbackMonitorAllocationDto>>
            CreateAllocationAsync(
                int feedbackApplicationId,
                FeedbackMonitorAllocationCreateDto request)
        {
            if (string.IsNullOrWhiteSpace(CurrentUserId))
            {
                return FeedbackServiceResult<FeedbackMonitorAllocationDto>
                    .Failure("Authenticated user could not be identified.");
            }

            if (string.IsNullOrWhiteSpace(request.SubAdminUserId))
            {
                return FeedbackServiceResult<FeedbackMonitorAllocationDto>
                    .Failure("SubAdmin user ID is required.");
            }

            var subAdminUserId = request.SubAdminUserId.Trim();

            if (subAdminUserId.Length > 450)
            {
                return FeedbackServiceResult<FeedbackMonitorAllocationDto>
                    .Failure("SubAdmin user ID exceeds the permitted length.");
            }

            var application = await _db.FeedbackApplications
                .AsNoTracking()
                .FirstOrDefaultAsync(x =>
                    x.FeedbackApplicationId == feedbackApplicationId &&
                    x.IsActive);

            if (application == null)
            {
                return FeedbackServiceResult<FeedbackMonitorAllocationDto>
                    .Failure("Active feedback application not found.");
            }

            var effectiveFromUtc =
                request.EffectiveFromUtc ?? DateTime.UtcNow;

            var effectiveToUtc = request.EffectiveToUtc;

            if (effectiveToUtc.HasValue &&
                effectiveToUtc.Value <= effectiveFromUtc)
            {
                return FeedbackServiceResult<FeedbackMonitorAllocationDto>
                    .Failure(
                        "Effective To must be later than Effective From.");
            }

            // Prevent overlapping allocations for the same application
            // and SubAdmin user.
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
                return FeedbackServiceResult<FeedbackMonitorAllocationDto>
                    .Failure(
                        "An active or overlapping allocation already exists for this SubAdmin.");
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

            return FeedbackServiceResult<FeedbackMonitorAllocationDto>
                .Success(
                    result,
                    "SubAdmin monitoring allocation created successfully.");
        }

        public async Task<FeedbackServiceResult<bool>>
            EndAllocationAsync(long applicationMonitorAllocationId)
        {
            if (string.IsNullOrWhiteSpace(CurrentUserId))
            {
                return FeedbackServiceResult<bool>
                    .Failure("Authenticated user could not be identified.");
            }

            var allocation =
                await _db.FeedbackApplicationMonitorAllocations
                    .FirstOrDefaultAsync(x =>
                        x.ApplicationMonitorAllocationId ==
                        applicationMonitorAllocationId);

            if (allocation == null)
            {
                return FeedbackServiceResult<bool>
                    .Failure("Monitoring allocation not found.");
            }

            if (!allocation.IsActive)
            {
                return FeedbackServiceResult<bool>
                    .Failure("Monitoring allocation is already inactive.");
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

            return FeedbackServiceResult<bool>.Success(
                true,
                "SubAdmin monitoring allocation ended successfully.");
        }
    }
}