using ConferenceBooking.Services.FeedbackAPI.Service.IService;

namespace ConferenceBooking.Services.FeedbackAPI.Service
{
    public class FeedbackAllocationExpiryWorker : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<FeedbackAllocationExpiryWorker> _logger;

        public FeedbackAllocationExpiryWorker(
            IServiceScopeFactory scopeFactory,
            ILogger<FeedbackAllocationExpiryWorker> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(
            CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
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
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Feedback allocation expiry worker encountered an error.");
                }

                try
                {
                    await Task.Delay(
                        TimeSpan.FromMinutes(15),
                        stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }
}