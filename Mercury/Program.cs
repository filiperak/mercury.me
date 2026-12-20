using Mercury;
using Mercury.Infrastructure;
using Mercury.Workers;

var builder = Host.CreateApplicationBuilder(args);

var telegramToken = builder.Configuration["TelegramBot:Token"]
    ?? throw new InvalidOperationException(
        "Telegram bot token is not configured. Set TelegramBot:Token with User Secrets or an environment variable.");

builder.Services.AddSingleton<TelegramBotFactory>();
builder.Services.AddSingleton(sp =>
    sp.GetRequiredService<TelegramBotFactory>().Create(telegramToken));
builder.Services.AddHostedService<TelegramBotHostedService>();

// builder.Services.AddHostedService<Worker>();
// builder.Services.AddHostedService<HttpPollerWorker>();
builder.Services.AddHostedService<MarketMonitoringWorker>();

var host = builder.Build();
host.Run();
