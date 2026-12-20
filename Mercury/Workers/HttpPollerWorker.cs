namespace Mercury.Workers;

public class HttpPollerWorker(ILogger<HttpPollerWorker> logger): BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation("Polling HTTP endpoint...");

            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        }
    }
}