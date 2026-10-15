using System.Net;
using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using Microsoft.Extensions.Logging;
using Refit;
using Telegram.Bot;
using MediaTrackerTelegramBot.Features.Titles.Details;
using MediaTrackerTelegramBot.Messaging.Commands;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.Sources;

/// <summary>The other half of <see cref="AddSourcePromptHandler"/>: the reply is the link, added as a source.</summary>
public sealed class AddSourceReplyHandler(
	ICoreApi api, TitleDetailsInList details, ILogger<AddSourceReplyHandler> logger)
	: PromptReplyHandler(ReplyPrompt.AddSource)
{
	protected override async Task HandleAsync(Guid titleId, MessageContext context, CancellationToken ct)
	{
		if (LinkSource.From(context.Message.Text, context.Message.Date) is not { } source)
		{
			await context.Bot.SendMessage(context.ChatId, "Send a link, like https://example.com/anime/123", cancellationToken: ct);
			return;
		}

		TitleDto title;
		try
		{
			title = await api.GetTitle(titleId);
			await api.CreateSource(titleId, source);
		}
		catch (ApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
		{
			await context.Bot.SendMessage(context.ChatId, "This title no longer exists", cancellationToken: ct);
			return;
		}

		await DeletePromptAsync(context, logger, ct);

		var name = Escape(title.DisplayName);
		var added = $"{Unlinked(source.ReleaserName)} added as a source of <b>{name}</b>";
		var done = $"<i>{Unlinked(source.ReleaserName)} added as a source of {name}.</i>";
		var origin = ReplyPrompt.AddSource.OriginOf(context.Message);

		if (origin is not null && await details.TryRedrawAsync(context.Bot, context.ChatId, origin, titleId, done, ct))
		{
			await DetailsUpdated.SayAsync(context, origin, added, ct);
			return;
		}

		await (await details.AfterChangeAsync(titleId, null, done)).SendAsync(context.Bot, context.ChatId, ct);
	}
}
