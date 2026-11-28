using ConferenceBooking.Services.FeedbackAPI.Data;
using ConferenceBooking.Services.FeedbackAPI.Models.Dto;
using ConferenceBooking.Services.FeedbackAPI.Service.IService;
using Microsoft.EntityFrameworkCore;

namespace ConferenceBooking.Services.FeedbackAPI.Service
{
    public class FeedbackAPIService:IFeedbackAPIService
    {

        private readonly ApplicationDbContext _db;

        public FeedbackAPIService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<FeedbackServiceResult<List<UserProfileDto>>>
            GetActiveUsersAsync()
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

            return FeedbackServiceResult<List<UserProfileDto>>
                .Success(users);
        }
    }
}