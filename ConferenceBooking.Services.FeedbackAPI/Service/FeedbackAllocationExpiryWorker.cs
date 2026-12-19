
using ConferenceBooking.Services.FeedbackAPI.Service.IService;

namespace ConferenceBooking.Services.FeedbackAPI.Service
{
    public class FeedbackAllocationExpiryWorker : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<FeedbackAllocationExpiryWorker> _logger;
        private readonly TimeZoneInfo _indiaTimeZone;

        public FeedbackAllocationExpiryWorker(
            IServiceScopeFactory scopeFactory,
            ILogger<FeedbackAllocationExpiryWorker> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;

            try
            {
                _indiaTimeZone =
                    TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");
            }
            catch (TimeZoneNotFoundException)
            {
                _indiaTimeZone =
                    TimeZoneInfo.FindSystemTimeZoneById("India Standard Time");
            }
        }

        protected override async Task ExecuteAsync(
            CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var nowUtc = DateTime.UtcNow;

                var nowIndia = TimeZoneInfo.ConvertTimeFromUtc(
                    nowUtc,
                    _indiaTimeZone);

                var nextRunIndia = nowIndia.Date.AddDays(1)
                    .AddHours(0)
                    .AddMinutes(15);

                var nextRunUtc = TimeZoneInfo.ConvertTimeToUtc(
                    nextRunIndia,
                    _indiaTimeZone);

                var delay = nextRunUtc - nowUtc;

                _logger.LogInformation(
                    "Next Feedback allocation expiry run scheduled at {NextRunIndia} IST.",
                    nextRunIndia);

                try
                {
                    await Task.Delay(delay, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                if (stoppingToken.IsCancellationRequested)
                    break;

                try
                {
                    using var scope = _scopeFactory.CreateScope();

                    var allocationService = scope.ServiceProvider
                        .GetRequiredService<IFeedbackMonitorAllocationService>();

                    var result =
                        await allocationService.ExpireDueAllocationsAsync();

                    if (!result.IsSuccess)
                    {
                        _logger.LogError(
                            "Feedback allocation expiry failed: {Message}",
                            result.Message);
                    }
                    else
                    {
                        _logger.LogInformation(
                            "Feedback allocation expiry completed successfully.");
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Feedback allocation expiry worker encountered an error.");
                }
            }
        }
    }
}
