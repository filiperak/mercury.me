using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;

namespace Mercury.Infrastructure;

public sealed class TelegramBotFactory
{
    public ITelegramBotClient Create(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        return new TelegramBotClient(token);
    }
}

public sealed class TelegramBotHostedService(
    ITelegramBotClient bot,
    ILogger<TelegramBotHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var me = await bot.GetMe(stoppingToken);
        logger.LogInformation("Telegram bot {Username} started", me.Username);

        bot.StartReceiving(
            HandleUpdateAsync,
            HandlePollingErrorAsync,
            new ReceiverOptions(),
            stoppingToken);

        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private Task HandleUpdateAsync(
        ITelegramBotClient botClient,
        Update update,
        CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }

    private Task HandlePollingErrorAsync(
        ITelegramBotClient botClient,
        Exception exception,
        CancellationToken cancellationToken)
    {
        logger.LogError(exception, "Telegram bot polling failed");
        return Task.CompletedTask;
    }
}
