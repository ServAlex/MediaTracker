using System.Net;
using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;
using Refit;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

/// <summary>Adds a title from an AniList, MyAnimeList or AniDB link, and shows its details.</summary>
public sealed class AddHandler(ICoreApi api, ReplyMarkupFactory markup)
	: CommandHandler("/add", "Add a title from an AniList, MyAnimeList or AniDB link", "link")
{
	public override async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		if (ExternalIdLinkParser.Parse(Arguments(context.Message)) is not var (source, id))
		{
			await context.Bot.SendMessage(
				context.ChatId,
				"Send /add with a link like https://anilist.co/anime/12345, https://myanimelist.net/anime/12345 or https://anidb.net/anime/12345",
				cancellationToken: ct);
			return;
		}

		AddedTitleDto added;
		try
		{
			added = await api.AddTitleFromExternalId(new AddTitleFromExternalIdDto(source, id, $"telegram:{context.Message.From?.Id}"));
		}
		catch (ApiException e) when (e.StatusCode == HttpStatusCode.BadRequest)
		{
			await context.Bot.SendMessage(context.ChatId, $"AniList has no entry for that {source} link", cancellationToken: ct);
			return;
		}

		var (_, text, menu) = await TitleDetailsView.LoadAsync(api, markup, added.TitleId);
		var note = added.AlreadyTracked ? "<i>Already tracked: this title has the same AniList id approved.</i>" : "<i>Added.</i>";

		await context.Bot.SendMessage(context.ChatId, $"{note}\n\n{text}", parseMode: ParseMode.Html, replyMarkup: menu, cancellationToken: ct);
	}
}
