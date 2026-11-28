
using ConferenceBooking.Services.FeedbackAPI.Data;
using ConferenceBooking.Services.FeedbackAPI.Models;
using ConferenceBooking.Services.FeedbackAPI.Models.Dto;
using ConferenceBooking.Services.FeedbackAPI.Services.IService;
using Microsoft.EntityFrameworkCore;

namespace ConferenceBooking.Services.FeedbackAPI.Services
{
    public class FeedbackConfigurationService
        : IFeedbackConfigurationService
    {
        private readonly ApplicationDbContext _db;
        private readonly ICurrentUserService _currentUser;

        public FeedbackConfigurationService(
            ApplicationDbContext db,
            ICurrentUserService currentUser)
        {
            _db = db;
            _currentUser = currentUser;
        }

        private string? CurrentUserId => _currentUser.UserId;

        // APPLICATIONS

        public async Task<FeedbackServiceResult<List<FeedbackApplicationDto>>>
            GetApplicationsAsync(bool includeInactive = false)
        {
            var query = _db.FeedbackApplications.AsNoTracking();

            if (!includeInactive)
                query = query.Where(x => x.IsActive);

            var applications = await query
                .OrderBy(x => x.ApplicationName)
                .Select(x => new FeedbackApplicationDto
                {
                    FeedbackApplicationId = x.FeedbackApplicationId,
                    ApplicationCode = x.ApplicationCode,
                    ApplicationName = x.ApplicationName,
                    Description = x.Description,
                    IsActive = x.IsActive,
                    CreatedAtUtc = x.CreatedAtUtc,
                    UpdatedAtUtc = x.UpdatedAtUtc
                })
                .ToListAsync();

            return FeedbackServiceResult<List<FeedbackApplicationDto>>
                .Success(applications);
        }

        public async Task<FeedbackServiceResult<FeedbackApplicationDto>>
            GetApplicationAsync(int feedbackApplicationId)
        {
            var application = await _db.FeedbackApplications
                .AsNoTracking()
                .Where(x => x.FeedbackApplicationId == feedbackApplicationId)
                .Select(x => new FeedbackApplicationDto
                {
                    FeedbackApplicationId = x.FeedbackApplicationId,
                    ApplicationCode = x.ApplicationCode,
                    ApplicationName = x.ApplicationName,
                    Description = x.Description,
                    IsActive = x.IsActive,
                    CreatedAtUtc = x.CreatedAtUtc,
                    UpdatedAtUtc = x.UpdatedAtUtc
                })
                .FirstOrDefaultAsync();

            if (application == null)
                return FeedbackServiceResult<FeedbackApplicationDto>
                    .Failure("Feedback application not found.");

            return FeedbackServiceResult<FeedbackApplicationDto>
                .Success(application);
        }

        public async Task<FeedbackServiceResult<FeedbackApplicationDto>>
            CreateApplicationAsync(FeedbackApplicationUpsertDto request)
        {
            if (string.IsNullOrWhiteSpace(CurrentUserId))
                return FeedbackServiceResult<FeedbackApplicationDto>
                    .Failure("Authenticated user could not be identified.");

            if (string.IsNullOrWhiteSpace(request.ApplicationCode) ||
                string.IsNullOrWhiteSpace(request.ApplicationName))
                return FeedbackServiceResult<FeedbackApplicationDto>
                    .Failure("Application code and name are required.");

            var code = request.ApplicationCode.Trim();
            var name = request.ApplicationName.Trim();

            if (code.Length > 30 || name.Length > 150)
                return FeedbackServiceResult<FeedbackApplicationDto>
                    .Failure("Application code or name exceeds the permitted length.");

            if (request.Description?.Length > 1000)
                return FeedbackServiceResult<FeedbackApplicationDto>
                    .Failure("Description cannot exceed 1000 characters.");

            var duplicate = await _db.FeedbackApplications
                .AnyAsync(x => x.ApplicationCode == code);

            if (duplicate)
                return FeedbackServiceResult<FeedbackApplicationDto>
                    .Failure("An application with this code already exists.");

            var application = new FeedbackApplication
            {
                ApplicationCode = code,
                ApplicationName = name,
                Description = request.Description?.Trim(),
                IsActive = true,
                CreatedByUserId = CurrentUserId,
                CreatedAtUtc = DateTime.UtcNow
            };

            _db.FeedbackApplications.Add(application);
            await _db.SaveChangesAsync();

            return FeedbackServiceResult<FeedbackApplicationDto>
                .Success(MapApplication(application),
                    "Feedback application created successfully.");
        }

        public async Task<FeedbackServiceResult<FeedbackApplicationDto>>
            UpdateApplicationAsync(
                int feedbackApplicationId,
                FeedbackApplicationUpsertDto request)
        {
            if (string.IsNullOrWhiteSpace(CurrentUserId))
                return FeedbackServiceResult<FeedbackApplicationDto>
                    .Failure("Authenticated user could not be identified.");

            if (string.IsNullOrWhiteSpace(request.ApplicationCode) ||
                string.IsNullOrWhiteSpace(request.ApplicationName))
                return FeedbackServiceResult<FeedbackApplicationDto>
                    .Failure("Application code and name are required.");

            var code = request.ApplicationCode.Trim();
            var name = request.ApplicationName.Trim();

            if (code.Length > 30 || name.Length > 150)
                return FeedbackServiceResult<FeedbackApplicationDto>
                    .Failure("Application code or name exceeds the permitted length.");

            if (request.Description?.Length > 1000)
                return FeedbackServiceResult<FeedbackApplicationDto>
                    .Failure("Description cannot exceed 1000 characters.");

            var application = await _db.FeedbackApplications
                .FirstOrDefaultAsync(x =>
                    x.FeedbackApplicationId == feedbackApplicationId);

            if (application == null)
                return FeedbackServiceResult<FeedbackApplicationDto>
                    .Failure("Feedback application not found.");

            var duplicate = await _db.FeedbackApplications
                .AnyAsync(x =>
                    x.FeedbackApplicationId != feedbackApplicationId &&
                    x.ApplicationCode == code);

            if (duplicate)
                return FeedbackServiceResult<FeedbackApplicationDto>
                    .Failure("Another application already uses this code.");

            application.ApplicationCode = code;
            application.ApplicationName = name;
            application.Description = request.Description?.Trim();
            application.UpdatedByUserId = CurrentUserId;
            application.UpdatedAtUtc = DateTime.UtcNow;

            await _db.SaveChangesAsync();

            return FeedbackServiceResult<FeedbackApplicationDto>
                .Success(MapApplication(application),
                    "Feedback application updated successfully.");
        }

        public async Task<FeedbackServiceResult<bool>>
            SetApplicationStatusAsync(
                int feedbackApplicationId,
                bool isActive)
        {
            if (string.IsNullOrWhiteSpace(CurrentUserId))
                return FeedbackServiceResult<bool>
                    .Failure("Authenticated user could not be identified.");

            var application = await _db.FeedbackApplications
                .FirstOrDefaultAsync(x =>
                    x.FeedbackApplicationId == feedbackApplicationId);

            if (application == null)
                return FeedbackServiceResult<bool>
                    .Failure("Feedback application not found.");

            application.IsActive = isActive;
            application.UpdatedByUserId = CurrentUserId;
            application.UpdatedAtUtc = DateTime.UtcNow;

            await _db.SaveChangesAsync();

            return FeedbackServiceResult<bool>.Success(
                true,
                isActive
                    ? "Feedback application activated."
                    : "Feedback application deactivated.");
        }

        // MODULES

        public async Task<FeedbackServiceResult<List<FeedbackModuleDto>>>
            GetModulesAsync(
                int feedbackApplicationId,
                bool includeInactive = false)
        {
            var applicationExists = await _db.FeedbackApplications
                .AnyAsync(x =>
                    x.FeedbackApplicationId == feedbackApplicationId);

            if (!applicationExists)
                return FeedbackServiceResult<List<FeedbackModuleDto>>
                    .Failure("Feedback application not found.");

            var query = _db.FeedbackModules
                .AsNoTracking()
                .Where(x =>
                    x.FeedbackApplicationId == feedbackApplicationId);

            if (!includeInactive)
                query = query.Where(x => x.IsActive);

            var modules = await query
                .OrderBy(x => x.ModuleName)
                .Select(x => new FeedbackModuleDto
                {
                    FeedbackModuleId = x.FeedbackModuleId,
                    FeedbackApplicationId = x.FeedbackApplicationId,
                    ModuleCode = x.ModuleCode,
                    ModuleName = x.ModuleName,
                    Description = x.Description,
                    IsActive = x.IsActive,
                    CreatedAtUtc = x.CreatedAtUtc,
                    UpdatedAtUtc = x.UpdatedAtUtc
                })
                .ToListAsync();

            return FeedbackServiceResult<List<FeedbackModuleDto>>
                .Success(modules);
        }

        public async Task<FeedbackServiceResult<FeedbackModuleDto>>
            CreateModuleAsync(
                int feedbackApplicationId,
                FeedbackModuleUpsertDto request)
        {
            if (string.IsNullOrWhiteSpace(CurrentUserId))
                return FeedbackServiceResult<FeedbackModuleDto>
                    .Failure("Authenticated user could not be identified.");

            if (string.IsNullOrWhiteSpace(request.ModuleCode) ||
                string.IsNullOrWhiteSpace(request.ModuleName))
                return FeedbackServiceResult<FeedbackModuleDto>
                    .Failure("Module code and name are required.");

            var code = request.ModuleCode.Trim();
            var name = request.ModuleName.Trim();

            if (code.Length > 30 || name.Length > 150)
                return FeedbackServiceResult<FeedbackModuleDto>
                    .Failure("Module code or name exceeds the permitted length.");

            if (request.Description?.Length > 1000)
                return FeedbackServiceResult<FeedbackModuleDto>
                    .Failure("Description cannot exceed 1000 characters.");

            var application = await _db.FeedbackApplications
                .FirstOrDefaultAsync(x =>
                    x.FeedbackApplicationId == feedbackApplicationId &&
                    x.IsActive);

            if (application == null)
                return FeedbackServiceResult<FeedbackModuleDto>
                    .Failure("Active feedback application not found.");

            var duplicate = await _db.FeedbackModules
                .AnyAsync(x =>
                    x.FeedbackApplicationId == feedbackApplicationId &&
                    x.ModuleCode == code);

            if (duplicate)
                return FeedbackServiceResult<FeedbackModuleDto>
                    .Failure("This module code already exists in the application.");

            var module = new FeedbackModule
            {
                FeedbackApplicationId = feedbackApplicationId,
                ModuleCode = code,
                ModuleName = name,
                Description = request.Description?.Trim(),
                IsActive = true,
                CreatedByUserId = CurrentUserId,
                CreatedAtUtc = DateTime.UtcNow
            };

            _db.FeedbackModules.Add(module);
            await _db.SaveChangesAsync();

            return FeedbackServiceResult<FeedbackModuleDto>
                .Success(MapModule(module),
                    "Feedback module created successfully.");
        }

        public async Task<FeedbackServiceResult<FeedbackModuleDto>>
            UpdateModuleAsync(
                int feedbackModuleId,
                FeedbackModuleUpsertDto request)
        {
            if (string.IsNullOrWhiteSpace(CurrentUserId))
                return FeedbackServiceResult<FeedbackModuleDto>
                    .Failure("Authenticated user could not be identified.");

            if (string.IsNullOrWhiteSpace(request.ModuleCode) ||
                string.IsNullOrWhiteSpace(request.ModuleName))
                return FeedbackServiceResult<FeedbackModuleDto>
                    .Failure("Module code and name are required.");

            var code = request.ModuleCode.Trim();
            var name = request.ModuleName.Trim();

            if (code.Length > 30 || name.Length > 150)
                return FeedbackServiceResult<FeedbackModuleDto>
                    .Failure("Module code or name exceeds the permitted length.");

            if (request.Description?.Length > 1000)
                return FeedbackServiceResult<FeedbackModuleDto>
                    .Failure("Description cannot exceed 1000 characters.");

            var module = await _db.FeedbackModules
                .FirstOrDefaultAsync(x =>
                    x.FeedbackModuleId == feedbackModuleId);

            if (module == null)
                return FeedbackServiceResult<FeedbackModuleDto>
                    .Failure("Feedback module not found.");

            var duplicate = await _db.FeedbackModules
                .AnyAsync(x =>
                    x.FeedbackModuleId != feedbackModuleId &&
                    x.FeedbackApplicationId == module.FeedbackApplicationId &&
                    x.ModuleCode == code);

            if (duplicate)
                return FeedbackServiceResult<FeedbackModuleDto>
                    .Failure("Another module already uses this code in the application.");

            module.ModuleCode = code;
            module.ModuleName = name;
            module.Description = request.Description?.Trim();
            module.UpdatedByUserId = CurrentUserId;
            module.UpdatedAtUtc = DateTime.UtcNow;

            await _db.SaveChangesAsync();

            return FeedbackServiceResult<FeedbackModuleDto>
                .Success(MapModule(module),
                    "Feedback module updated successfully.");
        }

        public async Task<FeedbackServiceResult<bool>>
            SetModuleStatusAsync(
                int feedbackModuleId,
                bool isActive)
        {
            if (string.IsNullOrWhiteSpace(CurrentUserId))
                return FeedbackServiceResult<bool>
                    .Failure("Authenticated user could not be identified.");

            var module = await _db.FeedbackModules
                .FirstOrDefaultAsync(x =>
                    x.FeedbackModuleId == feedbackModuleId);

            if (module == null)
                return FeedbackServiceResult<bool>
                    .Failure("Feedback module not found.");

            module.IsActive = isActive;
            module.UpdatedByUserId = CurrentUserId;
            module.UpdatedAtUtc = DateTime.UtcNow;

            await _db.SaveChangesAsync();

            return FeedbackServiceResult<bool>.Success(
                true,
                isActive
                    ? "Feedback module activated."
                    : "Feedback module deactivated.");
        }

        // MAPPING

        private static FeedbackApplicationDto MapApplication(
            FeedbackApplication application)
        {
            return new FeedbackApplicationDto
            {
                FeedbackApplicationId = application.FeedbackApplicationId,
                ApplicationCode = application.ApplicationCode,
                ApplicationName = application.ApplicationName,
                Description = application.Description,
                IsActive = application.IsActive,
                CreatedAtUtc = application.CreatedAtUtc,
                UpdatedAtUtc = application.UpdatedAtUtc
            };
        }

        private static FeedbackModuleDto MapModule(
            FeedbackModule module)
        {
            return new FeedbackModuleDto
            {
                FeedbackModuleId = module.FeedbackModuleId,
                FeedbackApplicationId = module.FeedbackApplicationId,
                ModuleCode = module.ModuleCode,
                ModuleName = module.ModuleName,
                Description = module.Description,
                IsActive = module.IsActive,
                CreatedAtUtc = module.CreatedAtUtc,
                UpdatedAtUtc = module.UpdatedAtUtc
            };
        }
    }
}
