using Mercury.Infrastructure;
using Mercury.Services;
using Mercury.Workers;
using Mercury.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = Host.CreateApplicationBuilder(args);

var telegramToken = builder.Configuration["TelegramBot:Token"];
if (telegramToken is null)
{
    throw new InvalidOperationException("Telegram bot token is not configured. Set TelegramBot:Token with User Secrets or an environment variable.");
}

builder.Services.AddSingleton<TelegramBotFactory>();
builder.Services.AddSingleton(sp => sp.GetRequiredService<TelegramBotFactory>().Create(telegramToken));
builder.Services.AddHostedService<TelegramBotHostedService>();
builder.Services.AddHostedService<MarketMonitoringWorker>();
builder.Services.AddSingleton<AlertStore>();
builder.Services.AddSingleton<PolymarketClient>();
builder.Services.AddDbContextFactory<MercuryDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Mercury")));

var host = builder.Build();

await using (var db = await host.Services.GetRequiredService<IDbContextFactory<MercuryDbContext>>().CreateDbContextAsync())
{
    await db.Database.MigrateAsync();
}

host.Run();
