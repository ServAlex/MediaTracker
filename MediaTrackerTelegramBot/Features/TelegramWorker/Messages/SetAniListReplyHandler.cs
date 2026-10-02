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
/// The other half of <see cref="SetAniListPromptHandler"/>: the reply is an AniList link or id,
/// which Core applies and approves. Answers with the title's details, or with why it could not.
/// </summary>
public sealed partial class SetAniListReplyHandler(ICoreApi api, ReplyMarkupFactory markup)
	: PromptReplyHandler(ReplyPrompt.SetAniList)
{
	protected override async Task HandleAsync(Guid titleId, MessageContext context, CancellationToken ct)
	{
		if (AniListId(context.Message.Text) is not { } aniListId)
		{
			await context.Bot.SendMessage(
				context.ChatId,
				"Send an AniList link like https://anilist.co/anime/12345, or just the number",
				cancellationToken: ct);
			return;
		}

		ApproveExternalIdsResultDto result;
		try
		{
			result = await api.SetAniListId(titleId, new SetAniListIdDto(aniListId, $"telegram:{context.Message.From?.Id}"));
		}
		catch (ApiException e) when (e.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict or HttpStatusCode.NotFound)
		{
			await context.Bot.SendMessage(context.ChatId, Refusal(e.StatusCode, aniListId), cancellationToken: ct);
			return;
		}

		var (_, text, menu) = await TitleDetailsView.LoadAsync(api, markup, result.MergedInto ?? titleId);
		if (result.MergedInto is not null) text = $"{TitleDetailsView.MergedNote}\n\n{text}";

		await context.Bot.SendMessage(context.ChatId, text, parseMode: ParseMode.Html, replyMarkup: menu, cancellationToken: ct);
	}

	private static string Refusal(HttpStatusCode status, int aniListId) => status switch
	{
		HttpStatusCode.BadRequest => $"AniList has no entry {aniListId}",
		HttpStatusCode.Conflict => "This title's AniList id is already approved",
		_ => "This title no longer exists"
	};

	/// <summary>A bare number, or the id in an anilist.co/anime/ link.</summary>
	private static int? AniListId(string? text)
	{
		if (string.IsNullOrWhiteSpace(text)) return null;

		var match = Bare().Match(text) is { Success: true } bare ? bare : Link().Match(text);
		return match.Success && int.TryParse(match.Groups["id"].Value, out var id) && id > 0 ? id : null;
	}

	[GeneratedRegex(@"^\s*(?<id>\d+)\s*$")]
	private static partial Regex Bare();

	[GeneratedRegex(@"anilist\.co/anime/(?<id>\d+)", RegexOptions.IgnoreCase)]
	private static partial Regex Link();
}
