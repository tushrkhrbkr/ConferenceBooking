using ConferenceBooking.Services.FeedbackAPI.Data;
using ConferenceBooking.Services.FeedbackAPI.Models.Dto;
using ConferenceBooking.Services.FeedbackAPI.Service.IService;
using Microsoft.EntityFrameworkCore;

namespace ConferenceBooking.Services.FeedbackAPI.Service
{
    public class FeedbackAPIService : IFeedbackAPIService
    {
        private readonly ApplicationDbContext _db;
        private readonly ILogger<FeedbackAPIService> _logger;
        private readonly ResponseDto response;

        public FeedbackAPIService(
            ApplicationDbContext db,
            ILogger<FeedbackAPIService> logger)
        {
            _db = db;
            _logger = logger;
            response = new ResponseDto();
        }

        public async Task<ResponseDto> GetActiveUsersAsync()
        {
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
                response.Message = "Unable to retrieve active users.";
                response.StatusCode = 500;

            }
            return response;
        }
    }
}