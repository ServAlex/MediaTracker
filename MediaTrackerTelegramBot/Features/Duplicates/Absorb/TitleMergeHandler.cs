using System.Net;
using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using Microsoft.Extensions.Logging;
using Refit;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using MediaTrackerTelegramBot.Messaging;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;
using MediaTrackerTelegramBot.Features.Titles.Details;

namespace MediaTrackerTelegramBot.Features.Duplicates.Absorb;

/// <summary>Merges as confirmed, and turns the confirmation into the result so it cannot be pressed twice.</summary>
public sealed class TitleMergeHandler(ICoreApi api, Keyboards keyboards, ILogger<TitleMergeHandler> logger)
	: CallbackHandler<TitleMergeData>
{
	protected override async Task HandleAsync(TitleMergeData data, CallbackContext context, CancellationToken ct)
	{
		await MessageCleanup.TryDeleteAsync(context.Bot, context.ChatId, data.PromptId, logger, ct);

		string text;
		try
		{
			var loser = await api.GetTitle(data.LoserId);
			var winner = await api.MergeTitle(data.LoserId, data.WinnerId, new MergeTitlesDto($"telegram:{context.SenderId}"));
			text = $"Merged <b>{Escape(loser.DisplayName)}</b> into <b>{Escape(winner.DisplayName)}</b>.";
		}
		catch (ApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
		{
			text = "One of the titles no longer exists: merged or deleted since.";
		}

		await context.Bot.EditMessageText(
			context.ChatId,
			context.MessageId,
			text,
			parseMode: ParseMode.Html,
			replyMarkup: await keyboards.KeyboardAsync([[("Details", new TitleDetailsData(data.WinnerId))]]),
			cancellationToken: ct);
	}
}
