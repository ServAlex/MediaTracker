using System.Net;
using System.Text.RegularExpressions;
using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using MediaTrackerTelegramBot.Features.TelegramWorker.Callbacks;
using Refit;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

/// <summary>
/// The other half of <see cref="SetExternalIdPromptHandler"/>: the reply is an AniList, MyAnimeList
/// or AniDB link, or an AniList id, which Core maps to AniList, applies and approves. Answers with the title's details, or with why it could not.
/// </summary>
public sealed partial class SetExternalIdReplyHandler(ICoreApi api, ReplyMarkupFactory markup)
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

		ApproveExternalIdsResultDto result;
		try
		{
			result = await api.SetExternalId(titleId, new SetExternalIdDto(source, id, $"telegram:{context.Message.From?.Id}"));
		}
		catch (ApiException e) when (e.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict or HttpStatusCode.NotFound)
		{
			await context.Bot.SendMessage(context.ChatId, Refusal(e.StatusCode, source, id), cancellationToken: ct);
			return;
		}

		var (_, text, menu, preview) = await TitleDetailsView.LoadAsync(api, markup, result.MergedInto ?? titleId);
		if (result.MergedInto is not null) text = $"{TitleDetailsView.MergedNote}\n\n{text}";

		await context.Bot.SendMessage(context.ChatId, text, parseMode: ParseMode.Html, linkPreviewOptions: preview, replyMarkup: menu, cancellationToken: ct);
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
