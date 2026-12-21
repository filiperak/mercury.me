namespace Mercury.Infrastructure.Telegram.Alerts;

public sealed class SavedAlert
{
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

    public Guid Id { get; } = Guid.NewGuid();
    public long ChatId { get; }
    public string Slug { get; }
    public string MarketId { get; }
    public string MarketTitle { get; }
    public string Outcome { get; }
    public string Direction { get; }
    public decimal Threshold { get; }
}
