using System.Collections.Concurrent;
using Mercury.Infrastructure.Telegram.Alerts;

namespace Mercury.Services;

public sealed class AlertStore
{
    private readonly ConcurrentDictionary<Guid, SavedAlert> _alerts = new();

    public void Add(SavedAlert alert)
    {
        _alerts[alert.Id] = alert;
    }

    public void Remove(Guid id)
    {
        _alerts.TryRemove(id, out _);
    }

    public IReadOnlyCollection<SavedAlert> GetAll()
    {
        return _alerts.Values.ToArray();
    }
}
