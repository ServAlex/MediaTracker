using System.Net;
using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using Refit;
using Telegram.Bot;
using MediaTrackerTelegramBot.Features.Titles;
using MediaTrackerTelegramBot.Features.Titles.Details;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Commands;

namespace MediaTrackerTelegramBot.Features.ExternalIds;

/// <summary>
/// Adds a title from an AniList, MyAnimeList or AniDB link and shows its details; a title already
/// tracked gets its short card, with details a button away.
/// </summary>
public sealed class AddHandler(ICoreApi api, ReplyMarkupFactory markup, TitleMessageSender titleMessages)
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

		if (added.AlreadyTracked)
		{
			await titleMessages.SendAsync(
				context.Bot, context.ChatId, await api.GetTitle(added.TitleId), ct,
				"<i>Already tracked: this title has the same AniList id approved.</i>");
			return;
		}

		await (await TitleDetailsView.MessageAsync(api, markup, added.TitleId, "<i>Added.</i>")).SendAsync(context.Bot, context.ChatId, ct);
	}
}
