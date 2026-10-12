using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using static MediaTrackerTelegramBot.Features.TelegramWorker.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;

public sealed class RemoveTagHandler(ICoreApi api, RemoveTagMenu menu, TitleDetailsInList details)
	: CallbackHandler<RemoveTagData>
{
	protected override async Task HandleAsync(RemoveTagData data, CallbackContext context, CancellationToken ct)
	{
		var title = await api.GetTitle(data.Id);
		var tag = Escape(data.Hashtag);

		string outcome;
		if (title.Tags.Contains(data.Hashtag))
		{
			title = title with { Tags = [.. title.Tags.Where(t => t != data.Hashtag)] };
			await api.UpdateTitle(title.Id, new UpdateTitleDto(
				title.Name,
				title.Status,
				title.AlternativeNames,
				title.Tags,
				title.ExternalLinks,
				title.AiringStartDate));
			outcome = $"{tag} removed";

			// Each redraw writes its own note, so the details show only the latest removal.
			if (data.Origin is { } origin)
				await details.TryRedrawAsync(
					context.Bot, context.ChatId, origin, title.Id,
					new ChangeNote($"<i>{tag} removed from <b>{Escape(title.Shown())}</b></i>", $"<i>{outcome}</i>"), ct);
		}
		else
		{
			outcome = $"{tag} was already removed";
		}

		var (text, markup) = await menu.RenderAsync(title, data.Origin, $"<i>{outcome}</i>");
		await context.Bot.EditMessageText(
			context.ChatId, context.MessageId, text, parseMode: ParseMode.Html, replyMarkup: markup, cancellationToken: ct);
	}
}
