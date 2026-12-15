namespace _bk12.Services.Payment
{
    public sealed class PaymentVerificationBackgroundService : BackgroundService
    {
        private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(5);
        private readonly PaymentVerificationQueue _queue;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<PaymentVerificationBackgroundService> _logger;

        public PaymentVerificationBackgroundService(
            PaymentVerificationQueue queue,
            IServiceScopeFactory scopeFactory,
            ILogger<PaymentVerificationBackgroundService> logger)
        {
            _queue = queue;
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await foreach (PaymentVerificationJob job in _queue.ReadAllAsync(stoppingToken))
            {

                _ = Task.Run(() => VerifyUntilFinishedAsync(job, stoppingToken), CancellationToken.None)
                    .ContinueWith(
                        task =>
                        {
                            if (task.IsFaulted)
                            {
                                _logger.LogError(task.Exception, "Background payment verification failed for sale {SaleId}.", job.SaleId);
                            }

                            _queue.Complete(job.SaleId);
                        },
                        CancellationToken.None,
                        TaskContinuationOptions.ExecuteSynchronously,
                        TaskScheduler.Default);
            }
        }

        private async Task VerifyUntilFinishedAsync(PaymentVerificationJob job, CancellationToken stoppingToken)
        {
            try
            {
                while (!stoppingToken.IsCancellationRequested && DateTime.UtcNow < job.ExpiresAtUtc)
                {
                    try
                    {
                        using IServiceScope scope = _scopeFactory.CreateScope();
                        PaymentVerificationService verifier = scope.ServiceProvider
                            .GetRequiredService<PaymentVerificationService>();

                        var result = await verifier.VerifyAsync(job.SaleId, job.UserId);
                        if (!string.Equals(result.Status, "Pending", StringComparison.OrdinalIgnoreCase))
                        {
                            _logger.LogInformation(
                                "Background payment verification ended for sale {SaleId} with status {Status}.",
                                job.SaleId,
                                result.Status);
                            return;
                        }
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                    {
                        return;
                    }
                    catch (Exception exception)
                    {
                        _logger.LogWarning(exception, "Payment check failed for sale {SaleId}; it will be retried.", job.SaleId);
                    }

                    TimeSpan remaining = job.ExpiresAtUtc - DateTime.UtcNow;
                    if (remaining <= TimeSpan.Zero)
                    {
                        break;
                    }

                    await Task.Delay(remaining < CheckInterval ? remaining : CheckInterval, stoppingToken);
                }

                _logger.LogInformation("Background payment verification reached its 3-minute limit for sale {SaleId}.", job.SaleId);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // The application is shutting down.
            }
        }
    }
}
