using System.Collections.Concurrent;
using System.Globalization;
using Mercury.Infrastructure.Telegram.Alerts;
using Mercury.Services;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

namespace Mercury.Infrastructure;

public sealed class TelegramBotHostedService : BackgroundService
{
    private readonly ITelegramBotClient _bot;
    private readonly AlertStore _alertStore;
    private readonly PolymarketClient _polymarket;
    private readonly ILogger<TelegramBotHostedService> _logger;
    private readonly ConcurrentDictionary<long, AlertConversation> _conversations = new();

    public TelegramBotHostedService(ITelegramBotClient bot, AlertStore alertStore, PolymarketClient polymarket, ILogger<TelegramBotHostedService> logger)
    {
        _bot = bot;
        _alertStore = alertStore;
        _polymarket = polymarket;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var me = await _bot.GetMe(stoppingToken);
        _logger.LogInformation("Telegram bot {Username} started", me.Username);
        _bot.StartReceiving(HandleUpdateAsync, HandlePollingErrorAsync, new ReceiverOptions(), stoppingToken);
        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
    {
        if (update.CallbackQuery is { } callbackQuery)
        {
            _logger.LogInformation("User {UserId} selected {Option}", callbackQuery.From.Id, callbackQuery.Data);
            await HandleButtonAsync(botClient, callbackQuery, cancellationToken);
            return;
        }

        if (update.Message is not { } message)
        {
            return;
        }

        var chatId = message.Chat.Id;
        var command = message.Text?.Split(' ', 2)[0].Split('@')[0];
        if (command == "/cancel")
        {
            _conversations.TryRemove(chatId, out _);
            await botClient.SendMessage(chatId: chatId, text: "Alert cancelled.", cancellationToken: cancellationToken);
            return;
        }

        if (_conversations.TryGetValue(chatId, out var conversation))
        {
            if (conversation.Step is not (AlertStep.Slug or AlertStep.Threshold))
            {
                await SendPromptAsync(botClient, chatId, conversation, cancellationToken);
                return;
            }
        }

        if (command == "/start")
        {
            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[] { InlineKeyboardButton.WithCallbackData("Create alert", "start:alert") }
            });
            await botClient.SendMessage(
                chatId: chatId,
                text: "👋 Welcome to Mercury\n\nI watch Polymarket and message you when a price hits your target.\n\nExample: \"Tell me when Yes on 25 bps increase goes above 60%.\"\n\nCommands:\n/alert – create an alert\n/cancel – stop the one you're creating\n\nEach alert fires once, then it's removed.",
                replyMarkup: keyboard,
                cancellationToken: cancellationToken);
            return;
        }

        if (command == "/alert")
        {
            await StartAlertAsync(botClient, chatId, cancellationToken);
            return;
        }

        if (conversation is null)
        {
            return;
        }

        if (message.Text is not { } messageText)
        {
            await SendPromptAsync(botClient, chatId, conversation, cancellationToken);
            return;
        }
        await HandleTextAsync(botClient, chatId, messageText, conversation, cancellationToken);
    }

    private async Task StartAlertAsync(ITelegramBotClient botClient, long chatId, CancellationToken cancellationToken)
    {
        var conversation = new AlertConversation(AlertStep.Slug);
        _conversations[chatId] = conversation;
        await SendPromptAsync(botClient, chatId, conversation, cancellationToken);
    }

    private async Task HandleTextAsync(ITelegramBotClient botClient, long chatId, string text, AlertConversation conversation, CancellationToken cancellationToken)
    {
        if (conversation.Step == AlertStep.Slug)
        {
            if (!SlugFormater.TryFormatSlug(text, out var slug))
            {
                await botClient.SendMessage(chatId: chatId, text: "Please send a valid Polymarket slug or Polymarket URL.", cancellationToken: cancellationToken);
                return;
            }

            IReadOnlyList<MarketOption>? markets;
            try
            {
                markets = await _polymarket.GetMarketsAsync(slug, cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(exception, "Failed to load markets for {Slug}", slug);
                await botClient.SendMessage(chatId: chatId, text: "Couldn't reach Polymarket. Please send the slug again.", cancellationToken: cancellationToken);
                return;
            }

            var openMarkets = new List<MarketOption>();
            if (markets is not null)
            {
                foreach (var market in markets)
                {
                    if (market.IsActive && !market.IsClosed && market.Outcomes.Count > 0)
                    {
                        openMarkets.Add(market);
                        if (openMarkets.Count == 100)
                        {
                            break;
                        }
                    }
                }
            }

            if (openMarkets.Count == 0)
            {
                if (markets is null)
                {
                    await botClient.SendMessage(chatId: chatId, text: "I couldn't find that event. Please send another slug.", cancellationToken: cancellationToken);
                }
                else
                {
                    await botClient.SendMessage(chatId: chatId, text: "That event has no open markets. Please send another slug.", cancellationToken: cancellationToken);
                }
                return;
            }

            conversation.Slug = slug;
            conversation.Markets = openMarkets;
            conversation.Step = AlertStep.Market;
        }
        else
        {
            var parseText = text.Trim().TrimEnd('%', '¢');
            var validThreshold = decimal.TryParse(parseText, NumberStyles.Number, CultureInfo.InvariantCulture, out var threshold);
            if (!validThreshold || threshold <= 0 || threshold >= 100)
            {
                await botClient.SendMessage(chatId: chatId, text: "Please enter a percentage between 0 and 100, for example 27.", cancellationToken: cancellationToken);
                return;
            }
            conversation.Threshold = threshold / 100;
            conversation.Step = AlertStep.Confirmation;
        }
        await SendPromptAsync(botClient, chatId, conversation, cancellationToken);
    }

    private async Task HandleButtonAsync(ITelegramBotClient botClient, CallbackQuery callbackQuery, CancellationToken cancellationToken)
    {
        var message = callbackQuery.Message;
        var data = callbackQuery.Data ?? "";

        if (data == "start:alert")
        {
            await botClient.AnswerCallbackQuery(callbackQuery.Id, cancellationToken: cancellationToken);
            if (message is not null)
            {
                await StartAlertAsync(botClient, message.Chat.Id, cancellationToken);
            }
            return;
        }

        if (message is null || !_conversations.TryGetValue(message.Chat.Id, out var conversation) || conversation.PromptMessageId != message.Id)
        {
            await botClient.AnswerCallbackQuery(callbackQuery.Id, text: "These buttons are no longer active.", cancellationToken: cancellationToken);
            return;
        }

        var chatId = message.Chat.Id;
        var separatorIndex = data.IndexOf(':');
        var value = "";
        if (separatorIndex >= 0)
        {
            value = data[(separatorIndex + 1)..];
        }
        var index = -1;
        int.TryParse(value, out index);
        await botClient.AnswerCallbackQuery(callbackQuery.Id, cancellationToken: cancellationToken);

        if (conversation.Step == AlertStep.Market)
        {
            if (data.StartsWith("m:") && index >= 0 && index < conversation.Markets.Count)
            {
                conversation.Market = conversation.Markets[index];
                conversation.Step = AlertStep.Outcome;
            }
            else
            {
                return;
            }
        }
        else if (conversation.Step == AlertStep.Outcome)
        {
            if (conversation.Market is not null && data.StartsWith("o:") && index >= 0 && index < conversation.Market.Outcomes.Count)
            {
                conversation.Outcome = conversation.Market.Outcomes[index];
                conversation.Step = AlertStep.Direction;
            }
            else
            {
                return;
            }
        }
        else if (conversation.Step == AlertStep.Direction)
        {
            if (data == "d:above" || data == "d:below")
            {
                conversation.Direction = value;
                conversation.Step = AlertStep.Threshold;
            }
            else
            {
                return;
            }
        }
        else if (conversation.Step == AlertStep.Confirmation)
        {
            if (data != "c:yes" && data != "c:no")
            {
                return;
            }

            if (value == "yes")
            {
                try
                {
                    await _alertStore.AddAsync(new SavedAlert(chatId, conversation.Slug!, conversation.Market!.Id, conversation.Market.Title, conversation.Outcome!, conversation.Direction!, conversation.Threshold!.Value), cancellationToken);
                }
                catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
                {
                    _logger.LogError(exception, "Failed to save alert for {ChatId}", chatId);
                    await botClient.SendMessage(chatId: chatId, text: "Couldn't save the alert. Press Yes to try again.", cancellationToken: cancellationToken);
                    return;
                }
            }
            _conversations.TryRemove(chatId, out _);
        }
        else
        {
            return;
        }

        conversation.PromptMessageId = null;
        await botClient.EditMessageReplyMarkup(chatId: chatId, messageId: message.Id, replyMarkup: null, cancellationToken: cancellationToken);
        if (data.StartsWith("c:"))
        {
            if (value == "yes")
            {
                await botClient.SendMessage(chatId: chatId, text: "Saved, I’ll notify you.", cancellationToken: cancellationToken);
            }
            else
            {
                await botClient.SendMessage(chatId: chatId, text: "Alert cancelled.", cancellationToken: cancellationToken);
            }
            return;
        }
        await SendPromptAsync(botClient, chatId, conversation, cancellationToken);
    }

    private async Task SendPromptAsync(ITelegramBotClient botClient, long chatId, AlertConversation conversation, CancellationToken cancellationToken)
    {
        string text;
        InlineKeyboardMarkup? keyboard = null;

        if (conversation.Step == AlertStep.Slug)
        {
            text = "Send the Polymarket slug or link.";
        }
        else if (conversation.Step == AlertStep.Market)
        {
            text = "Choose a market:";
            var rows = new List<InlineKeyboardButton[]>();
            for (var index = 0; index < conversation.Markets.Count; index++)
            {
                var market = conversation.Markets[index];
                rows.Add(new[] { InlineKeyboardButton.WithCallbackData(market.Title, $"m:{index}") });
            }
            keyboard = new InlineKeyboardMarkup(rows);
        }
        else if (conversation.Step == AlertStep.Outcome)
        {
            text = $"{conversation.Market!.Title}\nChoose an outcome:";
            var rows = new List<InlineKeyboardButton[]>();
            for (var index = 0; index < conversation.Market.Outcomes.Count; index++)
            {
                var outcome = conversation.Market.Outcomes[index];
                rows.Add(new[] { InlineKeyboardButton.WithCallbackData(outcome, $"o:{index}") });
            }
            keyboard = new InlineKeyboardMarkup(rows);
        }
        else if (conversation.Step == AlertStep.Direction)
        {
            text = "Alert when the price goes above or below?";
            keyboard = new InlineKeyboardMarkup(new[] { new[] { InlineKeyboardButton.WithCallbackData("Above", "d:above"), InlineKeyboardButton.WithCallbackData("Below", "d:below") } });
        }
        else if (conversation.Step == AlertStep.Threshold)
        {
            text = "At what chance (%)? For example, 27 means a price of $0.27.";
        }
        else
        {
            text = $"Confirm this rule:\nEvent: {conversation.Slug}\nLink: https://polymarket.com/event/{conversation.Slug}\nMarket: {conversation.Market!.Title}\nOutcome: {conversation.Outcome}\n";
            text += $"Alert: price {conversation.Direction} {conversation.Threshold!.Value.ToString(CultureInfo.InvariantCulture)}";
            keyboard = new InlineKeyboardMarkup(new[] { new[] { InlineKeyboardButton.WithCallbackData("Yes", "c:yes"), InlineKeyboardButton.WithCallbackData("No", "c:no") } });
        }

        if (conversation.PromptMessageId is { } previousMessageId)
        {
            try
            {
                await botClient.DeleteMessage(chatId, previousMessageId, cancellationToken);
            }
            catch (ApiRequestException exception)
            {
                _logger.LogWarning(exception, "Could not delete the previous prompt");
            }
        }

        var sent = await botClient.SendMessage(chatId: chatId, text: text, replyMarkup: keyboard, cancellationToken: cancellationToken);
        if (keyboard is null)
        {
            conversation.PromptMessageId = null;
        }
        else
        {
            conversation.PromptMessageId = sent.Id;
        }
    }

    private Task HandlePollingErrorAsync(ITelegramBotClient botClient, Exception exception, CancellationToken cancellationToken)
    {
        _logger.LogError(exception, "Telegram bot polling failed");
        return Task.CompletedTask;
    }
}