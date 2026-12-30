using LinguaFlow.BLL;

namespace LinguaFlowUI
{
    /// <summary>Checks once an hour whether the automatic monthly invoices are due, and creates them when they are.</summary>
    public class AutomaticInvoiceWorker : BackgroundService
    {
        private static readonly TimeSpan FirstCheck = TimeSpan.FromMinutes(1);
        private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

        private readonly IServiceScopeFactory _scopes;
        private readonly ILogger<AutomaticInvoiceWorker> _logger;

        public AutomaticInvoiceWorker(IServiceScopeFactory scopes, ILogger<AutomaticInvoiceWorker> logger)
        {
            _scopes = scopes;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                await Task.Delay(FirstCheck, stoppingToken);
                using var timer = new PeriodicTimer(Interval);

                do
                {
                    await CheckAsync();
                }
                while (await timer.WaitForNextTickAsync(stoppingToken));
            }
            catch (OperationCanceledException)
            {
                // The application is stopping.
            }
        }

        private async Task CheckAsync()
        {
            try
            {
                using var scope = _scopes.CreateScope();
                var outcome = await scope.ServiceProvider.GetRequiredService<AutomaticInvoiceService>().RunIfDueAsync();
                if (outcome == AutomaticInvoiceOutcome.Ran)
                {
                    _logger.LogInformation("The automatic monthly invoices were created and emailed.");
                }
            }
            catch (Exception ex)
            {
                // A failed check never stops the application; the next hour tries again.
                _logger.LogError(ex, "The automatic monthly invoices failed.");
            }
        }
    }
}
