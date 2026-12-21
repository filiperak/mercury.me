namespace Mercury.Infrastructure.Telegram.Alerts;

public sealed class SavedAlert
{
    public SavedAlert()
    {
    }

    public SavedAlert(long chatId, string slug, string marketId, string marketTitle, string outcome, string direction, decimal threshold)
    {
        ChatId = chatId;
        Slug = slug;
        MarketId = marketId;
        MarketTitle = marketTitle;
        Outcome = outcome;
        Direction = direction;
        Threshold = threshold;
    }

    public Guid Id { get; private set; } = Guid.NewGuid();
    public long ChatId { get; private set; }
    public string Slug { get; private set; } = string.Empty;
    public string MarketId { get; private set; } = string.Empty;
    public string MarketTitle { get; private set; } = string.Empty;
    public string Outcome { get; private set; } = string.Empty;
    public string Direction { get; private set; } = string.Empty;
    public decimal Threshold { get; private set; }
}
