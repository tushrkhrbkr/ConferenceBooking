namespace ConferenceBooking.Services.AuthAPI.Models.Dto
{
    public class SubAdminRoleRequestDto
    {
        public string UserName { get; set; } = string.Empty;
        public string RoleName { get; set; } = string.Empty;
    }
}