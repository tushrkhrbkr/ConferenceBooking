using System.Net.Http.Json;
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
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;

        public FeedbackMonitorAllocationService(
            ApplicationDbContext db,
            ICurrentUserService currentUser,
            ILogger<FeedbackMonitorAllocationService> logger,
            IHttpClientFactory httpClientFactory,
            IConfiguration configuration)
        {
            _db = db;
            _currentUser = currentUser;
            _logger = logger;
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
        }

        private string? CurrentUserId => _currentUser.UserId;

        private async Task<bool> UpdateAuthApiRoleAsync(
    string username,
    string roleName,
    bool assign)
        {
            var baseUrl = _configuration["AuthAPI:BaseUrl"];
            var apiKey = _configuration["InternalServiceAuth:ApiKey"];

            if (string.IsNullOrWhiteSpace(baseUrl))
                throw new InvalidOperationException(
                    "AuthAPI BaseUrl is not configured.");

            if (string.IsNullOrWhiteSpace(apiKey))
                throw new InvalidOperationException(
                    "Internal service API key is not configured.");

            if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var authApiUri) ||
                (authApiUri.Scheme != Uri.UriSchemeHttps &&
                 authApiUri.Scheme != Uri.UriSchemeHttp))
            {
                throw new InvalidOperationException(
                    "AuthAPI BaseUrl is invalid.");
            }

            var client = _httpClientFactory.CreateClient();

            client.BaseAddress = authApiUri;

            client.DefaultRequestHeaders.Remove("X-Internal-Service");
            client.DefaultRequestHeaders.Remove("X-Internal-Api-Key");

            client.DefaultRequestHeaders.Add(
                "X-Internal-Service",
                "FeedbackAPI");

            client.DefaultRequestHeaders.Add(
                "X-Internal-Api-Key",
                apiKey);

            var request = new
            {
                UserName = username,
                RoleName = roleName
            };

            var endpoint = assign
                ? "api/auth/internal/roles/assign"
                : "api/auth/internal/roles/revoke";

            var response = await client.PostAsJsonAsync(
                endpoint,
                request);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent =
                    await response.Content.ReadAsStringAsync();

                _logger.LogError(
                    "AuthAPI role operation failed. Operation: {Operation}, " +
                    "Username: {Username}, Role: {Role}, Status: {Status}, Response: {Response}",
                    assign ? "Assign" : "Revoke",
                    username,
                    roleName,
                    response.StatusCode,
                    errorContent);

                return false;
            }

            return true;
        }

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

                if (request == null ||
                    string.IsNullOrWhiteSpace(request.SubAdminUserId))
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

                // Validate the selected user and retrieve the Identity username.
                var userProfile = await _db.UserProfiles
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x =>
                        x.UserId == subAdminUserId &&
                        x.IsActive);

                if (userProfile == null ||
                    string.IsNullOrWhiteSpace(userProfile.Username))
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Active SubAdmin user profile not found.";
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
                    response.IsSuccess = false;
                    response.Message =
                        "An active or overlapping allocation already exists for this SubAdmin.";
                    response.StatusCode = 409;
                    return response;
                }

                // Count allocations across ALL Feedback applications.
                // Future-dated allocations are included because IsActive is true.
                var existingActiveAllocationCount =
                    await _db.FeedbackApplicationMonitorAllocations
                        .CountAsync(x =>
                            x.SubAdminUserId == subAdminUserId &&
                            x.IsActive);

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

                // FIRST ALLOCATION:
                // Assign SubAdminF only when this is the user's first
                // active allocation anywhere in the Feedback module.
                if (existingActiveAllocationCount == 0)
                {
                    bool roleAssigned;

                    try
                    {
                        roleAssigned = await UpdateAuthApiRoleAsync(
                            userProfile.Username,
                            "SubAdminF",
                            true);
                    }
                    catch
                    {
                        // Compensate for a failed role assignment.
                        _db.FeedbackApplicationMonitorAllocations.Remove(
                            allocation);

                        await _db.SaveChangesAsync();

                        throw;
                    }

                    if (!roleAssigned)
                    {
                        _db.FeedbackApplicationMonitorAllocations.Remove(
                            allocation);

                        await _db.SaveChangesAsync();

                        response.IsSuccess = false;
                        response.Message =
                            "Allocation could not be completed because SubAdminF role assignment failed.";
                        response.StatusCode = 500;
                        return response;
                    }
                }

                // ADDITIONAL ALLOCATION:
                // No AuthAPI call is required. The user already has SubAdminF.

                response.Result = new FeedbackMonitorAllocationDto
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

                response.Message =
                    existingActiveAllocationCount == 0
                        ? "First monitoring allocation created and SubAdminF role assigned successfully."
                        : "Additional monitoring allocation created successfully.";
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

                var subAdminUserId = allocation.SubAdminUserId;

                // Preserve the original value in case role revocation fails.
                var originalEffectiveToUtc = allocation.EffectiveToUtc;

                var now = DateTime.UtcNow;

                allocation.IsActive = false;

                allocation.EffectiveToUtc =
                    now < allocation.EffectiveFromUtc
                        ? allocation.EffectiveFromUtc
                        : now;

                await _db.SaveChangesAsync();

                // Count remaining active allocations across ALL applications.
                var remainingActiveAllocationCount =
                    await _db.FeedbackApplicationMonitorAllocations
                        .CountAsync(x =>
                            x.SubAdminUserId == subAdminUserId &&
                            x.IsActive);

                // ONE ALLOCATION ENDS, OTHERS REMAIN:
                // Keep SubAdminF. Do not call AuthAPI.
                if (remainingActiveAllocationCount > 0)
                {
                    response.Result = new
                    {
                        AllocationEnded = true,
                        RemainingActiveAllocations =
                            remainingActiveAllocationCount,
                        SubAdminRoleRevoked = false
                    };

                    response.Message =
                        "Monitoring allocation ended successfully. SubAdminF role retained because other active allocations exist.";

                    return response;
                }

                // LAST ACTIVE ALLOCATION:
                // Revoke SubAdminF.
                var userProfile = await _db.UserProfiles
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x =>
                        x.UserId == subAdminUserId);

                if (userProfile == null ||
                    string.IsNullOrWhiteSpace(userProfile.Username))
                {
                    // Restore allocation if the user cannot be identified.
                    allocation.IsActive = true;
                    allocation.EffectiveToUtc = originalEffectiveToUtc;

                    await _db.SaveChangesAsync();

                    response.IsSuccess = false;
                    response.Message =
                        "Allocation was restored because the SubAdmin user profile could not be found.";
                    response.StatusCode = 500;
                    return response;
                }

                bool roleRevoked;

                try
                {
                    roleRevoked = await UpdateAuthApiRoleAsync(
                        userProfile.Username,
                        "SubAdminF",
                        false);
                }
                catch
                {
                    // Restore the allocation if AuthAPI fails.
                    allocation.IsActive = true;
                    allocation.EffectiveToUtc = originalEffectiveToUtc;

                    await _db.SaveChangesAsync();

                    throw;
                }

                if (!roleRevoked)
                {
                    // Keep the allocation active if role revocation failed.
                    allocation.IsActive = true;
                    allocation.EffectiveToUtc = originalEffectiveToUtc;

                    await _db.SaveChangesAsync();

                    response.IsSuccess = false;
                    response.Message =
                        "Allocation was restored because SubAdminF role revocation failed.";
                    response.StatusCode = 500;
                    return response;
                }

                response.Result = new
                {
                    AllocationEnded = true,
                    RemainingActiveAllocations = 0,
                    SubAdminRoleRevoked = true
                };

                response.Message =
                    "Last active monitoring allocation ended successfully. SubAdminF role revoked.";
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

        public async Task<ResponseDto> UpdateAllocationAsync(
    long applicationMonitorAllocationId,
    FeedbackMonitorAllocationUpdateDto request)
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

                if (request == null)
                {
                    response.IsSuccess = false;
                    response.Message = "Invalid allocation update request.";
                    response.StatusCode = 400;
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
                        "An inactive allocation cannot be updated.";
                    response.StatusCode = 400;
                    return response;
                }

                var now = DateTime.UtcNow;

                if (request.EffectiveToUtc.HasValue)
                {
                    var effectiveToUtc = request.EffectiveToUtc.Value;

                    if (effectiveToUtc <= allocation.EffectiveFromUtc)
                    {
                        response.IsSuccess = false;
                        response.Message =
                            "Effective To must be later than Effective From.";
                        response.StatusCode = 400;
                        return response;
                    }

                    if (effectiveToUtc <= now)
                    {
                        response.IsSuccess = false;
                        response.Message =
                            "Past end dates are not allowed. Use End Allocation to terminate an allocation.";
                        response.StatusCode = 400;
                        return response;
                    }
                }

                // Check for overlapping allocations belonging to the
                // same Sub-admin within the same application.
                var overlappingAllocation =
                    await _db.FeedbackApplicationMonitorAllocations
                        .AnyAsync(x =>
                            x.ApplicationMonitorAllocationId !=
                                applicationMonitorAllocationId &&
                            x.FeedbackApplicationId ==
                                allocation.FeedbackApplicationId &&
                            x.SubAdminUserId == allocation.SubAdminUserId &&
                            x.IsActive &&
                            (!x.EffectiveToUtc.HasValue ||
                             x.EffectiveToUtc.Value > allocation.EffectiveFromUtc) &&
                            (!request.EffectiveToUtc.HasValue ||
                             x.EffectiveFromUtc < request.EffectiveToUtc.Value));

                if (overlappingAllocation)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "The updated allocation period overlaps another active allocation for this Sub-admin.";
                    response.StatusCode = 409;
                    return response;
                }

                allocation.EffectiveToUtc = request.EffectiveToUtc;

                await _db.SaveChangesAsync();

                response.Result = new FeedbackMonitorAllocationDto
                {
                    ApplicationMonitorAllocationId =
                        allocation.ApplicationMonitorAllocationId,

                    FeedbackApplicationId =
                        allocation.FeedbackApplicationId,

                    ApplicationName = await _db.FeedbackApplications
                        .Where(x =>
                            x.FeedbackApplicationId ==
                            allocation.FeedbackApplicationId)
                        .Select(x => x.ApplicationName)
                        .FirstAsync(),

                    SubAdminUserId = allocation.SubAdminUserId,

                    EffectiveFromUtc = allocation.EffectiveFromUtc,

                    EffectiveToUtc = allocation.EffectiveToUtc,

                    IsActive = allocation.IsActive,

                    CreatedAtUtc = allocation.CreatedAtUtc
                };

                response.Message =
                    "Monitoring allocation updated successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error updating Feedback monitor allocation {AllocationId}.",
                    applicationMonitorAllocationId);

                response.IsSuccess = false;
                response.Message =
                    "An error occurred while updating the monitor allocation.";
                response.StatusCode = 500;
            }

            return response;
        }

        public async Task<ResponseDto> ExpireDueAllocationsAsync()
        {
            var response = new ResponseDto();

            try
            {
                var now = DateTime.UtcNow;

                // Find users whose active allocations have all expired.
                var dueUserIds = await _db.FeedbackApplicationMonitorAllocations
                    .Where(x =>
                        x.IsActive &&
                        x.EffectiveToUtc.HasValue &&
                        x.EffectiveToUtc.Value <= now)
                    .Select(x => x.SubAdminUserId)
                    .Distinct()
                    .ToListAsync();

                int expiredCount = 0;
                int failedCount = 0;

                foreach (var userId in dueUserIds)
                {
                    var dueAllocations = await _db
                        .FeedbackApplicationMonitorAllocations
                        .Where(x =>
                            x.SubAdminUserId == userId &&
                            x.IsActive &&
                            x.EffectiveToUtc.HasValue &&
                            x.EffectiveToUtc.Value <= now)
                        .ToListAsync();

                    if (!dueAllocations.Any())
                        continue;

                    var remainingAllocations = await _db
                        .FeedbackApplicationMonitorAllocations
                        .AnyAsync(x =>
                            x.SubAdminUserId == userId &&
                            x.IsActive &&
                            (!x.EffectiveToUtc.HasValue ||
                             x.EffectiveToUtc.Value > now));

                    // If another valid allocation exists, retain SubAdminF.
                    if (remainingAllocations)
                    {
                        foreach (var allocation in dueAllocations)
                            allocation.IsActive = false;

                        await _db.SaveChangesAsync();

                        expiredCount += dueAllocations.Count;
                        continue;
                    }

                    // Last allocation: deactivate records first.
                    // If AuthAPI role revocation fails, restore the records
                    // so the worker can retry during its next execution.
                    var userProfile = await _db.UserProfiles
                        .AsNoTracking()
                        .FirstOrDefaultAsync(x => x.UserId == userId);

                    if (userProfile == null ||
                        string.IsNullOrWhiteSpace(userProfile.Username))
                    {
                        failedCount++;

                        _logger.LogError(
                            "Could not expire allocations for user {UserId}: user profile not found.",
                            userId);

                        continue;
                    }

                    // Save the expired allocation records first.
                    foreach (var allocation in dueAllocations)
                        allocation.IsActive = false;

                    await _db.SaveChangesAsync();

                    bool roleRevoked;

                    try
                    {
                        roleRevoked = await UpdateAuthApiRoleAsync(
                            userProfile.Username,
                            "SubAdminF",
                            false);
                    }
                    catch (Exception ex)
                    {
                        // Restore records so the next worker execution can retry.
                        foreach (var allocation in dueAllocations)
                            allocation.IsActive = true;

                        await _db.SaveChangesAsync();

                        failedCount++;

                        _logger.LogError(
                            ex,
                            "Role revocation failed for expired SubAdmin {UserId}.",
                            userId);

                        continue;
                    }

                    if (!roleRevoked)
                    {
                        foreach (var allocation in dueAllocations)
                            allocation.IsActive = true;

                        await _db.SaveChangesAsync();

                        failedCount++;
                        continue;
                    }

                    expiredCount += dueAllocations.Count;
                }

                response.Result = new
                {
                    ExpiredAllocations = expiredCount,
                    FailedUsers = failedCount
                };

                response.Message =
                    "Allocation expiry processing completed.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Error processing expired Feedback monitor allocations.");

                response.IsSuccess = false;
                response.Message =
                    "An error occurred while processing expired allocations.";
                response.StatusCode = 500;
            }

            return response;
        }
    }
}