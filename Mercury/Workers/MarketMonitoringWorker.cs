using System.Text.Json;
using System.Net.Http.Json;

namespace Mercury.Workers;

public class MarketMonitoringWorker(ILogger<MarketMonitoringWorker> logger) : BackgroundService
{
    private static readonly HttpClient Client = new();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var slug = "fed-decision-in-january-20260729233815502";

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var market = await GetMarketDataAsync(slug, stoppingToken);
                logger.LogWarning("id: {Id}, title: {Title}", market?.Id, market?.Title);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to fetch market data for {Slug}", slug);
            }

            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        }
    }

    public async Task<MarketEvent?> GetMarketDataAsync(string slug, CancellationToken cancellationToken = default)
    {
        var url = $"https://gamma-api.polymarket.com/events/slug/{slug}";
        return await Client.GetFromJsonAsync<MarketEvent>(url, cancellationToken);
    }

    public record MarketEvent(string Id, string Title);
}