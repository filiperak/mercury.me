namespace Mercury.Infrastructure.Telegram.Alerts;

public sealed class AlertConversation
{
    public AlertConversation(AlertStep step)
    {
        Step = step;
    }

    public AlertStep Step { get; set; }
    public string? Slug { get; set; }
    public string? Direction { get; set; }
    public decimal? Threshold { get; set; }
}
