using System.Collections.Concurrent;
using System.Globalization;
using Mercury.Infrastructure.Telegram.Alerts;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;
using Mercury.Services;

namespace Mercury.Infrastructure;

public sealed class TelegramBotHostedService( ITelegramBotClient bot, ILogger<TelegramBotHostedService> logger) : BackgroundService
{
    private readonly ConcurrentDictionary<long, AlertConversation> _conversations = new();
    private readonly ConcurrentDictionary<long, int> _confirmationMessageIds = new();
    private readonly ConcurrentBag<SavedAlert> _savedAlerts = new();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var me = await bot.GetMe(stoppingToken);

        logger.LogInformation("Telegram bot {Username} started", me.Username);

        bot.StartReceiving(
            HandleUpdateAsync,
            HandlePollingErrorAsync,
            new ReceiverOptions(),
            stoppingToken);

        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }

    private async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
    {
        if (update.CallbackQuery is { } callbackQuery)
        {
            logger.LogInformation("User {UserId} selected {Option}", callbackQuery.From.Id, callbackQuery.Data);

            if (callbackQuery.Data is "yes" or "no")
            {
                await HandleConfirmationAsync(botClient, callbackQuery, cancellationToken);
                return;
            }

            await botClient.AnswerCallbackQuery(
                callbackQuery.Id,
                text: $"You selected {callbackQuery.Data}",
                cancellationToken: cancellationToken);
            return;
        }

        if (update.Message is not { } message)
        {
            return;
        }

        var chatId = message.Chat.Id;
        var command = message.Text?.Split(' ', 2)[0].Split('@')[0];

        if (command != "/cancel"
            && _conversations.TryGetValue(chatId, out var pending)
            && pending.Step == AlertStep.Confirmation)
        {
            await SendConfirmationAsync(botClient, chatId, pending, cancellationToken);
            return;
        }

        if (message.Text is not { } messageText)
        {
            return;
        }

        if (command == "/start")
        {
            var keyboard = new InlineKeyboardMarkup(
                new[]
                {
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData(
                            "Option 1", "option_1")
                    },
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData(
                            "Option 2", "option_2")
                    },
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData(
                            "Option 3", "option_3")
                    }
                });

            await botClient.SendMessage(
                chatId: chatId,
                text: "Hello! Welcome to Mercury.\n\nPlease choose an option:",
                replyMarkup: keyboard,
                cancellationToken: cancellationToken);
            return;
        }

        if (command == "/alert")
        {
            _confirmationMessageIds.TryRemove(chatId, out _);
            _conversations[chatId] = new AlertConversation(AlertStep.Slug);
            await botClient.SendMessage(
                chatId: chatId,
                text: "Send the Polymarket slug or link.",
                cancellationToken: cancellationToken);
            return;
        }

        if (command == "/cancel")
        {
            _confirmationMessageIds.TryRemove(chatId, out _);
            _conversations.TryRemove(chatId, out _);
            await botClient.SendMessage(
                chatId: chatId,
                text: "Alert cancelled.",
                cancellationToken: cancellationToken);
            return;
        }

        if (_conversations.TryGetValue(chatId, out var conversation))
        {
            await HandleAlertResponse(
                botClient,
                chatId,
                messageText,
                conversation,
                cancellationToken);
        }
    }

    private async Task HandleConfirmationAsync(ITelegramBotClient botClient, CallbackQuery callbackQuery, CancellationToken cancellationToken)
    {
        var message = callbackQuery.Message;

        if (message is null
            || !_confirmationMessageIds.TryGetValue(message.Chat.Id, out var confirmationMessageId)
            || confirmationMessageId != message.Id
            || !_confirmationMessageIds.TryRemove(message.Chat.Id, out _)
            || !_conversations.TryRemove(message.Chat.Id, out var conversation))
        {
            await botClient.AnswerCallbackQuery(
                callbackQuery.Id,
                text: "This confirmation is no longer active.",
                cancellationToken: cancellationToken);
            return;
        }

        var confirmed = callbackQuery.Data == "yes";

        if (confirmed)
        {
            _savedAlerts.Add(new SavedAlert(
                message.Chat.Id,
                conversation.Slug!,
                conversation.Direction!,
                conversation.Threshold!.Value));
        }

        await botClient.AnswerCallbackQuery(callbackQuery.Id, cancellationToken: cancellationToken);

        await botClient.EditMessageReplyMarkup(
            chatId: message.Chat.Id,
            messageId: message.Id,
            replyMarkup: null,
            cancellationToken: cancellationToken);

        await botClient.SendMessage(
            chatId: message.Chat.Id,
            text: confirmed ? "Saved, I’ll notify you." : "Alert cancelled.",
            cancellationToken: cancellationToken);
    }

    private async Task HandleAlertResponse(ITelegramBotClient botClient, long chatId, string text, AlertConversation conversation, CancellationToken cancellationToken)
    {
        switch (conversation.Step)
        {
            case AlertStep.Slug:
                if (!SlugFormater.TryFormatSlug(text, out _))
                {
                    await botClient.SendMessage(
                        chatId: chatId,
                        text: "Please send a valid Polymarket slug or Polymarket URL.",
                        cancellationToken: cancellationToken);
                    return;
                }

                conversation.Slug = text;
                conversation.Step = AlertStep.Direction;

                await botClient.SendMessage(
                    chatId: chatId,
                    text: "Should the alert trigger when the price is above or below?",
                    cancellationToken: cancellationToken);
                return;

            case AlertStep.Direction:
                var direction = text.Trim();
                if (!direction.Equals("above", StringComparison.OrdinalIgnoreCase)
                    && !direction.Equals("below", StringComparison.OrdinalIgnoreCase))
                {
                    await botClient.SendMessage(
                        chatId: chatId,
                        text: "Please reply with 'above' or 'below'.",
                        cancellationToken: cancellationToken);
                    return;
                }

                conversation.Direction = direction.ToLowerInvariant();
                conversation.Step = AlertStep.Threshold;
                await botClient.SendMessage(
                    chatId: chatId,
                    text: "What threshold number should trigger the alert?",
                    cancellationToken: cancellationToken);
                return;

            case AlertStep.Threshold:
                if (!decimal.TryParse(
                    text,
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture,
                    out var threshold))
                {
                    await botClient.SendMessage(
                        chatId: chatId,
                        text: "Please enter a valid number.",
                        cancellationToken: cancellationToken);
                    return;
                }

                conversation.Threshold = threshold;
                conversation.Step = AlertStep.Confirmation;
                await SendConfirmationAsync(botClient, chatId, conversation, cancellationToken);
                return;
        }
    }

    private async Task SendConfirmationAsync(ITelegramBotClient botClient, long chatId, AlertConversation conversation, CancellationToken cancellationToken)
    {
        if (_confirmationMessageIds.TryRemove(chatId, out var previousMessageId))
        {
            try
            {
                await botClient.DeleteMessage(chatId, previousMessageId, cancellationToken);
            }
            catch (ApiRequestException exception)
            {
                logger.LogWarning(exception, "Could not delete the previous confirmation");
            }
        }

        var confirmationMessage = await botClient.SendMessage(
            chatId: chatId,
            text: $"Confirm this rule:\nSlug/link: {conversation.Slug}\nAlert: price {conversation.Direction} {conversation.Threshold!.Value.ToString(CultureInfo.InvariantCulture)}",
            replyMarkup: new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("Yes", "yes"),
                    InlineKeyboardButton.WithCallbackData("No", "no")
                }
            }),
            cancellationToken: cancellationToken);
        _confirmationMessageIds[chatId] = confirmationMessage.Id;
    }

    private Task HandlePollingErrorAsync(ITelegramBotClient botClient, Exception exception, CancellationToken cancellationToken)
    {
        logger.LogError(exception, "Telegram bot polling failed");

        return Task.CompletedTask;
    }
}