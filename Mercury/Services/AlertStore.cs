using Mercury.Infrastructure.Persistence;
using Mercury.Infrastructure.Telegram.Alerts;
using Microsoft.EntityFrameworkCore;

namespace Mercury.Services;

public sealed class AlertStore
{
    private readonly IDbContextFactory<MercuryDbContext> _factory;

    public AlertStore(IDbContextFactory<MercuryDbContext> factory)
    {
        _factory = factory;
    }

    public async Task AddAsync(SavedAlert alert, CancellationToken cancellationToken)
    {
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        db.Alerts.Add(alert);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var alert = await db.Alerts.FindAsync(new object[] { id }, cancellationToken);
        if (alert is not null)
        {
            db.Alerts.Remove(alert);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<IReadOnlyList<SavedAlert>> GetAllAsync(CancellationToken cancellationToken)
    {
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        return await db.Alerts.AsNoTracking().ToListAsync(cancellationToken);
    }
}
