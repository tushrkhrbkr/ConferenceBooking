namespace ConferenceBooking.Services.FeedbackAPI.Service.IService
{
    public interface ICurrentUserService
    {
        string? UserId { get; }

        string? UserName { get; }

        bool IsAuthenticated { get; }

        bool IsInRole(string role);
    }
}