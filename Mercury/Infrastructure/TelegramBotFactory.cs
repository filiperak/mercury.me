
using Telegram.Bot;

namespace Mercury.Infrastructure;

public sealed class TelegramBotFactory
{
    public ITelegramBotClient Create(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        return new TelegramBotClient(token);
    }
}
