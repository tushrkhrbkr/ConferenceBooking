using AutoMapper;
using Azure;
using Azure.Core;
using ConferenceBooking.Services.AuthAPI.Data;
using ConferenceBooking.Services.AuthAPI.Enums;
using ConferenceBooking.Services.AuthAPI.Models;
using ConferenceBooking.Services.AuthAPI.Models.Dto;
using ConferenceBooking.Services.AuthAPI.Service.IService;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ConferenceBooking.Services.AuthAPI.Service
{
    public class AuthService : IAuthService
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signinManager;
        private readonly ResponseDto _response;
        private readonly IJwtTokenGenerator _jwtTokenGenerator;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly IMapper _mapper;
        private readonly IOtpService _otpService;
        private readonly IPasswordResetTokenService _passwordResetTokenService;
        private readonly IEmailNotificationService _emailNotificationService;
        private readonly ILogger<AuthService> _logger;

        public AuthService(ApplicationDbContext db,UserManager<ApplicationUser> userManager,SignInManager<ApplicationUser> signInManager,RoleManager<IdentityRole>roleManager, IJwtTokenGenerator jwtTokenGenerator, IMapper mapper, IOtpService otpService, IPasswordResetTokenService passwordResetTokenService, IEmailNotificationService emailNotificationService, ILogger<AuthService> logger)
        {
            _db = db;
            _response = new ResponseDto();
            _userManager = userManager;
            _signinManager = signInManager;
            _roleManager = roleManager;
            _jwtTokenGenerator = jwtTokenGenerator;
            _mapper = mapper;
            _otpService = otpService;
            _passwordResetTokenService = passwordResetTokenService;
            _emailNotificationService = emailNotificationService;
            _logger = logger;
        }

        public async Task<LoginResponseDto> Login(LoginRequestDto loginRequestDto)
        {
            if (loginRequestDto == null ||
                string.IsNullOrWhiteSpace(loginRequestDto.UserName) ||
                string.IsNullOrWhiteSpace(loginRequestDto.Password))
            {
                return new LoginResponseDto
                {
                    User = null,
                    Token = string.Empty
                };
            }

            try
            {
                var username =
                    loginRequestDto.UserName.Trim();

                // =========================================================
                // 1. Find Identity user
                // =========================================================

                var user =
                    await _userManager.FindByNameAsync(username);

                if (user == null)
                {
                    return new LoginResponseDto
                    {
                        User = null,
                        Token = string.Empty
                    };
                }

                // =========================================================
                // 2. Check lockout BEFORE password authentication
                // =========================================================

                if (await _userManager.IsLockedOutAsync(user))
                {
                    return new LoginResponseDto
                    {
                        User = null,
                        Token = "block"
                    };
                }

                // =========================================================
                // 3. Authenticate with lockoutOnFailure
                // =========================================================

                var signInResult =
                    await _signinManager.CheckPasswordSignInAsync(
                        user,
                        loginRequestDto.Password,
                        lockoutOnFailure: true);

                if (signInResult.IsLockedOut)
                {
                    return new LoginResponseDto
                    {
                        User = null,
                        Token = "block"
                    };
                }

                if (signInResult.IsNotAllowed)
                {
                    return new LoginResponseDto
                    {
                        User = null,
                        Token = string.Empty
                    };
                }

                if (!signInResult.Succeeded)
                {
                    return new LoginResponseDto
                    {
                        User = null,
                        Token = string.Empty
                    };
                }

                // =========================================================
                // 4. Find application UserProfile
                // =========================================================

                var userProfile =
                    await _db.Tbl_UserProfile
                        .AsNoTracking()
                        .FirstOrDefaultAsync(x =>
                            x.UserId == user.Id);

                if (userProfile == null)
                {
                    return new LoginResponseDto
                    {
                        User = null,
                        Token = string.Empty
                    };
                }

                // =========================================================
                // 5. User must have been approved
                // =========================================================

                if (!userProfile.IsActive)
                {
                    // Identity account exists but Admin has not approved it.
                    return new LoginResponseDto
                    {
                        User = null,
                        Token = "pending"
                    };
                }

                // =========================================================
                // 6. Validate Department
                // =========================================================

                Department? department = null;

                if (userProfile.DepartmentId.HasValue)
                {
                    department =
                        await _db.Tbl_Department
                            .AsNoTracking()
                            .FirstOrDefaultAsync(x =>
                                x.DepartmentId ==
                                    userProfile.DepartmentId.Value &&
                                x.IsActive);
                }

                if (department == null)
                {
                    return new LoginResponseDto
                    {
                        User = null,
                        Token = string.Empty
                    };
                }

                // =========================================================
                // 7. Get roles
                // =========================================================

                var roles =
                    await _userManager.GetRolesAsync(user);

                if (roles == null || roles.Count == 0)
                {
                    return new LoginResponseDto
                    {
                        User = null,
                        Token = string.Empty
                    };
                }

                // =========================================================
                // 8. Generate JWT
                // =========================================================

                var token =
                    _jwtTokenGenerator.GenerateToken(
                        user,
                        roles);

                // =========================================================
                // 9. Build response
                // =========================================================

                var userDto = new UserDto
                {
                    ID = user.Id,
                    UserName = user.UserName,
                    Email = user.Email,
                    DisplayName = userProfile.DisplayName
                };

                return new LoginResponseDto
                {
                    User = userDto,
                    Token = token
                };
            }
            catch
            {
                // Do not expose internal authentication/database
                // exceptions to the caller.
                return new LoginResponseDto
                {
                    User = null,
                    Token = string.Empty
                };
            }
        }

        public async Task<ResponseDto> RequestRegistration(RegistrationRequestDto newRequest)
        {
            if (newRequest == null)
            {
                _response.IsSuccess = false;
                _response.Message = "Registration request is required.";
                return _response;
            }

            await using var transaction =
                await _db.Database.BeginTransactionAsync(
                    System.Data.IsolationLevel.Serializable);

            try
            {
                var email = newRequest.Email.Trim().ToLowerInvariant();

                var atIndex = email.IndexOf('@');

                if (atIndex <= 0 || atIndex == email.Length - 1)
                {
                    _response.IsSuccess = false;
                    _response.Message = "A valid email address is required.";
                    return _response;
                }

                // Username is ALWAYS derived from email.
                var username = email[..atIndex];

                // ---------------------------------------------------------
                // 1. Validate duplicate Identity username
                // ---------------------------------------------------------
                var existingUserByUsername =
                    await _userManager.FindByNameAsync(username);

                if (existingUserByUsername != null)
                {
                    _response.IsSuccess = false;
                    _response.Message =
                        "An account with this username already exists.";

                    await transaction.RollbackAsync();
                    return _response;
                }

                // ---------------------------------------------------------
                // 2. Validate duplicate Identity email
                // ---------------------------------------------------------
                var existingUserByEmail =
                    await _userManager.FindByEmailAsync(email);

                if (existingUserByEmail != null)
                {
                    _response.IsSuccess = false;
                    _response.Message =
                        "An account with this email address already exists.";

                    await transaction.RollbackAsync();
                    return _response;
                }

                // ---------------------------------------------------------
                // 3. Prevent duplicate pending registration
                // ---------------------------------------------------------
                var existingRequest =
                    await _db.Tbl_RegistrationRequest
                        .FirstOrDefaultAsync(x =>
                            x.RequestedUserName == username &&
                            x.RequestStatus ==
                                Enums.RegistrationRequestStatus.Pending);

                if (existingRequest != null)
                {
                    _response.IsSuccess = false;
                    _response.Message =
                        "A registration request for this username is already pending.";

                    await transaction.RollbackAsync();
                    return _response;
                }

                // ---------------------------------------------------------
                // 4. Validate requested department if supplied
                // ---------------------------------------------------------
                if (newRequest.RequestedDepartmentId.HasValue)
                {
                    var departmentExists =
                        await _db.Tbl_Department.AnyAsync(x =>
                            x.DepartmentId ==
                                newRequest.RequestedDepartmentId.Value &&
                            x.IsActive);

                    if (!departmentExists)
                    {
                        _response.IsSuccess = false;
                        _response.Message =
                            "The selected department is not active.";

                        await transaction.RollbackAsync();
                        return _response;
                    }
                }

                // ---------------------------------------------------------
                // 5. CREATE ASP.NET IDENTITY USER NOW
                // ---------------------------------------------------------
                var user = new ApplicationUser
                {
                    UserName = username,
                    Email = email,
                    PhoneNumber = newRequest.MobileNumber.Trim(),
                    EmailConfirmed = false,
                    PhoneNumberConfirmed = false,
                    LockoutEnabled = true
                };

                var createUserResult =
                    await _userManager.CreateAsync(
                        user,
                        newRequest.Password);

                if (!createUserResult.Succeeded)
                {
                    _response.IsSuccess = false;
                    _response.Message =
                        string.Join(
                            "; ",
                            createUserResult.Errors.Select(x => x.Description));

                    await transaction.RollbackAsync();
                    return _response;
                }

                // ---------------------------------------------------------
                // 6. CREATE USER PROFILE
                //    User exists, but is NOT active yet.
                // ---------------------------------------------------------
                var userProfile = new UserProfile
                {
                    UserId = user.Id,
                    Username = username,
                    DisplayName = newRequest.DisplayName.Trim(),
                    Designation = newRequest.Designation.Trim(),
                    EmailAddress = email,
                    MobileNumber = newRequest.MobileNumber.Trim(),
                    DeskPhone = newRequest.DeskPhone.Trim(),
                    DepartmentId = newRequest.RequestedDepartmentId,
                    IsActive = false,
                    CreatedAtUtc = DateTime.UtcNow
                };

                await _db.Tbl_UserProfile.AddAsync(userProfile);

                // ---------------------------------------------------------
                // 7. CREATE REGISTRATION REQUEST
                // ---------------------------------------------------------
                var registrationRequest = new RegistrationRequest
                {
                    RequestedUserName = username,
                    RequestedDisplayName =
                        newRequest.DisplayName.Trim(),

                    RequestedDesignation =
                        newRequest.Designation.Trim(),

                    RequestedEmail = email,

                    RequestedMobile =
                        newRequest.MobileNumber.Trim(),

                    RequestedDeskPhone =
                        newRequest.DeskPhone.Trim(),

                    RequestedDepartmentId =
                        newRequest.RequestedDepartmentId,

                    RequestedRoleCode = null,

                    RequestStatus =
                        Enums.RegistrationRequestStatus.Pending,

                    SubmittedAtUtc = DateTime.UtcNow
                };

                await _db.Tbl_RegistrationRequest
                    .AddAsync(registrationRequest);

                // ---------------------------------------------------------
                // 8. SAVE REGISTRATION DATA
                // ---------------------------------------------------------

                await _db.SaveChangesAsync();

                // ---------------------------------------------------------
                // 9. QUEUE REGISTRATION REQUEST EMAIL
                // ---------------------------------------------------------

                var emailPayload = new RegistrationRequestedEmailPayloadDto
                {
                    UserName = string.IsNullOrWhiteSpace(registrationRequest.RequestedDisplayName) ? registrationRequest.RequestedUserName : registrationRequest.RequestedDisplayName,

                    ApplicationReference = $"REG-{registrationRequest.RegistrationRequestId}",

                    SubmittedOn =  registrationRequest.SubmittedAtUtc.ToString("dd MMM yyyy HH:mm 'UTC'", System.Globalization.CultureInfo.InvariantCulture)
                };

                await _emailNotificationService.EnqueueAsync(
                    eventType: "RegistrationRequested",
                    toEmail: registrationRequest.RequestedEmail,
                    payload: emailPayload);

                // ---------------------------------------------------------
                // 10. COMMIT REGISTRATION + EMAIL OUTBOX
                // ---------------------------------------------------------

                await transaction.CommitAsync();

                _response.IsSuccess = true;
                _response.Message =
                    "Registration request submitted successfully.";

                _response.Result =
                    new
                    {
                        RegistrationRequestId =
                            $"REG-{registrationRequest.RegistrationRequestId}",

                        UserId = user.Id,

                        UserName = user.UserName,

                        Status =
                            Enums.RegistrationRequestStatus.Pending
                    };

                return _response;
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();

                _response.IsSuccess = false;
                _response.Message =
                    "Registration could not be completed." + ex.Message;

                return _response;
            }
        }

        public async Task<ResponseDto> CheckRegistrationAsync(RegistrationDuplicateCheckDto newRequest)
        {
            try
            {
                var Result = new RegistrationDuplicateResultDto();

                if (newRequest == null || string.IsNullOrWhiteSpace(newRequest.Email))
                {
                    Result = new RegistrationDuplicateResultDto
                    {
                        Status = RegistrationDuplicateStatus.RegistrationBlocked,
                        CanRegister = false,
                        Message = "Email address is required."
                    };

                    _response.Result = Result;
                    _response.Message = Result.Message;
                    return _response;
                }

                var email = newRequest.Email.Trim().ToLowerInvariant();

                var atIndex = email.IndexOf('@');

                if (atIndex <= 0 || atIndex == email.Length - 1)
                {
                    Result = new RegistrationDuplicateResultDto
                    {
                        Status = RegistrationDuplicateStatus.RegistrationBlocked,
                        CanRegister = false,
                        Message = "A valid email address is required."
                    };
                    _response.Result = Result;
                    _response.Message = Result.Message;
                    return _response;
                }

                // Username is ALWAYS derived from email.
                var username = email[..atIndex];

                // ---------------------------------------------------------
                // 1. Check existing Identity user by username
                // ---------------------------------------------------------
                var userByUsername = await _userManager.FindByNameAsync(username);

                // ---------------------------------------------------------
                // 2. Check existing Identity user by email
                // ---------------------------------------------------------
                var userByEmail = await _userManager.FindByEmailAsync(email);

                // Either username or email identifies an existing account.
                var existingUser = userByUsername ?? userByEmail;

                // ---------------------------------------------------------
                // 3. Check pending registration request
                // ---------------------------------------------------------
                var pendingRequest =
                    await _db.Tbl_RegistrationRequest
                        .AsNoTracking()
                        .Where(x =>
                            x.RequestStatus ==
                                RegistrationRequestStatus.Pending &&
                            (
                                x.RequestedUserName == username ||
                                x.RequestedEmail == email
                            ))
                        .OrderByDescending(x => x.SubmittedAtUtc)
                        .FirstOrDefaultAsync();

                // ---------------------------------------------------------
                // 4. Existing Identity account
                // ---------------------------------------------------------
                if (existingUser != null)
                {
                    var profile =
                        await _db.Tbl_UserProfile
                            .AsNoTracking()
                            .FirstOrDefaultAsync(x =>
                                x.UserId == existingUser.Id);

                    // -----------------------------------------------------
                    // Existing account is active
                    // -----------------------------------------------------
                    if (profile != null && profile.IsActive)
                    {
                        Result = new RegistrationDuplicateResultDto
                        {
                            Status = RegistrationDuplicateStatus.AccountExists,

                            UserName = existingUser.UserName ?? username,

                            CanRegister = false,

                            RequiresPasswordReset = true,

                            Message = "An account with this email address already exists. " +
                                      "Please use the Forgot Password option."
                        };
                        _response.Result = Result;
                        _response.Message = Result.Message;
                        return _response;
                    }

                    // -----------------------------------------------------
                    // Existing account + pending request
                    // -----------------------------------------------------
                    if (pendingRequest != null)
                    {
                        Result = new RegistrationDuplicateResultDto
                        {
                            Status = RegistrationDuplicateStatus.RegistrationPending,

                            UserName = username,

                            CanRegister = false,

                            RequiresPasswordReset = false,

                            RegistrationRequestId = pendingRequest.RegistrationRequestId,

                            Message = "A registration request for this account is already pending."
                        };
                        _response.Result = Result;
                        _response.Message = Result.Message;
                        return _response;
                    }


                    // -----------------------------------------------------
                    // Identity user exists but profile/request state
                    // is inconsistent.
                    // Do NOT allow another account to be created.
                    // -----------------------------------------------------

                    Result = new RegistrationDuplicateResultDto
                    {
                        Status = RegistrationDuplicateStatus.RegistrationBlocked,

                        UserName = username,

                        CanRegister = false,

                        RequiresPasswordReset = false,

                        Message =
                            "An existing account record was found, but its " +
                            "registration state could not be determined. " +
                            "Please contact the Administrator."
                    };
                    _response.Result = Result;
                    _response.Message = Result.Message;
                    return _response;

                }
                // ---------------------------------------------------------
                // 5. No Identity user, but pending request exists.
                // This protects against partially inconsistent data.
                // ---------------------------------------------------------
                if (pendingRequest != null)
                {
                    Result = new RegistrationDuplicateResultDto
                    {
                        Status = RegistrationDuplicateStatus.RegistrationPending,

                        UserName = username,

                        CanRegister = false,

                        RequiresPasswordReset = false,

                        RegistrationRequestId = pendingRequest.RegistrationRequestId,

                        Message = "A registration request for this email address is already pending."
                    };
                    _response.Result = Result;
                    _response.Message = Result.Message;
                    return _response;
                }


                // ---------------------------------------------------------
                // 6. No duplicate
                // ---------------------------------------------------------
                Result = new RegistrationDuplicateResultDto
                {
                    Status = RegistrationDuplicateStatus.None,

                    UserName = username,

                    CanRegister = true,

                    RequiresPasswordReset = false,

                    Message = "Registration is available."
                };
                _response.Result = Result;
                _response.Message = Result.Message;
                return _response;


            }
            catch (Exception ex)
            {
                _response.IsSuccess = false;
                _response.Message = ex.Message;
            }
            return _response;
        }

        public async Task<ResponseDto> ApproveRegistration(ApproveRegistrationDto approveRequest)
        {
            if (approveRequest == null)
            {
                _response.IsSuccess = false;
                _response.Message =
                    "Approval request is required.";

                return _response;
            }

            await using var transaction =
                await _db.Database.BeginTransactionAsync(
                    System.Data.IsolationLevel.Serializable);

            try
            {
                // ---------------------------------------------------------
                // 1. Load registration request
                // ---------------------------------------------------------
                var existingRequest =
                    await _db.Tbl_RegistrationRequest
                        .FirstOrDefaultAsync(x =>
                            x.RegistrationRequestId ==
                                approveRequest.RegistrationRequestId);

                if (existingRequest == null)
                {
                    _response.IsSuccess = false;
                    _response.Message =
                        "Registration request not found.";

                    await transaction.RollbackAsync();
                    return _response;
                }

                // ---------------------------------------------------------
                // 2. Must still be Pending
                // ---------------------------------------------------------
                if (existingRequest.RequestStatus !=
                    Enums.RegistrationRequestStatus.Pending)
                {
                    _response.IsSuccess = false;
                    _response.Message =
                        "This registration request has already been processed.";

                    await transaction.RollbackAsync();
                    return _response;
                }

                // ---------------------------------------------------------
                // 3. Validate department
                // ---------------------------------------------------------
                var department =
                    await _db.Tbl_Department
                        .FirstOrDefaultAsync(x =>
                            x.DepartmentId ==
                                approveRequest.DepartmentId &&
                            x.IsActive);

                if (department == null)
                {
                    _response.IsSuccess = false;
                    _response.Message =
                        "The selected department is not active.";

                    await transaction.RollbackAsync();
                    return _response;
                }

                // ---------------------------------------------------------
                // 4. Validate role
                // ---------------------------------------------------------
                var allowedRoles = new[]
                {
            //"Admin",
            "SubAdmin",
            "HallManager",
            "LocalUser",
            "RemoteUser"
        };

                var roleName =
                    approveRequest.RoleName.Trim();

                if (!allowedRoles.Contains(
                        roleName,
                        StringComparer.OrdinalIgnoreCase))
                {
                    _response.IsSuccess = false;
                    _response.Message =
                        "Invalid role selected.";

                    await transaction.RollbackAsync();
                    return _response;
                }

                // ---------------------------------------------------------
                // 5. Find Identity user created during registration
                // ---------------------------------------------------------
                var user =
                    await _userManager.FindByNameAsync(
                        existingRequest.RequestedUserName);

                if (user == null)
                {
                    _response.IsSuccess = false;
                    _response.Message =
                        "The Identity account associated with this request was not found.";

                    await transaction.RollbackAsync();
                    return _response;
                }

                // ---------------------------------------------------------
                // 6. Find UserProfile
                // ---------------------------------------------------------
                var userProfile =
                    await _db.Tbl_UserProfile
                        .FirstOrDefaultAsync(x =>
                            x.UserId == user.Id);

                if (userProfile == null)
                {
                    _response.IsSuccess = false;
                    _response.Message =
                        "The user profile associated with this request was not found.";

                    await transaction.RollbackAsync();
                    return _response;
                }

                // ---------------------------------------------------------
                // 7. Verify profile is still pending
                // ---------------------------------------------------------
                if (userProfile.IsActive)
                {
                    _response.IsSuccess = false;
                    _response.Message =
                        "The user profile is already active.";

                    await transaction.RollbackAsync();
                    return _response;
                }

                // ---------------------------------------------------------
                // 8. Create role if it doesn't exist
                // ---------------------------------------------------------
                var role =
                    await _roleManager.FindByNameAsync(roleName);

                if (role == null)
                {
                    var createRoleResult =
                        await _roleManager.CreateAsync(
                            new IdentityRole(roleName));

                    if (!createRoleResult.Succeeded)
                    {
                        _response.IsSuccess = false;
                        _response.Message =
                            string.Join(
                                "; ",
                                createRoleResult.Errors
                                    .Select(x => x.Description));

                        await transaction.RollbackAsync();
                        return _response;
                    }

                    role =
                        await _roleManager.FindByNameAsync(
                            roleName);

                    if (role == null)
                    {
                        throw new InvalidOperationException(
                            "Role creation succeeded but the role could not be retrieved.");
                    }
                }

                // ---------------------------------------------------------
                // 9. Remove any existing roles
                //    Normally there should be none for a pending user.
                // ---------------------------------------------------------
                var existingRoles =
                    await _userManager.GetRolesAsync(user);

                if (existingRoles.Count > 0)
                {
                    var removeRolesResult =
                        await _userManager.RemoveFromRolesAsync(
                            user,
                            existingRoles);

                    if (!removeRolesResult.Succeeded)
                    {
                        _response.IsSuccess = false;
                        _response.Message =
                            string.Join(
                                "; ",
                                removeRolesResult.Errors
                                    .Select(x => x.Description));

                        await transaction.RollbackAsync();
                        return _response;
                    }
                }

                // ---------------------------------------------------------
                // 10. Assign selected role
                // ---------------------------------------------------------
                var addRoleResult =
                    await _userManager.AddToRoleAsync(
                        user,
                        roleName);

                if (!addRoleResult.Succeeded)
                {
                    _response.IsSuccess = false;
                    _response.Message =
                        string.Join(
                            "; ",
                            addRoleResult.Errors
                                .Select(x => x.Description));

                    await transaction.RollbackAsync();
                    return _response;
                }

                // ---------------------------------------------------------
                // 11. Activate UserProfile
                // ---------------------------------------------------------
                userProfile.DepartmentId =
                    approveRequest.DepartmentId;

                userProfile.IsActive = true;
                userProfile.UpdatedAtUtc = DateTime.UtcNow;

                _db.Tbl_UserProfile.Update(userProfile);

                // ---------------------------------------------------------
                // 12. Update registration request
                // ---------------------------------------------------------
                existingRequest.RequestedDepartmentId =
                    approveRequest.DepartmentId;

                existingRequest.RequestedRoleCode =
                    roleName;

                existingRequest.RequestStatus =
                    Enums.RegistrationRequestStatus.Approved;

                existingRequest.ReviewedByUserId =
                    approveRequest.ReviewedByUserId;

                existingRequest.ReviewedAtUtc =
                    DateTime.UtcNow;

                existingRequest.ReviewRemarks =
                    approveRequest.Remarks;

                _db.Tbl_RegistrationRequest
                    .Update(existingRequest);

                // 13. Save registration, profile and role changes.
                await _db.SaveChangesAsync();

                // 14. Enqueue approval notification inside the same transaction.
                if (!string.IsNullOrWhiteSpace(existingRequest.RequestedEmail))
                {
                    var reviewedOn = DateTime.UtcNow.ToString(
                        "yyyy-MM-dd HH:mm 'UTC'");

                    await _emailNotificationService.EnqueueAsync(
                        EmailEventTypes.RegistrationApproved,
                        existingRequest.RequestedEmail,
                        new RegistrationApprovedEmailPayloadDto
                        {
                            UserName = string.IsNullOrWhiteSpace(existingRequest.RequestedDisplayName) ? existingRequest.RequestedUserName : existingRequest.RequestedDisplayName,
                            ApplicationReference =
                                $"REG-{existingRequest.RegistrationRequestId}",
                            ReviewedOn = reviewedOn,
                            DepartmentName = department.DepartmentName,
                            RoleName = roleName,
                            Remarks = existingRequest.ReviewRemarks ?? string.Empty
                        });
                }
                else
                {
                    _logger.LogWarning(
                        "Registration approval email skipped because applicant email is missing. RequestId={RequestId}",
                        existingRequest.RegistrationRequestId);
                }

                // 15. Commit registration changes and email outbox together.
                await transaction.CommitAsync();

                _response.IsSuccess = true;
                _response.Message =
                    "Registration approved successfully.";

                _response.Result =
                    new
                    {
                        UserId = user.Id,
                        UserName = user.UserName,
                        DisplayName = userProfile.DisplayName,
                        DepartmentId =
                            userProfile.DepartmentId,
                        DepartmentName =
                            department.DepartmentName,
                        Role = roleName
                    };

                return _response;
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();

                _response.IsSuccess = false;
                _response.Message =
                    "Registration approval failed." + ex.Message;

                return _response;
            }
        }

        public async Task<ResponseDto> RejectRegistration(RejectRegistrationDto rejectRequest)
        {
            if (rejectRequest == null)
            {
                _response.IsSuccess = false;
                _response.Message =
                    "Rejection request is required.";

                return _response;
            }

            await using var transaction =
                await _db.Database.BeginTransactionAsync(
                    System.Data.IsolationLevel.Serializable);

            try
            {
                // ---------------------------------------------------------
                // 1. Find registration request
                // ---------------------------------------------------------
                var existingRequest =
                    await _db.Tbl_RegistrationRequest
                        .FirstOrDefaultAsync(x =>
                            x.RegistrationRequestId ==
                                rejectRequest.RegistrationRequestId);

                if (existingRequest == null)
                {
                    _response.IsSuccess = false;
                    _response.Message =
                        "Registration request not found.";

                    await transaction.RollbackAsync();
                    return _response;
                }

                // ---------------------------------------------------------
                // 2. Only Pending request can be rejected
                // ---------------------------------------------------------
                if (existingRequest.RequestStatus !=
                    Enums.RegistrationRequestStatus.Pending)
                {
                    _response.IsSuccess = false;
                    _response.Message =
                        "This registration request has already been processed.";

                    await transaction.RollbackAsync();
                    return _response;
                }

                // ---------------------------------------------------------
                // 3. Find Identity user
                // ---------------------------------------------------------
                var user =
                    await _userManager.FindByNameAsync(
                        existingRequest.RequestedUserName);

                if (user != null)
                {
                    var userId = user.Id;


                    // -----------------------------------------------------
                    // 5. Delete UserProfile
                    // -----------------------------------------------------
                    var userProfile =
                        await _db.Tbl_UserProfile
                            .FirstOrDefaultAsync(x =>
                                x.UserId == userId);

                    if (userProfile != null)
                    {
                        _db.Tbl_UserProfile
                            .Remove(userProfile);
                    }


                    var deleteResult = await _userManager.DeleteAsync(user);

                    if (!deleteResult.Succeeded)
                    {
                        throw new InvalidOperationException(
                            "Could not delete the rejected registration account: " +
                            string.Join(
                                "; ",
                                deleteResult.Errors.Select(x => x.Description)));
                    }
                }

                // ---------------------------------------------------------
                // 7. KEEP RegistrationRequest for audit/history
                // ---------------------------------------------------------
                existingRequest.RequestStatus =
                    Enums.RegistrationRequestStatus.Rejected;

                existingRequest.ReviewedByUserId =
                    rejectRequest.ReviewedByUserId;

                existingRequest.ReviewedAtUtc =
                    DateTime.UtcNow;

                existingRequest.ReviewRemarks =
                    rejectRequest.Remarks;

                _db.Tbl_RegistrationRequest
                    .Update(existingRequest);

                // 8. Save rejection status and related changes.
                await _db.SaveChangesAsync();

                // 9. Enqueue rejection notification before committing.
                // Use the stored registration email because the Identity user
                // may already have been deleted.
                if (!string.IsNullOrWhiteSpace(existingRequest.RequestedEmail))
                {
                    var reviewedOn = DateTime.UtcNow.ToString(
                        "yyyy-MM-dd HH:mm 'UTC'");

                    await _emailNotificationService.EnqueueAsync(
                        EmailEventTypes.RegistrationRejected,
                        existingRequest.RequestedEmail,
                        new RegistrationRejectedEmailPayloadDto
                        {
                            UserName = string.IsNullOrWhiteSpace(existingRequest.RequestedDisplayName) ? existingRequest.RequestedUserName : existingRequest.RequestedDisplayName,
                            ApplicationReference = $"REG-{existingRequest.RegistrationRequestId}",
                            ReviewedOn = reviewedOn,
                            Remarks = existingRequest.ReviewRemarks ?? string.Empty
                        });
                }
                else
                {
                    _logger.LogWarning(
                        "Registration rejection email skipped because applicant email is missing. RequestId={RequestId}",
                        existingRequest.RegistrationRequestId);
                }

                // 10. Commit rejection and outbox record together.
                await transaction.CommitAsync();

                _response.IsSuccess = true;
                _response.Message =
                    "Registration rejected successfully.";

                _response.Result =
                    new
                    {
                        RegistrationRequestId =
                            existingRequest.RegistrationRequestId,

                        Status =
                            Enums.RegistrationRequestStatus.Rejected
                    };

                return _response;
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();

                _response.IsSuccess = false;
                _response.Message =
                    "Registration rejection failed." + ex.Message;



                return _response;
            }
        }

        public async Task<ResponseDto> GetPendingRegistrationsAsync()
        {
            try
            {
                var requests = await _db.Tbl_RegistrationRequest
                    .AsNoTracking()
                    .Where(x =>
                        x.RequestStatus ==
                        Enums.RegistrationRequestStatus.Pending)
                    .OrderBy(x => x.SubmittedAtUtc)
                    .Select(x => new PendingRegistrationDto
                    {
                        RegistrationRequestId = x.RegistrationRequestId,
                        RequestedUserName = x.RequestedUserName,
                        RequestedDisplayName = x.RequestedDisplayName,
                        RequestedDesignation = x.RequestedDesignation,
                        RequestedEmail = x.RequestedEmail,
                        RequestedMobile = x.RequestedMobile,
                        RequestedDeskPhone = x.RequestedDeskPhone,
                        RequestedDepartmentId = x.RequestedDepartmentId,
                        SubmittedAtUtc = x.SubmittedAtUtc
                    })
                    .ToListAsync();

                return new ResponseDto
                {
                    IsSuccess = true,
                    Message = "Pending registrations retrieved successfully.",
                    Result = requests
                };
            }
            catch
            {
                return new ResponseDto
                {
                    IsSuccess = false,
                    Message = "Unable to retrieve pending registrations."
                };
            }
        }
        
        public async Task<ResponseDto> GetRegistrationLookupsAsync()
        {
            try
            {
                // 1. Read existing Identity roles from the database.
                var existingRoles = await _roleManager.Roles
                    .ToListAsync();

                // 2. Create permitted roles that are missing.
                foreach (var roleName in AllowedRegistrationRoles)
                {
                    var exists = existingRoles.Any(role =>
                        string.Equals(
                            role.Name,
                            roleName,
                            StringComparison.OrdinalIgnoreCase));

                    if (exists)
                        continue;

                    var createResult = await _roleManager.CreateAsync(
                        new IdentityRole(roleName));

                    if (!createResult.Succeeded)
                    {
                        // Account for a concurrent request creating the role.
                        if (!await _roleManager.RoleExistsAsync(roleName))
                        {
                            throw new InvalidOperationException(
                                $"Could not create role '{roleName}': " +
                                string.Join(
                                    "; ",
                                    createResult.Errors.Select(
                                        error => error.Description)));
                        }
                    }
                }

                // 3. Retrieve roles again after synchronization.
                existingRoles = await _roleManager.Roles.ToListAsync();

                // 4. Return only permitted roles.
                var roleOptions = AllowedRegistrationRoles
                    .Where(allowedName => existingRoles.Any(role =>
                        string.Equals(
                            role.Name,
                            allowedName,
                            StringComparison.OrdinalIgnoreCase)))
                    .Select(roleName => new RoleOptionDto
                    {
                        RoleName = roleName,
                        DisplayName = roleName
                    })
                    .ToList();

                // 5. Return active departments.
                var departments = await _db.Tbl_Department
                    .AsNoTracking()
                    .Where(department => department.IsActive)
                    .OrderBy(department => department.DepartmentName)
                    .Select(department => new DepartmentOptionDto
                    {
                        DepartmentId = department.DepartmentId,
                        DepartmentCode = department.DepartmentCode,
                        DepartmentName = department.DepartmentName
                    })
                    .ToListAsync();

                return new ResponseDto
                {
                    IsSuccess = true,
                    Message = "Registration lookup data retrieved successfully.",
                    Result = new RegistrationLookupsDto
                    {
                        Departments = departments,
                        Roles = roleOptions
                    }
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Failed to retrieve registration lookup data.");

                return new ResponseDto
                {
                    IsSuccess = false,
                    Message = "Unable to retrieve registration lookup data."
                };
            }
        }

        public async Task<ResponseDto> GetDepartmentsAsync()
        {
            var response = new ResponseDto();

            try
            {
                var departments = await _db.Tbl_Department
                    .AsNoTracking()
                    .OrderBy(d => d.DepartmentName)
                    .Select(d => new DepartmentDto
                    {
                        DepartmentId = d.DepartmentId,
                        DepartmentCode = d.DepartmentCode,
                        DepartmentName = d.DepartmentName,
                        IsActive = d.IsActive,
                        CreatedAtUtc = d.CreatedAtUtc,
                        UpdatedAtUtc = d.UpdatedAtUtc
                    })
                    .ToListAsync();

                response.IsSuccess = true;
                response.Result = departments;
                response.Message = "Departments retrieved successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to retrieve departments.");
                response.IsSuccess = false;
                response.Message = "Unable to retrieve departments.";
            }

            return response;
        }

        public async Task<ResponseDto> CreateDepartmentAsync(DepartmentUpsertDto request)
        {
            var response = new ResponseDto();

            if (request == null ||
                string.IsNullOrWhiteSpace(request.DepartmentCode) ||
                string.IsNullOrWhiteSpace(request.DepartmentName))
            {
                response.IsSuccess = false;
                response.Message = "Department code and name are required.";
                return response;
            }

            var code = request.DepartmentCode.Trim().ToUpperInvariant();
            var name = request.DepartmentName.Trim();

            try
            {
                var exists = await _db.Tbl_Department.AnyAsync(d =>
                    d.DepartmentCode.ToUpper() == code);

                if (exists)
                {
                    response.IsSuccess = false;
                    response.Message = "This department code already exists.";
                    return response;
                }

                var department = new Department
                {
                    DepartmentCode = code,
                    DepartmentName = name,
                    IsActive = true,
                    CreatedAtUtc = DateTime.UtcNow
                };

                await _db.Tbl_Department.AddAsync(department);
                await _db.SaveChangesAsync();

                response.IsSuccess = true;
                response.Message = "Department created successfully.";
                response.Result = new DepartmentDto
                {
                    DepartmentId = department.DepartmentId,
                    DepartmentCode = department.DepartmentCode,
                    DepartmentName = department.DepartmentName,
                    IsActive = department.IsActive,
                    CreatedAtUtc = department.CreatedAtUtc,
                    UpdatedAtUtc = department.UpdatedAtUtc
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to create department.");
                response.IsSuccess = false;
                response.Message = "Unable to create department.";
            }

            return response;
        }

        public async Task<ResponseDto> UpdateDepartmentAsync(int departmentId, DepartmentUpsertDto request)
        {
            var response = new ResponseDto();

            if (request == null ||
                string.IsNullOrWhiteSpace(request.DepartmentCode) ||
                string.IsNullOrWhiteSpace(request.DepartmentName))
            {
                response.IsSuccess = false;
                response.Message = "Department code and name are required.";
                return response;
            }

            var code = request.DepartmentCode.Trim().ToUpperInvariant();
            var name = request.DepartmentName.Trim();

            try
            {
                var department = await _db.Tbl_Department
                    .FirstOrDefaultAsync(d => d.DepartmentId == departmentId);

                if (department == null)
                {
                    response.IsSuccess = false;
                    response.Message = "Department not found.";
                    return response;
                }

                var duplicateCode = await _db.Tbl_Department.AnyAsync(d =>
                    d.DepartmentId != departmentId &&
                    d.DepartmentCode.ToUpper() == code);

                if (duplicateCode)
                {
                    response.IsSuccess = false;
                    response.Message = "This department code already exists.";
                    return response;
                }

                department.DepartmentCode = code;
                department.DepartmentName = name;
                department.UpdatedAtUtc = DateTime.UtcNow;

                await _db.SaveChangesAsync();

                response.IsSuccess = true;
                response.Message = "Department updated successfully.";
                response.Result = new DepartmentDto
                {
                    DepartmentId = department.DepartmentId,
                    DepartmentCode = department.DepartmentCode,
                    DepartmentName = department.DepartmentName,
                    IsActive = department.IsActive,
                    CreatedAtUtc = department.CreatedAtUtc,
                    UpdatedAtUtc = department.UpdatedAtUtc
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Failed to update department {DepartmentId}.",
                    departmentId);

                response.IsSuccess = false;
                response.Message = "Unable to update department.";
            }

            return response;
        }

        public async Task<ResponseDto> SetDepartmentStatusAsync(int departmentId, DepartmentStatusDto request)
        {
            var response = new ResponseDto();

            try
            {
                var department = await _db.Tbl_Department
                    .FirstOrDefaultAsync(d => d.DepartmentId == departmentId);

                if (department == null)
                {
                    response.IsSuccess = false;
                    response.Message = "Department not found.";
                    return response;
                }

                if (!request.IsActive && department.IsActive)
                {
                    var hasActiveUsers = await _db.Tbl_UserProfile
                        .AnyAsync(p =>
                            p.DepartmentId == departmentId &&
                            p.IsActive);

                    if (hasActiveUsers)
                    {
                        response.IsSuccess = false;
                        response.Message =
                            "This department has active users. Reassign those users before deactivating it.";
                        return response;
                    }

                    var hasPendingRegistrations =
                        await _db.Tbl_RegistrationRequest.AnyAsync(r =>
                            r.RequestedDepartmentId == departmentId &&
                            r.RequestStatus ==
                                Enums.RegistrationRequestStatus.Pending);

                    if (hasPendingRegistrations)
                    {
                        response.IsSuccess = false;
                        response.Message =
                            "This department has pending registration requests. Resolve those requests before deactivating it.";
                        return response;
                    }
                }

                department.IsActive = request.IsActive;
                department.UpdatedAtUtc = DateTime.UtcNow;

                var result = await _db.SaveChangesAsync();

                response.IsSuccess = true;
                response.Message = request.IsActive
                    ? "Department activated successfully."
                    : "Department deactivated successfully.";

                response.Result = new DepartmentDto
                {
                    DepartmentId = department.DepartmentId,
                    DepartmentCode = department.DepartmentCode,
                    DepartmentName = department.DepartmentName,
                    IsActive = department.IsActive,
                    CreatedAtUtc = department.CreatedAtUtc,
                    UpdatedAtUtc = department.UpdatedAtUtc
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Failed to change department status for {DepartmentId}.",
                    departmentId);

                response.IsSuccess = false;
                response.Message = "Unable to change department status.";
            }

            return response;
        }

        public async Task<bool> AssignRole(string username, string roleName)
        {
            if (string.IsNullOrWhiteSpace(username) ||
                string.IsNullOrWhiteSpace(roleName))
            {
                return false;
            }

            if (string.Equals(
                roleName,
                "Admin",
                StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var user = await _userManager.FindByNameAsync(username.Trim());

            if (user == null)
            {
                return false;
            }

            // Ensure the role exists.
            var role = await _roleManager.FindByNameAsync(roleName);

            if (role == null)
            {
                var roleResult = await _roleManager.CreateAsync(
                    new IdentityRole(roleName));

                if (!roleResult.Succeeded)
                {
                    // Recheck in case another request created it concurrently.
                    role = await _roleManager.FindByNameAsync(roleName);

                    if (role == null)
                    {
                        throw new InvalidOperationException(
                            "Unable to create role '" + roleName + "': " +
                            string.Join("; ",
                                roleResult.Errors.Select(x => x.Description)));
                    }
                }
            }

            // Idempotency: do not add a role the user already has.
            if (await _userManager.IsInRoleAsync(user, roleName))
            {
                return true;
            }

            var assignmentResult = await _userManager.AddToRoleAsync(
                user,
                roleName);

            if (!assignmentResult.Succeeded)
            {
                // A concurrent request may have assigned it.
                if (await _userManager.IsInRoleAsync(user, roleName))
                {
                    return true;
                }

                throw new InvalidOperationException(
                    "Unable to assign role '" + roleName + "': " +
                    string.Join("; ",
                        assignmentResult.Errors.Select(x => x.Description)));
            }

            return true;
        }

        public async Task<bool> RevokeRole(string username, string roleName)
        {
            if (string.IsNullOrWhiteSpace(username) ||
                string.IsNullOrWhiteSpace(roleName))
            {
                return false;
            }

            if (string.Equals(
                roleName,
                "Admin",
                StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var user = await _userManager.FindByNameAsync(username.Trim());

            if (user == null)
            {
                return false;
            }

            // Idempotency: a missing role assignment is already revoked.
            if (!await _userManager.IsInRoleAsync(user, roleName))
            {
                return true;
            }

            var revokeResult = await _userManager.RemoveFromRoleAsync(
                user,
                roleName);

            if (!revokeResult.Succeeded)
            {
                // Recheck in case another request already removed it.
                if (!await _userManager.IsInRoleAsync(user, roleName))
                {
                    return true;
                }

                throw new InvalidOperationException(
                    "Unable to revoke role '" + roleName + "': " +
                    string.Join("; ",
                        revokeResult.Errors.Select(x => x.Description)));
            }

            return true;
        }

        public ResponseDto GetRole(string userid)
        {
            var user = _db.ApplicationUsers.FirstOrDefault(u => u.Id == userid);
            if (user != null)
            {
                try
                {
                    var roleList = _userManager.GetRolesAsync(user).GetAwaiter().GetResult();
                    _response.Result = roleList;
                }
                catch (Exception ex)
                {
                    _response.IsSuccess = false;
                    _response.Message = ex.Message;
                }

            }
            else
            {
                _response.IsSuccess = false;
                _response.Message = "No user found!!!";
            }
            return _response;
        }

        public async Task<ResponseDto> ChangePassword(PasswordChangeDto model)
        {
            if (model == null ||
                string.IsNullOrWhiteSpace(model.UserID))
            {
                _response.IsSuccess = false;
                _response.Message = "Invalid password change request.";
                return _response;
            }

            await using var transaction =
                await _db.Database.BeginTransactionAsync();

            try
            {
                var user =
                    await _userManager.FindByIdAsync(model.UserID);

                if (user == null)
                {
                    await transaction.RollbackAsync();

                    _response.IsSuccess = false;
                    _response.Message = "No user found!!!";

                    return _response;
                }

                var result =
                    await _userManager.ChangePasswordAsync(
                        user,
                        model.OldPassword,
                        model.NewPassword);

                if (!result.Succeeded)
                {
                    await transaction.RollbackAsync();

                    _response.IsSuccess = false;
                    _response.Message =
                        result.Errors.FirstOrDefault()?.Description
                        ?? "Password change failed.";

                    return _response;
                }

                // Enqueue notification within the Identity transaction.
                if (!string.IsNullOrWhiteSpace(user.Email))
                {
                    await _emailNotificationService.EnqueueAsync(
                        EmailEventTypes.PasswordChanged,
                        user.Email,
                        new PasswordChangedEmailPayloadDto
                        {
                            UserName =
                                user.UserName ?? user.Email,
                            ChangedOn = DateTime.UtcNow.ToString(
                                "yyyy-MM-dd HH:mm 'UTC'")
                        });
                }
                else
                {
                    _logger.LogWarning(
                        "Password changed but notification was skipped because user email is missing. UserId={UserId}",
                        user.Id);
                }

                await transaction.CommitAsync();

                _response.IsSuccess = true;
                _response.Message = "Password Changed Successfully.";
                _response.Result = null;
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();

                _logger.LogError(
                    ex,
                    "Password change operation failed. UserId={UserId}",
                    model.UserID);

                _response.IsSuccess = false;
                _response.Message = "Password change failed.";
            }

            return _response;
        }

        public async Task<ResponseDto> ForgotPasswordAsync(PasswordResetRequestDto request)
        {
            _response.Result = null;

            // ---------------------------------------------------------
            // 1. Validate request
            // ---------------------------------------------------------

            if (request == null ||
                string.IsNullOrWhiteSpace(request.Email))
            {
                _response.IsSuccess = false;
                _response.Message = "Please enter your registered email address.";

                _response.Result = new
                {
                    Status = PasswordResetStatus.InvalidRequest
                };

                return _response;
            }

            var email = request.Email.Trim().ToLowerInvariant();

            if (email.Length > 256 ||
                !new System.ComponentModel.DataAnnotations.EmailAddressAttribute()
                    .IsValid(email))
            {
                _response.IsSuccess = false;
                _response.Message = "Please enter a valid email address.";

                _response.Result = new
                {
                    Status = PasswordResetStatus.InvalidRequest
                };

                return _response;
            }

            try
            {
                // ---------------------------------------------------------
                // 2. Find Identity user
                // ---------------------------------------------------------

                var user = await _userManager.FindByEmailAsync(email);

                if (user == null)
                {
                    // Check whether registration is still pending.
                    var pendingRegistration =
                        await _db.Tbl_RegistrationRequest
                            .AsNoTracking()
                            .Where(x =>
                                x.RequestedEmail.ToLower() == email &&
                                x.RequestStatus ==
                                    RegistrationRequestStatus.Pending)
                            .OrderByDescending(x => x.SubmittedAtUtc)
                            .FirstOrDefaultAsync();

                    if (pendingRegistration != null)
                    {
                        _response.IsSuccess = false;
                        _response.Message =
                            "Your CONVENE registration is pending approval. " +
                            "Please contact the CONVENE Administrator for assistance.";

                        _response.Result = new
                        {
                            Status = PasswordResetStatus.RegistrationPending
                        };

                        return _response;
                    }

                    _response.IsSuccess = false;
                    _response.Message =
                        "We could not find an account associated with this email address. " +
                        "Please verify your email address or contact the CONVENE Administrator.";

                    _response.Result = new
                    {
                        Status = PasswordResetStatus.UserNotFound
                    };

                    return _response;
                }

                // ---------------------------------------------------------
                // 3. Check Identity account lockout
                // ---------------------------------------------------------

                if (user.LockoutEnabled &&
                    user.LockoutEnd.HasValue &&
                    user.LockoutEnd.Value > DateTimeOffset.UtcNow)
                {
                    _response.IsSuccess = false;
                    _response.Message =
                        "Your CONVENE account is currently locked. " +
                        "Please contact the CONVENE Administrator.";

                    _response.Result = new
                    {
                        Status = PasswordResetStatus.AccountLocked
                    };

                    return _response;
                }

                // ---------------------------------------------------------
                // 4. Serialize concurrent requests for this user
                // ---------------------------------------------------------

                await using var transaction =
                    await _db.Database.BeginTransactionAsync(
                        System.Data.IsolationLevel.Serializable);

                try
                {
                    await AcquirePasswordResetLockAsync(user.Id);

                    // ---------------------------------------------------------
                    // 5. Check application profile
                    // ---------------------------------------------------------

                    var profile = await _db.Tbl_UserProfile
                        .AsNoTracking()
                        .FirstOrDefaultAsync(x =>
                            x.UserId == user.Id &&
                            x.EmailAddress == email);

                    if (profile == null)
                    {
                        await transaction.RollbackAsync();

                        _response.IsSuccess = false;
                        _response.Message =
                            "Your CONVENE user profile could not be located. " +
                            "Please contact the CONVENE Administrator.";

                        _response.Result = new
                        {
                            Status = PasswordResetStatus.UserInactive
                        };

                        return _response;
                    }

                    if (!profile.IsActive)
                    {
                        await transaction.RollbackAsync();

                        _response.IsSuccess = false;
                        _response.Message =
                            "Your CONVENE account is currently inactive. " +
                            "Please contact the CONVENE Administrator.";

                        _response.Result = new
                        {
                            Status = PasswordResetStatus.UserInactive
                        };

                        return _response;
                    }

                    // ---------------------------------------------------------
                    // 6. Check department status
                    // ---------------------------------------------------------

                    if (!profile.DepartmentId.HasValue)
                    {
                        await transaction.RollbackAsync();

                        _response.IsSuccess = false;
                        _response.Message =
                            "Your account is not associated with an active department. " +
                            "Please contact the CONVENE Administrator.";

                        _response.Result = new
                        {
                            Status = PasswordResetStatus.DepartmentInactive
                        };

                        return _response;
                    }

                    var department = await _db.Tbl_Department
                        .AsNoTracking()
                        .FirstOrDefaultAsync(x =>
                            x.DepartmentId == profile.DepartmentId.Value);

                    if (department == null || !department.IsActive)
                    {
                        await transaction.RollbackAsync();

                        _response.IsSuccess = false;
                        _response.Message =
                            "Your department is currently inactive. " +
                            "Please contact the CONVENE Administrator.";

                        _response.Result = new
                        {
                            Status = PasswordResetStatus.DepartmentInactive
                        };

                        return _response;
                    }

                    // ---------------------------------------------------------
                    // 7. Check OTP request limits
                    // ---------------------------------------------------------

                    var nowUtc = DateTime.UtcNow;

                    // Maximum five requests in the previous hour.
                    var oneHourAgoUtc = nowUtc.AddHours(-1);

                    var otpRequestCount =
                        await _db.Tbl_PasswordReset
                            .AsNoTracking()
                            .CountAsync(x =>
                                x.UserId == user.Id &&
                                x.CreatedAtUtc >= oneHourAgoUtc);

                    if (otpRequestCount >= 5)
                    {
                        await transaction.RollbackAsync();

                        _response.IsSuccess = false;
                        _response.Message =
                            "You have reached the password reset request limit. " +
                            "Please try again later or contact the CONVENE Administrator.";

                        _response.Result = new
                        {
                            Status = PasswordResetStatus.RateLimitExceeded,
                            RetryAfterMinutes = 60
                        };

                        return _response;
                    }

                    // Minimum 60 seconds between OTP requests.
                    var cooldownFromUtc = nowUtc.AddSeconds(-60);

                    var recentRequest =
                        await _db.Tbl_PasswordReset
                            .AsNoTracking()
                            .Where(x =>
                                x.UserId == user.Id &&
                                x.CreatedAtUtc >= cooldownFromUtc)
                            .OrderByDescending(x => x.CreatedAtUtc)
                            .FirstOrDefaultAsync();

                    if (recentRequest != null)
                    {
                        await transaction.RollbackAsync();

                        var retryAfterSeconds = Math.Max(
                            1,
                            (int)Math.Ceiling(
                                60 - (nowUtc - recentRequest.CreatedAtUtc)
                                    .TotalSeconds));

                        _response.IsSuccess = false;
                        _response.Message =
                            $"An OTP was recently requested. " +
                            $"Please wait {retryAfterSeconds} seconds before trying again.";

                        _response.Result = new
                        {
                            Status = PasswordResetStatus.OtpCooldown,
                            RetryAfterSeconds = retryAfterSeconds
                        };

                        return _response;
                    }

                    // ---------------------------------------------------------
                    // 8. Generate OTP
                    // ---------------------------------------------------------

                    var otp = _otpService.GenerateOtp();

                    var otpHash = _otpService.HashOtp(otp);

                    const int otpValidityMinutes = 5;

                    var passwordReset = new PasswordReset
                    {
                        UserId = user.Id,

                        EmailAddress = email,

                        OtpHash = otpHash,

                        OtpExpiresAtUtc =
                            nowUtc.AddMinutes(otpValidityMinutes),

                        OtpAttemptCount = 0,

                        OtpMaxAttempts = 5,

                        CreatedAtUtc = nowUtc,

                        RequestedIpAddress = request.IpAddress
                    };

                    await _db.Tbl_PasswordReset.AddAsync(passwordReset);

                    // ---------------------------------------------------------
                    // 9. Queue OTP email
                    // ---------------------------------------------------------

                    var emailPayload =
                        new PasswordResetOtpEmailPayloadDto
                        {
                            Otp = otp,
                            ValidityMinutes = otpValidityMinutes,
                            UserName = email.Substring(0, email.IndexOf('@'))
                        };

                    var outbox = await _emailNotificationService.EnqueueAsync(
                        eventType: EmailEventTypes.PasswordResetOtp,
                        toEmail: email,
                        payload: emailPayload,
                        subject: "CONVENE - Password Reset OTP");

                    // ---------------------------------------------------------
                    // 10. Commit OTP and email queue atomically
                    // ---------------------------------------------------------

                    await transaction.CommitAsync();

                    _response.IsSuccess = true;

                    _response.Message =
                        "Your password reset OTP has been queued for email delivery. " +
                        "It is valid for 5 minutes. Please check your inbox.";

                    _response.Result = new
                    {
                        Status = PasswordResetStatus.OtpQueued,
                        ExpiresInMinutes = otpValidityMinutes
                    };

                    _logger.LogInformation(
                        "Password reset OTP queued. " +
                        "UserId={UserId}, OutboxId={OutboxId}",
                        user.Id,
                        outbox.EmailNotificationOutboxId);

                    return _response;
                }
                catch (Exception ex)
                {
                    try
                    {
                        await transaction.RollbackAsync();
                    }
                    catch (Exception rollbackException)
                    {
                        _logger.LogError(
                            rollbackException,
                            "Password reset transaction rollback failed.");
                    }

                    _logger.LogError(
                        ex,
                        "Unable to queue password reset OTP for user {UserId}.",
                        user.Id);

                    _response.IsSuccess = false;

                    _response.Message =
                        "We could not process your password reset request at this time. " +
                        "Please try again later or contact the CONVENE Administrator.";

                    _response.Result = new
                    {
                        Status = PasswordResetStatus.EmailQueueFailed
                    };

                    return _response;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Unexpected error in ForgotPasswordAsync.");

                _response.IsSuccess = false;

                _response.Message =
                    "An unexpected error occurred while processing your request. " +
                    "Please try again later or contact the CONVENE Administrator.";

                _response.Result = new
                {
                    Status = PasswordResetStatus.EmailQueueFailed
                };

                return _response;
            }
        }

        public async Task<ResponseDto> VerifyPasswordResetOtpAsync(PasswordResetVerifyOtpDto request)
        {
            if (request == null ||
                string.IsNullOrWhiteSpace(request.Email) ||
                string.IsNullOrWhiteSpace(request.Otp))
            {
                _response.IsSuccess = false;
                _response.Message =
                    "Email address and OTP are required.";

                return _response;
            }

            var email = request.Email
                .Trim()
                .ToLowerInvariant();

            var user = await _userManager.FindByEmailAsync(email);

            if (user == null)
            {
                _response.IsSuccess = false;
                _response.Message = "Invalid or expired OTP.";

                return _response;
            }


            var otp = request.Otp.Trim();

            if (otp.Length != 6 ||
                !otp.All(char.IsDigit))
            {
                _response.IsSuccess = false;
                _response.Message =
                    "Invalid OTP.";

                return _response;
            }

            await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            await AcquirePasswordResetLockAsync(user.Id);

            var resetRequest =
                await _db.Tbl_PasswordReset
                    .OrderByDescending(x => x.CreatedAtUtc)
                    .FirstOrDefaultAsync(x =>
                        x.EmailAddress == email &&
                        x.ConsumedAtUtc == null);

            if (resetRequest == null)
            {
                await transaction.RollbackAsync();
                _response.IsSuccess = false;
                _response.Message =
                    "Invalid or expired OTP.";

                return _response;
            }

            

            if (resetRequest.OtpVerifiedAtUtc != null)
            {
                await transaction.RollbackAsync();
                _response.IsSuccess = false;
                _response.Message =
                    "OTP has already been verified.";

                return _response;
            }

            if (resetRequest.OtpExpiresAtUtc <= DateTime.UtcNow)
            {
                await transaction.RollbackAsync();
                _response.IsSuccess = false;
                _response.Message =
                    "OTP has expired.";

                return _response;
            }

            if (resetRequest.OtpAttemptCount >=
                resetRequest.OtpMaxAttempts)
            {
                await transaction.RollbackAsync();
                _response.IsSuccess = false;
                _response.Message =
                    "Maximum OTP attempts exceeded.";

                return _response;
            }

            // ---------------------------------------------------------
            // Increment attempt BEFORE comparison
            // ---------------------------------------------------------

            resetRequest.OtpAttemptCount++;

            var suppliedHash =
                _otpService.HashOtp(otp);

            if (!string.Equals(
                    suppliedHash,
                    resetRequest.OtpHash,
                    StringComparison.OrdinalIgnoreCase))
            {
                await _db.SaveChangesAsync();

                await transaction.CommitAsync();

                _response.IsSuccess = false;
                _response.Message =
                    "Invalid or expired OTP.";

                return _response;
            }

            // ---------------------------------------------------------
            // OTP correct
            // ---------------------------------------------------------

            resetRequest.OtpVerifiedAtUtc =
                DateTime.UtcNow;

            resetRequest.VerifiedIpAddress =
                request.IpAddress;

            var resetToken =
                _passwordResetTokenService.GenerateToken();

            resetRequest.ResetTokenHash =
                _passwordResetTokenService
                    .HashToken(resetToken);

            resetRequest.ResetTokenExpiresAtUtc =
                DateTime.UtcNow.AddMinutes(10);

            await _db.SaveChangesAsync();

            await transaction.CommitAsync();

            _response.IsSuccess = true;
            _response.Message =
                "OTP verified successfully.";

            _response.Result = new
            {
                ResetToken = resetToken
            };

            return _response;
        }

        public async Task<ResponseDto> ResetPasswordAsync(PasswordResetCompleteDto request)
        {
            if (request == null ||
                string.IsNullOrWhiteSpace(request.ResetToken) ||
                string.IsNullOrWhiteSpace(request.NewPassword) ||
                string.IsNullOrWhiteSpace(request.ConfirmPassword))
            {
                _response.IsSuccess = false;
                _response.Message =
                    "All password reset fields are required.";

                return _response;
            }

            if (request.NewPassword !=
                request.ConfirmPassword)
            {
                _response.IsSuccess = false;
                _response.Message =
                    "Passwords do not match.";

                return _response;
            }

            var tokenHash =
                _passwordResetTokenService
                    .HashToken(request.ResetToken);

            await using var transaction =  await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);

            var resetRequest =
                await _db.Tbl_PasswordReset
                    .FirstOrDefaultAsync(x =>
                        x.ResetTokenHash == tokenHash);

            if (resetRequest == null)
            {
                await transaction.RollbackAsync();

                _response.IsSuccess = false;
                _response.Message =
                    "Invalid or expired reset token.";

                return _response;
            }

            await AcquirePasswordResetLockAsync(
                resetRequest.UserId);

            // Re-read after acquiring the per-user lock.
            // This guarantees that a concurrent reset operation
            // cannot consume the token between the initial lookup
            // and the protected validation.
            resetRequest =
                await _db.Tbl_PasswordReset
                    .FirstOrDefaultAsync(x =>
                        x.ResetTokenHash == tokenHash);

            if (resetRequest == null ||
                resetRequest.ConsumedAtUtc != null)
            {
                await transaction.RollbackAsync();

                _response.IsSuccess = false;
                _response.Message =
                    "Invalid or expired reset token.";

                return _response;
            }

            if (resetRequest.OtpVerifiedAtUtc == null)
            {
                await transaction.RollbackAsync();
                _response.IsSuccess = false;
                _response.Message =
                    "OTP verification is required.";

                return _response;
            }

            if (resetRequest.ResetTokenExpiresAtUtc == null ||
                resetRequest.ResetTokenExpiresAtUtc <= DateTime.UtcNow)
            {
                await transaction.RollbackAsync();
                _response.IsSuccess = false;
                _response.Message =
                    "Invalid or expired reset token.";

                return _response;
            }

            var user =
                await _userManager.FindByIdAsync(
                    resetRequest.UserId);

            if (user == null)
            {
                await transaction.RollbackAsync();
                _response.IsSuccess = false;
                _response.Message =
                    "Password reset could not be completed.";

                return _response;
            }

            // ---------------------------------------------------------
            // Generate ASP.NET Identity password-reset token
            // ---------------------------------------------------------

            var identityResetToken =
                await _userManager.GeneratePasswordResetTokenAsync(user);


            // ---------------------------------------------------------
            // Reset Identity password atomically through Identity
            // ---------------------------------------------------------

            var resetPasswordResult =
                await _userManager.ResetPasswordAsync(
                    user,
                    identityResetToken,
                    request.NewPassword);

            if (!resetPasswordResult.Succeeded)
            {
                await transaction.RollbackAsync();
                _response.IsSuccess = false;

                _response.Message =
                    string.Join(
                        "; ",
                        resetPasswordResult.Errors
                            .Select(x => x.Description));

                return _response;
            }

            // ---------------------------------------------------------
            // Consume reset token
            // ---------------------------------------------------------

            resetRequest.ConsumedAtUtc =
                DateTime.UtcNow;

            resetRequest.ResetIpAddress =
                request.IpAddress;

            await _db.SaveChangesAsync();

            // Queue confirmation after the Identity password reset succeeds.
            if (!string.IsNullOrWhiteSpace(user.Email))
            {
                await _emailNotificationService.EnqueueAsync(
                    EmailEventTypes.PasswordResetSuccess,
                    user.Email,
                    new PasswordResetSuccessEmailPayloadDto
                    {
                        UserName = user.UserName ?? user.Email,
                        ResetOn = DateTime.UtcNow.ToString(
                            "yyyy-MM-dd HH:mm 'UTC'")
                    });
            }
            else
            {
                _logger.LogWarning(
                    "Password reset completed but confirmation email was skipped because user email is missing. UserId={UserId}",
                    user.Id);
            }

            // Commit consumed reset token and notification together.
            await transaction.CommitAsync();

            _response.IsSuccess = true;
            _response.Message =
                "Password has been reset successfully.";

            _response.Result = null;

            return _response;
        }

        public async Task<ResponseDto> UpdateUserData(string userid, string displayName, string phoneNumber)
        {
            var userToUpdate = await _userManager.FindByIdAsync(userid);
            if (userToUpdate != null)
            {
                try
                {

                    userToUpdate.PhoneNumber = phoneNumber;
                    var updateResult = await _userManager.UpdateAsync(userToUpdate);
                    if (updateResult.Succeeded)
                    {
                        var obj = _db.Tbl_UserProfile.First(i => i.UserId == userid);
                        obj.DisplayName = displayName;
                        obj.MobileNumber = phoneNumber;
                        _db.Tbl_UserProfile.Update(obj);
                        _db.SaveChanges();
                    }
                    else
                    {
                        _response.IsSuccess = false;
                        _response.Message = updateResult.Errors.FirstOrDefault().Description;
                    }
                }
                catch (Exception ex)
                {
                    _response.IsSuccess = false;
                    _response.Message = ex.Message;
                }

            }
            else
            {
                _response.IsSuccess = false;
                _response.Message = "No user found!!!";
            }
            return _response;
        }

        private async Task AcquirePasswordResetLockAsync(string userId)
        {
            var resource =
                $"PasswordReset:{userId}";

            await _db.Database.ExecuteSqlRawAsync(
                "EXEC sp_getapplock " +
                "@Resource={0}, " +
                "@LockMode='Exclusive', " +
                "@LockOwner='Transaction', " +
                "@LockTimeout=5000",
                resource);
        }

        public ResponseDto SaveUserSession(UserLoginSessionsDto userLoginSessionsDto)
        {
            try
            {
                UserLoginSessions obj = _mapper.Map<UserLoginSessions>(userLoginSessionsDto);
                _db.Tbl_UserLoginSessions.Add(obj);
                _db.SaveChanges();
                _response.Result = _mapper.Map<UserLoginSessionsDto>(obj);

            }
            catch (Exception ex)
            {
                _response.IsSuccess = false;
                _response.Message = ex.Message;

            }
            return _response;
        }

        public ResponseDto GetUserSession(Guid sessionId)
        {
            var session = _db.Tbl_UserLoginSessions.FirstOrDefault(u => u.SessionID == sessionId);
            if (session != null)
            {
                _response.Result = session;
            }
            else
            {
                _response.IsSuccess = false;
                _response.Message = "No user found!!!";
            }
            return _response;
        }

        public ResponseDto UpdateUserSession(UserLoginSessionsDto userLoginSessionsDto)
        {
            try
            {
                UserLoginSessions obj = _mapper.Map<UserLoginSessions>(userLoginSessionsDto);
                _db.Tbl_UserLoginSessions.Update(obj);
                _db.SaveChanges();
                _response.Result = _mapper.Map<UserLoginSessionsDto>(obj);

            }
            catch (Exception ex)
            {
                _response.IsSuccess = false;
                _response.Message = ex.Message;

            }
            return _response;
        }

        public ResponseDto GetExpiredUserSession(TimeSpan _timeout)
        {
            var expiredSession = _db.Tbl_UserLoginSessions.Where(x => x.LogoutTime == null && x.LastActivity.Add(_timeout) < DateTime.Now).ToList();
            if (expiredSession != null)
            {
                _response.Result = expiredSession;
            }
            else
            {
                _response.IsSuccess = false;
                _response.Message = "No expired session found!!!";
            }
            return _response;
        }

        private static readonly string[] AllowedRegistrationRoles =
        {
            //"ADMIN",
            "SUBADMIN",
            "HALLMANAGER",
            "LOCALUSER",
            "REMOTEUSER"
        };

        private async Task<List<string>> GetAllowedRegistrationRolesAsync()
        {
            // 1. Retrieve roles currently stored in the Identity database.
            var databaseRoles = _roleManager.Roles
                .Select(role => role.Name!)
                .ToList();

            // 2. Create any permitted roles missing from the database.
            foreach (var roleName in AllowedRegistrationRoles)
            {
                if (!databaseRoles.Contains(
                        roleName,
                        StringComparer.OrdinalIgnoreCase))
                {
                    if (!await _roleManager.RoleExistsAsync(roleName))
                    {
                        var result = await _roleManager.CreateAsync(
                            new IdentityRole(roleName));

                        if (!result.Succeeded)
                        {
                            var errors = string.Join(
                                "; ",
                                result.Errors.Select(error => error.Description));

                            throw new InvalidOperationException(
                                $"Unable to create role '{roleName}': {errors}");
                        }
                    }
                }
            }

            // 3. Retrieve the updated database roles.
            databaseRoles = _roleManager.Roles
                .Select(role => role.Name!)
                .ToList();

            // 4. Return only the permitted registration roles.
            return AllowedRegistrationRoles
                .Where(allowedRole => databaseRoles.Contains(
                    allowedRole,
                    StringComparer.OrdinalIgnoreCase))
                .ToList();
        }
    }
}