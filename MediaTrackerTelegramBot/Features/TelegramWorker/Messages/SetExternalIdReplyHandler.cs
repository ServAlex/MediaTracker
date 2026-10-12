using System.Net;
using System.Text.RegularExpressions;
using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;
using Microsoft.Extensions.Logging;
using Refit;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using static MediaTrackerTelegramBot.Features.TelegramWorker.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

/// <summary>
/// The other half of <see cref="SetExternalIdPromptHandler"/>: the reply is an AniList, MyAnimeList
/// or AniDB link, or an AniList id, which Core maps to AniList, applies and approves. Answers with the title's details, or with why it could not.
/// </summary>
public sealed partial class SetExternalIdReplyHandler(
	ICoreApi api, TitleDetailsInList details, ILogger<SetExternalIdReplyHandler> logger)
	: PromptReplyHandler(ReplyPrompt.SetExternalId)
{
	protected override async Task HandleAsync(Guid titleId, MessageContext context, CancellationToken ct)
	{
		if (ExternalId(context.Message.Text) is not var (source, id))
		{
			await context.Bot.SendMessage(
				context.ChatId,
				"Send a link like https://anilist.co/anime/12345, https://myanimelist.net/anime/12345 " +
				"or https://anidb.net/anime/12345, or just the AniList number",
				cancellationToken: ct);
			return;
		}

		// Read first for its name: the details may go on to show another title of the list.
		TitleDto title;
		ApproveExternalIdsResultDto result;
		try
		{
			title = await api.GetTitle(titleId);
			result = await api.SetExternalId(titleId, new SetExternalIdDto(source, id, $"telegram:{context.Message.From?.Id}"));
		}
		catch (ApiException e) when (e.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict or HttpStatusCode.NotFound)
		{
			await context.Bot.SendMessage(context.ChatId, Refusal(e.StatusCode, source, id), cancellationToken: ct);
			return;
		}

		await DeletePromptAsync(context, logger, ct);

		var name = Escape(title.Shown());
		var origin = ReplyPrompt.SetExternalId.OriginOf(context.Message);
		var done = $"<i>Set the AniList id of {name}.</i>";

		// The details the prompt was asked from are updated where they are, and in a list of
		// titles with no id they move on to the next. They may be far up, so a short answer
		// quoting them goes here.
		if (origin is not null && await details.TryRedrawAsync(context.Bot, context.ChatId, origin, titleId, done, ct, result.MergedInto))
		{
			await DetailsUpdated.SayAsync(context, origin, $"AniList id set for <b>{name}</b>", ct);
			return;
		}

		await (await details.AfterChangeAsync(titleId, null, done, result.MergedInto)).SendAsync(context.Bot, context.ChatId, ct);
	}

	private static string Refusal(HttpStatusCode status, ExternalIdSource source, int id) => status switch
	{
		HttpStatusCode.BadRequest => source == ExternalIdSource.AniList
			? $"AniList has no entry {id}"
			: $"AniList has no entry for {source} {id}",
		HttpStatusCode.Conflict => "This title's AniList id is already approved",
		_ => "This title no longer exists"
	};

	/// <summary>A link to any of the three, or a bare number, which is read as an AniList id.</summary>
	private static (ExternalIdSource Source, int Id)? ExternalId(string? text)
	{
		if (string.IsNullOrWhiteSpace(text)) return null;

		if (Bare().Match(text) is { Success: true } bare)
			return int.TryParse(bare.Groups["id"].Value, out var id) && id > 0 ? (ExternalIdSource.AniList, id) : null;

		return ExternalIdLinkParser.Parse(text);
	}

	[GeneratedRegex(@"^\s*(?<id>\d+)\s*$")]
	private static partial Regex Bare();
}
