using Microsoft.AspNetCore.Http;
using System.Security.Claims;
using ConferenceBooking.Services.FeedbackAPI.Services.IService;

namespace ConferenceBooking.Services.FeedbackAPI.Services
{
    public class CurrentUserService : ICurrentUserService
    {
        private readonly IHttpContextAccessor _httpContextAccessor;

        public CurrentUserService(
            IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        private ClaimsPrincipal? User =>
            _httpContextAccessor.HttpContext?.User;

        public bool IsAuthenticated =>
            User?.Identity?.IsAuthenticated ?? false;

        public string? UserId
        {
            get
            {
                if (User == null)
                    return null;

                // JWT "sub" may be mapped to NameIdentifier
                return User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                    ?? User.FindFirst("sub")?.Value;
            }
        }

        public string? UserName
        {
            get
            {
                if (User == null)
                    return null;

                return User.FindFirst(ClaimTypes.Name)?.Value
                    ?? User.FindFirst("name")?.Value
                    ?? User.Identity?.Name;
            }
        }

        public bool IsInRole(string role)
        {
            return User?.IsInRole(role) ?? false;
        }
    }
}