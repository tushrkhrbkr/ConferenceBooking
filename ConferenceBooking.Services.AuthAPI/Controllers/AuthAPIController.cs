using AutoMapper;
using ConferenceBooking.Services.AuthAPI.Data;
using ConferenceBooking.Services.AuthAPI.Models;
using ConferenceBooking.Services.AuthAPI.Models.Dto;
using ConferenceBooking.Services.AuthAPI.Service.IService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.Security.Cryptography;
using System.Text;

namespace ConferenceBooking.Services.AuthAPI.Controllers
{
    
    [Route("api/auth")]
    [ApiController]
    public class AuthAPIController : ControllerBase
    {
        private readonly IAuthService _authService;
        private readonly ApplicationDbContext _db;
        protected ResponseDto _response;
        private IMapper _mapper;
        private readonly IConfiguration _configuration;
        public AuthAPIController(IAuthService authService, IMapper mapper, ApplicationDbContext db, IConfiguration configuration)
        {
            _authService = authService;
            _response = new();
            _db = db;
            _mapper= mapper;
            _configuration = configuration;
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegistrationRequestDto model)
        {

            _response = await _authService.RequestRegistration(model);

            return Ok(_response);
        }

        [HttpPost("check-duplicate")]
        public async Task<IActionResult> CheckRegistrationDuplicate([FromBody] RegistrationDuplicateCheckDto model)
        {
            _response = await _authService.CheckRegistrationAsync(model);

            return Ok(_response);
        }


        [Authorize(Roles = "Admin,ADMIN")]
        [HttpPost("approve")]
        public async Task<IActionResult> Approve([FromBody] ApproveRegistrationDto model)
        {

            _response = await _authService.ApproveRegistration(model);

            return Ok(_response);
        }
        [Authorize(Roles = "Admin,ADMIN")]
        [HttpPost("reject")]
        public async Task<IActionResult> Reject([FromBody] RejectRegistrationDto model)
        {

            _response = await _authService.RejectRegistration(model);

            return Ok(_response);
        }

        [Authorize(Roles = "Admin,ADMIN")]
        [HttpGet("registrations/pending")]
        public async Task<IActionResult> GetPendingRegistrations()
        {
            var response =
                await _authService.GetPendingRegistrationsAsync();

            if (!response.IsSuccess)
            {
                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    response);
            }

            return Ok(response);
        }

        [Authorize(Roles = "Admin,ADMIN")]
        [HttpGet("registrations/lookups")]
        public async Task<IActionResult> GetRegistrationLookups()
        {
            var response =
                await _authService.GetRegistrationLookupsAsync();

            if (!response.IsSuccess)
            {
                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    response);
            }

            return Ok(response);
        }

        [AllowAnonymous]
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequestDto model)
        {
            var loginResponse = await _authService.Login(model);

            if (loginResponse.User == null &&
                loginResponse.Token == "pending")
            {
                _response.IsSuccess = false;
                _response.Message =
                    "Your registration is awaiting Admin approval. Please try again after it has been approved.";

                return BadRequest(_response);
            }

            if (loginResponse.User == null &&
                loginResponse.Token == "block")
            {
                _response.IsSuccess = false;
                _response.Message =
                    "Your account is locked. Please contact the Administrator.";

                return BadRequest(_response);
            }

            if (loginResponse.User == null ||
                string.IsNullOrWhiteSpace(loginResponse.Token))
            {
                _response.IsSuccess = false;
                _response.Message =
                    "Username or password is incorrect.";

                return BadRequest(_response);
            }

            _response.IsSuccess = true;
            _response.Result = loginResponse;

            return Ok(_response);
        }

        [Authorize(Roles = "Admin,ADMIN")]
        [HttpPost("AssignRole")]
        public async Task<IActionResult> AssignRole([FromBody] ManageRoleDto model)
        {
            var assignRoleSuccessful = await _authService.AssignRole(model.UserName, model.RoleName);
            if (!assignRoleSuccessful)
            {
                _response.IsSuccess = false;
                _response.Message = "Error Encountered";
                return BadRequest(_response);
            }
            return Ok(_response);
        }

        [Authorize(Roles = "Admin,ADMIN")]
        [HttpPost("RevokeRole")]
        public async Task<IActionResult> RevokeRole([FromBody] ManageRoleDto model)
        {
            var revokRoleSuccessful = await _authService.RevokeRole(model.UserName, model.RoleName);
            if (!revokRoleSuccessful)
            {
                _response.IsSuccess = false;
                _response.Message = "Error Encountered";
                return BadRequest(_response);
            }
            return Ok(_response);
        }

        [AllowAnonymous]
        [HttpGet("GetUserRole/{Uid}")]
        public IActionResult GetUserRole(string Uid)
        {
            var list = _authService.GetRole(Uid);
            if (list.Result == null)
            {
                _response.IsSuccess = false;
                _response.Message = "Error Encountered";
                return BadRequest(_response);
            }
            else
            {
                _response.Result = list.Result;
                return Ok(_response);
            }
        }

        [Authorize]
        [HttpPost("changePassword")]
        public async Task<IActionResult> PasswordChange([FromBody] PasswordChangeDto model)
        {
            var changePpResponse = await _authService.ChangePassword(model);
            if (changePpResponse.Result == null && !changePpResponse.IsSuccess)
            {
                _response.IsSuccess = false;
                _response.Message = changePpResponse.Message;
                return BadRequest(_response);
            }
            _response.Result = changePpResponse.Result;
            return Ok(_response);
        }

        [AllowAnonymous]
        [HttpPost("password/forgot")]
        public async Task<IActionResult> ForgotPassword([FromBody] PasswordResetRequestDto request)
        {
            _response = await _authService.ForgotPasswordAsync(request);
            return Ok(_response);
        }

        [AllowAnonymous]
        [HttpPost("password/verify-otp")]
        public async Task<IActionResult> VerifyPasswordResetOtp([FromBody] PasswordResetVerifyOtpDto request)
        {
            _response = await _authService.VerifyPasswordResetOtpAsync(request);
            return Ok(_response);
        }

        [AllowAnonymous]
        [HttpPost("password/reset")]
        public async Task<IActionResult> ResetPassword([FromBody] PasswordResetCompleteDto request)
        {
            _response = await _authService.ResetPasswordAsync(request);
            return Ok(_response);
        }

        [Authorize]
        [HttpPost("updateuserdata/{userid}/{displayName}/{phoneNumber}")]
        public async Task<IActionResult> UpdateUserData(string userid, string displayName, string phoneNumber)
        {
            var response = await _authService.UpdateUserData(userid, displayName, phoneNumber);
            if (response.Result == null && !response.IsSuccess)
            {
                _response.IsSuccess = false;
                _response.Message = response.Message;
                return BadRequest(_response);
            }
            _response.Result = response.Result;
            return Ok(_response);
        }


        [HttpPost("SaveUserSession")]
        public IActionResult SaveUserSession([FromBody] UserLoginSessionsDto userLoginSessionsDto)
        {
            var saveUserSessionSucessful = _authService.SaveUserSession(userLoginSessionsDto);
            if (saveUserSessionSucessful.Result == null)
            {
                _response.IsSuccess = false;
                _response.Message = "Error Encountered";
                return BadRequest(_response);
            }
            return Ok(_response);
        }

        [HttpGet("GetUserSession/{sessionId}")]
        public IActionResult GetUserSession(Guid sessionId)
        {
            var response = _authService.GetUserSession(sessionId);
            if (response.Result == null)
            {
                _response.IsSuccess = false;
                _response.Message = "Error Encountered";
                return BadRequest(_response);
            }
            else
            {
                _response.Result = response.Result;
                return Ok(_response);
            }
        }

        [HttpPost("UpdateUserSession")]
        public IActionResult UpdateUserSession([FromBody] UserLoginSessionsDto userLoginSessionsDto)
        {
            var saveUserSessionSucessful = _authService.UpdateUserSession(userLoginSessionsDto);
            if (saveUserSessionSucessful.Result == null)
            {
                _response.IsSuccess = false;
                _response.Message = "Error Encountered";
                return BadRequest(_response);
            }
            return Ok(_response);
        }

        [HttpGet("GetExpiredUserSession/{timeSpan}")]
        public IActionResult GetExpiredUserSession(TimeSpan _timeout)
        {
            var response = _authService.GetExpiredUserSession(_timeout);
            if (response.Result == null)
            {
                _response.IsSuccess = false;
                _response.Message = "No expired session";
                return BadRequest(_response);
            }
            else
            {
                _response.Result = response.Result;
                return Ok(_response);
            }
        }

        [Authorize(Roles = "Admin,ADMIN")]
        [HttpGet("departments")]
        public async Task<IActionResult> GetDepartments()
        {
            var response = await _authService.GetDepartmentsAsync();

            if (!response.IsSuccess)
                return StatusCode(500, response);

            return Ok(response);
        }

        [Authorize(Roles = "Admin,ADMIN")]
        [HttpPost("departments")]
        public async Task<IActionResult> CreateDepartment(
            [FromBody] DepartmentUpsertDto request)
        {
            var response = await _authService.CreateDepartmentAsync(request);

            if (!response.IsSuccess)
                return BadRequest(response);

            return Ok(response);
        }

        [Authorize(Roles = "Admin,ADMIN")]
        [HttpPut("departments/{id:int}")]
        public async Task<IActionResult> UpdateDepartment(
            int id,
            [FromBody] DepartmentUpsertDto request)
        {
            var response = await _authService.UpdateDepartmentAsync(id, request);

            if (!response.IsSuccess)
                return BadRequest(response);

            return Ok(response);
        }

        [Authorize(Roles = "Admin,ADMIN")]
        [HttpPut("departments/{id:int}/status")]
        public async Task<IActionResult> SetDepartmentStatus(
            int id,
            [FromBody] DepartmentStatusDto request)
        {
            var response = await _authService.SetDepartmentStatusAsync(id, request);

            if (!response.IsSuccess)
                return BadRequest(response);

            return Ok(response);
        }

        private IActionResult? ValidateInternalServiceRequest(
    out string allowedRole)
        {
            allowedRole = string.Empty;

            var serviceName =
                Request.Headers["X-Internal-Service"].ToString();

            var suppliedKey =
                Request.Headers["X-Internal-Api-Key"].ToString();

            string configurationKey;

            switch (serviceName)
            {
                case "FeedbackAPI":
                    configurationKey =
                        "InternalServiceAuth:FeedbackApiKey";
                    allowedRole = "SubAdminF";
                    break;

                case "ReportAPI":
                    configurationKey =
                        "InternalServiceAuth:ReportApiKey";
                    allowedRole = "SubAdminR";
                    break;

                default:
                    return Unauthorized(new ResponseDto
                    {
                        IsSuccess = false,
                        Message = "Unrecognized internal service."
                    });
            }

            var configuredKey =
                _configuration[configurationKey];

            if (string.IsNullOrWhiteSpace(configuredKey))
            {
                return StatusCode(
                    StatusCodes.Status503ServiceUnavailable,
                    new ResponseDto
                    {
                        IsSuccess = false,
                        Message = "Internal service authentication is not configured."
                    });
            }

            if (string.IsNullOrWhiteSpace(suppliedKey))
            {
                return Unauthorized(new ResponseDto
                {
                    IsSuccess = false,
                    Message = "Internal service credentials are required."
                });
            }

            var expectedBytes =
                Encoding.UTF8.GetBytes(configuredKey);

            var suppliedBytes =
                Encoding.UTF8.GetBytes(suppliedKey);

            if (expectedBytes.Length != suppliedBytes.Length ||
                !CryptographicOperations.FixedTimeEquals(
                    expectedBytes,
                    suppliedBytes))
            {
                return Unauthorized(new ResponseDto
                {
                    IsSuccess = false,
                    Message = "Invalid internal service credentials."
                });
            }

            return null;
        }

        [AllowAnonymous]
        [HttpPost("internal/roles/assign")]
        public async Task<IActionResult> AssignInternalRole(
            [FromBody] InternalRoleRequestDto request)
        {
            var authError =
                ValidateInternalServiceRequest(out var allowedRole);

            if (authError != null)
                return authError;

            if (request == null ||
                string.IsNullOrWhiteSpace(request.UserName) ||
                string.IsNullOrWhiteSpace(request.RoleName))
            {
                return BadRequest(new ResponseDto
                {
                    IsSuccess = false,
                    Message = "Username and role name are required."
                });
            }

            if (!string.Equals(
                request.RoleName.Trim(),
                allowedRole,
                StringComparison.OrdinalIgnoreCase))
            {
                return Forbid();
            }

            try
            {
                var result = await _authService.AssignRole(
                    request.UserName.Trim(),
                    allowedRole);

                if (!result)
                {
                    return NotFound(new ResponseDto
                    {
                        IsSuccess = false,
                        Message = "User not found or role assignment failed."
                    });
                }

                return Ok(new ResponseDto
                {
                    IsSuccess = true,
                    Message = $"{allowedRole} role assigned successfully."
                });
            }
            catch (Exception)
            {
                return StatusCode(500, new ResponseDto
                {
                    IsSuccess = false,
                    Message = "An error occurred while assigning the role."
                });
            }
        }

        [AllowAnonymous]
        [HttpPost("internal/roles/revoke")]
        public async Task<IActionResult> RevokeInternalRole(
            [FromBody] InternalRoleRequestDto request)
        {
            var authError =
                ValidateInternalServiceRequest(out var allowedRole);

            if (authError != null)
                return authError;

            if (request == null ||
                string.IsNullOrWhiteSpace(request.UserName) ||
                string.IsNullOrWhiteSpace(request.RoleName))
            {
                return BadRequest(new ResponseDto
                {
                    IsSuccess = false,
                    Message = "Username and role name are required."
                });
            }

            if (!string.Equals(
                request.RoleName.Trim(),
                allowedRole,
                StringComparison.OrdinalIgnoreCase))
            {
                return Forbid();
            }

            try
            {
                var result = await _authService.RevokeRole(
                    request.UserName.Trim(),
                    allowedRole);

                if (!result)
                {
                    return NotFound(new ResponseDto
                    {
                        IsSuccess = false,
                        Message = "User not found or role revocation failed."
                    });
                }

                return Ok(new ResponseDto
                {
                    IsSuccess = true,
                    Message = $"{allowedRole} role revoked successfully."
                });
            }
            catch (Exception)
            {
                return StatusCode(500, new ResponseDto
                {
                    IsSuccess = false,
                    Message = "An error occurred while revoking the role."
                });
            }
        }

    }
}
