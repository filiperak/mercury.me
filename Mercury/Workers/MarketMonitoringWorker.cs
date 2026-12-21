using System.Globalization;
using Mercury.Infrastructure.Telegram.Alerts;
using Mercury.Services;
using Telegram.Bot;
using Telegram.Bot.Exceptions;

namespace Mercury.Workers;

public class MarketMonitoringWorker : BackgroundService
{
    private readonly AlertStore _alertStore;
    private readonly PolymarketClient _polymarket;
    private readonly ITelegramBotClient _bot;
    private readonly ILogger<MarketMonitoringWorker> _logger;

    public MarketMonitoringWorker(AlertStore alertStore, PolymarketClient polymarket, ITelegramBotClient bot, ILogger<MarketMonitoringWorker> logger)
    {
        _alertStore = alertStore;
        _polymarket = polymarket;
        _bot = bot;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var alerts = await _alertStore.GetAllAsync(stoppingToken);
                var alertsBySlug = new Dictionary<string, List<SavedAlert>>();

                foreach (var alert in alerts)
                {
                    if (!alertsBySlug.TryGetValue(alert.Slug, out var slugAlerts))
                    {
                        slugAlerts = new List<SavedAlert>();
                        alertsBySlug.Add(alert.Slug, slugAlerts);
                    }
                    slugAlerts.Add(alert);
                }

                foreach (var entry in alertsBySlug)
                {
                    try
                    {
                        var markets = await _polymarket.GetMarketsAsync(entry.Key, stoppingToken);
                        if (markets is null)
                        {
                            _logger.LogWarning("No Polymarket event found for {Slug}", entry.Key);
                            continue;
                        }

                        foreach (var alert in entry.Value)
                        {
                            await CheckAlertAsync(alert, markets, stoppingToken);
                        }
                    }
                    catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                    {
                        _logger.LogError(exception, "Failed to check alerts for {Slug}", entry.Key);
                    }
                }
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(exception, "Failed to load alerts");
            }

            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        }
    }

    private async Task CheckAlertAsync(SavedAlert alert, IReadOnlyList<MarketOption> markets, CancellationToken cancellationToken)
    {
        MarketOption? market = null;
        foreach (var candidate in markets)
        {
            if (candidate.Id == alert.MarketId)
            {
                market = candidate;
                break;
            }
        }

        if (market is null)
        {
            _logger.LogWarning("Market {MarketId} not found in {Slug}", alert.MarketId, alert.Slug);
            return;
        }

        string text;
        if (market.IsClosed)
        {
            text = $"Market closed, alert removed:\n{market.Title} ({alert.Outcome})";
        }
        else
        {
            var outcomeIndex = -1;
            for (var index = 0; index < market.Outcomes.Count; index++)
            {
                if (market.Outcomes[index] == alert.Outcome)
                {
                    outcomeIndex = index;
                    break;
                }
            }

            if (!market.IsActive || outcomeIndex < 0 || outcomeIndex >= market.Prices.Count)
            {
                return;
            }

            var price = market.Prices[outcomeIndex];
            var triggered = false;
            if (alert.Direction == "above")
            {
                triggered = price >= alert.Threshold;
            }
            else
            {
                triggered = price <= alert.Threshold;
            }

            if (!triggered)
            {
                return;
            }

            text = string.Create(CultureInfo.InvariantCulture, $"🔔 Alert triggered\nMarket: {market.Title}\nOutcome: {alert.Outcome}\nCurrent chance: {price * 100:0.##}%\nYour rule: {alert.Direction} {alert.Threshold * 100:0.##}%");
        }

        try
        {
            await _bot.SendMessage(chatId: alert.ChatId, text: $"{text}\nhttps://polymarket.com/event/{alert.Slug}", cancellationToken: cancellationToken);
        }
        catch (ApiRequestException exception) when (exception.ErrorCode == 403)
        {
            _logger.LogWarning(exception, "Chat {ChatId} blocked the bot, removing alert", alert.ChatId);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(exception, "Failed to send alert to {ChatId}", alert.ChatId);
            return;
        }

        await _alertStore.RemoveAsync(alert.Id, cancellationToken);
    }
}
