
using ConferenceBooking.Services.FeedbackAPI.Data;
using ConferenceBooking.Services.FeedbackAPI.Models;
using ConferenceBooking.Services.FeedbackAPI.Models.Dto;
using ConferenceBooking.Services.FeedbackAPI.Service.IService;
using Microsoft.EntityFrameworkCore;

namespace ConferenceBooking.Services.FeedbackAPI.Services
{
    public class FeedbackConfigurationService
        : IFeedbackConfigurationService
    {
        private readonly ApplicationDbContext _db;
        private readonly ICurrentUserService _currentUser;
        private readonly ILogger<FeedbackConfigurationService> _logger;

        public FeedbackConfigurationService(
            ApplicationDbContext db,
            ICurrentUserService currentUser,
            ILogger<FeedbackConfigurationService> logger)
        {
            _db = db;
            _currentUser = currentUser;
            _logger = logger;
        }

        private string? CurrentUserId => _currentUser.UserId;

        // =====================================================
        // APPLICATIONS
        // =====================================================

        public async Task<ResponseDto> GetApplicationsAsync(
            bool includeInactive = false)
        {
            var response = new ResponseDto();

            try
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

                response.Result = applications;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Error retrieving Feedback applications.");

                response.IsSuccess = false;
                response.Message =
                    $"An error occurred while retrieving applications: {ex.Message}";
                response.StatusCode = 500;
            }

            return response;
        }


        public async Task<ResponseDto> GetApplicationAsync(
            int feedbackApplicationId,
            bool includeInactive = false)
        {
            var response = new ResponseDto();

            try
            {
                var query = _db.FeedbackApplications
                    .AsNoTracking()
                    .Where(x => x.FeedbackApplicationId == feedbackApplicationId);

                if (!includeInactive)
                    query = query.Where(x => x.IsActive);

                var application = await query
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
                {
                    response.IsSuccess = false;
                    response.Message = "Feedback application not found.";
                    response.StatusCode = 404;
                    return response;
                }

                response.Result = application;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Error retrieving Feedback application {ApplicationId}.",
                    feedbackApplicationId);

                response.IsSuccess = false;
                response.Message =
                    $"An error occurred while retrieving the application: {ex.Message}";
                response.StatusCode = 500;
            }

            return response;
        }


        public async Task<ResponseDto> CreateApplicationAsync(
            FeedbackApplicationUpsertDto request)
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

                if (string.IsNullOrWhiteSpace(request.ApplicationCode) ||
                    string.IsNullOrWhiteSpace(request.ApplicationName))
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Application code and name are required.";
                    response.StatusCode = 400;
                    return response;
                }

                var code = request.ApplicationCode.Trim();
                var name = request.ApplicationName.Trim();

                if (code.Length > 30 || name.Length > 150)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Application code or name exceeds the permitted length.";
                    response.StatusCode = 400;
                    return response;
                }

                if (request.Description?.Length > 1000)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Description cannot exceed 1000 characters.";
                    response.StatusCode = 400;
                    return response;
                }

                var duplicate = await _db.FeedbackApplications
                    .AnyAsync(x => x.ApplicationCode == code);

                if (duplicate)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "An application with this code already exists.";
                    response.StatusCode = 409;
                    return response;
                }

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

                response.Result = MapApplication(application);
                response.Message =
                    "Feedback application created successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Error creating Feedback application.");

                response.IsSuccess = false;
                response.Message =
                    $"An error occurred while creating the application: {ex.Message}";
                response.StatusCode = 500;
            }

            return response;
        }

        public async Task<ResponseDto> UpdateApplicationAsync(
            int feedbackApplicationId,
            FeedbackApplicationUpsertDto request)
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

                if (string.IsNullOrWhiteSpace(request.ApplicationCode) ||
                    string.IsNullOrWhiteSpace(request.ApplicationName))
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Application code and name are required.";
                    response.StatusCode = 400;
                    return response;
                }

                var code = request.ApplicationCode.Trim();
                var name = request.ApplicationName.Trim();

                if (code.Length > 30 || name.Length > 150)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Application code or name exceeds the permitted length.";
                    response.StatusCode = 400;
                    return response;
                }

                if (request.Description?.Length > 1000)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Description cannot exceed 1000 characters.";
                    response.StatusCode = 400;
                    return response;
                }

                var application = await _db.FeedbackApplications
                    .FirstOrDefaultAsync(x =>
                        x.FeedbackApplicationId == feedbackApplicationId);

                if (application == null)
                {
                    response.IsSuccess = false;
                    response.Message = "Feedback application not found.";
                    response.StatusCode = 404;
                    return response;
                }

                var duplicate = await _db.FeedbackApplications
                    .AnyAsync(x =>
                        x.FeedbackApplicationId != feedbackApplicationId &&
                        x.ApplicationCode == code);

                if (duplicate)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Another application already uses this code.";
                    response.StatusCode = 409;
                    return response;
                }

                application.ApplicationCode = code;
                application.ApplicationName = name;
                application.Description = request.Description?.Trim();
                application.UpdatedByUserId = CurrentUserId;
                application.UpdatedAtUtc = DateTime.UtcNow;

                await _db.SaveChangesAsync();

                response.Result = MapApplication(application);
                response.Message =
                    "Feedback application updated successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Error updating Feedback application {ApplicationId}.",
                    feedbackApplicationId);

                response.IsSuccess = false;
                response.Message =
                    $"An error occurred while updating the application: {ex.Message}";
                response.StatusCode = 500;
            }

            return response;
        }

        public async Task<ResponseDto> SetApplicationStatusAsync(
            int feedbackApplicationId,
            bool isActive)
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

                var application = await _db.FeedbackApplications
                    .FirstOrDefaultAsync(x =>
                        x.FeedbackApplicationId == feedbackApplicationId);

                if (application == null)
                {
                    response.IsSuccess = false;
                    response.Message = "Feedback application not found.";
                    response.StatusCode = 404;
                    return response;
                }

                application.IsActive = isActive;
                application.UpdatedByUserId = CurrentUserId;
                application.UpdatedAtUtc = DateTime.UtcNow;

                await _db.SaveChangesAsync();

                response.Result = true;
                response.Message = isActive
                    ? "Feedback application activated."
                    : "Feedback application deactivated.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Error changing status of Feedback application {ApplicationId}.",
                    feedbackApplicationId);

                response.IsSuccess = false;
                response.Message =
                    $"An error occurred while updating application status: {ex.Message}";
                response.StatusCode = 500;
            }

            return response;
        }

        // =====================================================
        // MODULES
        // =====================================================

        public async Task<ResponseDto> GetModulesAsync(
            int feedbackApplicationId,
            bool includeInactive = false)
        {
            var response = new ResponseDto();

            try
            {
                var applicationExists = await _db.FeedbackApplications.AnyAsync(x => x.FeedbackApplicationId == feedbackApplicationId && (includeInactive || x.IsActive));

                if (!applicationExists)
                {
                    response.IsSuccess = false;
                    response.Message = "Feedback application not found.";
                    response.StatusCode = 404;
                    return response;
                }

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

                response.Result = modules;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Error retrieving modules for Feedback application {ApplicationId}.",
                    feedbackApplicationId);

                response.IsSuccess = false;
                response.Message =
                    $"An error occurred while retrieving modules: {ex.Message}";
                response.StatusCode = 500;
            }

            return response;
        }

        public async Task<ResponseDto> CreateModuleAsync(
            int feedbackApplicationId,
            FeedbackModuleUpsertDto request)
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

                if (string.IsNullOrWhiteSpace(request.ModuleCode) ||
                    string.IsNullOrWhiteSpace(request.ModuleName))
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Module code and name are required.";
                    response.StatusCode = 400;
                    return response;
                }

                var code = request.ModuleCode.Trim();
                var name = request.ModuleName.Trim();

                if (code.Length > 30 || name.Length > 150)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Module code or name exceeds the permitted length.";
                    response.StatusCode = 400;
                    return response;
                }

                if (request.Description?.Length > 1000)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Description cannot exceed 1000 characters.";
                    response.StatusCode = 400;
                    return response;
                }

                var application = await _db.FeedbackApplications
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

                var duplicate = await _db.FeedbackModules
                    .AnyAsync(x =>
                        x.FeedbackApplicationId == feedbackApplicationId &&
                        x.ModuleCode == code);

                if (duplicate)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "This module code already exists in the application.";
                    response.StatusCode = 409;
                    return response;
                }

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

                response.Result = MapModule(module);
                response.Message =
                    "Feedback module created successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Error creating module for Feedback application {ApplicationId}.",
                    feedbackApplicationId);

                response.IsSuccess = false;
                response.Message =
                    $"An error occurred while creating the module: {ex.Message}";
                response.StatusCode = 500;
            }

            return response;
        }

        public async Task<ResponseDto> UpdateModuleAsync(
            int feedbackModuleId,
            FeedbackModuleUpsertDto request)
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

                if (string.IsNullOrWhiteSpace(request.ModuleCode) ||
                    string.IsNullOrWhiteSpace(request.ModuleName))
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Module code and name are required.";
                    response.StatusCode = 400;
                    return response;
                }

                var code = request.ModuleCode.Trim();
                var name = request.ModuleName.Trim();

                if (code.Length > 30 || name.Length > 150)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Module code or name exceeds the permitted length.";
                    response.StatusCode = 400;
                    return response;
                }

                if (request.Description?.Length > 1000)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Description cannot exceed 1000 characters.";
                    response.StatusCode = 400;
                    return response;
                }

                var module = await _db.FeedbackModules
                    .FirstOrDefaultAsync(x =>
                        x.FeedbackModuleId == feedbackModuleId);

                if (module == null)
                {
                    response.IsSuccess = false;
                    response.Message = "Feedback module not found.";
                    response.StatusCode = 404;
                    return response;
                }

                var duplicate = await _db.FeedbackModules
                    .AnyAsync(x =>
                        x.FeedbackModuleId != feedbackModuleId &&
                        x.FeedbackApplicationId == module.FeedbackApplicationId &&
                        x.ModuleCode == code);

                if (duplicate)
                {
                    response.IsSuccess = false;
                    response.Message =
                        "Another module already uses this code in the application.";
                    response.StatusCode = 409;
                    return response;
                }

                module.ModuleCode = code;
                module.ModuleName = name;
                module.Description = request.Description?.Trim();
                module.UpdatedByUserId = CurrentUserId;
                module.UpdatedAtUtc = DateTime.UtcNow;

                await _db.SaveChangesAsync();

                response.Result = MapModule(module);
                response.Message =
                    "Feedback module updated successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Error updating Feedback module {ModuleId}.",
                    feedbackModuleId);

                response.IsSuccess = false;
                response.Message =
                    $"An error occurred while updating the module: {ex.Message}";
                response.StatusCode = 500;
            }

            return response;
        }

        public async Task<ResponseDto> SetModuleStatusAsync(
            int feedbackModuleId,
            bool isActive)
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

                var module = await _db.FeedbackModules
                    .FirstOrDefaultAsync(x =>
                        x.FeedbackModuleId == feedbackModuleId);

                if (module == null)
                {
                    response.IsSuccess = false;
                    response.Message = "Feedback module not found.";
                    response.StatusCode = 404;
                    return response;
                }

                module.IsActive = isActive;
                module.UpdatedByUserId = CurrentUserId;
                module.UpdatedAtUtc = DateTime.UtcNow;

                await _db.SaveChangesAsync();

                response.Result = true;
                response.Message = isActive
                    ? "Feedback module activated."
                    : "Feedback module deactivated.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Error changing status of Feedback module {ModuleId}.",
                    feedbackModuleId);

                response.IsSuccess = false;
                response.Message =
                    $"An error occurred while updating module status: {ex.Message}";
                response.StatusCode = 500;
            }

            return response;
        }

        // =====================================================
        // MAPPING
        // =====================================================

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
