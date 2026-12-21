namespace Mercury.Infrastructure.Telegram.Alerts;

public sealed class SavedAlert
{
    public SavedAlert( long chatId, string slug, string direction, decimal threshold)
    {
        ChatId = chatId;
        Slug = slug;
        Direction = direction;
        Threshold = threshold;
    }

    public long ChatId { get; }
    public string Slug { get; }
    public string Direction { get; }
    public decimal Threshold { get; }
}
