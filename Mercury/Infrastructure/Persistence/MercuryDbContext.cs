using Mercury.Infrastructure.Telegram.Alerts;
using Microsoft.EntityFrameworkCore;

namespace Mercury.Infrastructure.Persistence;

public sealed class MercuryDbContext : DbContext
{
    public MercuryDbContext(DbContextOptions<MercuryDbContext> options) : base(options)
    {
    }

    public DbSet<SavedAlert> Alerts => Set<SavedAlert>();
}
