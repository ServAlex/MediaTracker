using System.Text.RegularExpressions;
using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using MediaTrackerTelegramBot.Features.Inline;
using MediaTrackerTelegramBot.Features.Titles.Details;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Commands;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.Titles.Tags;

/// <summary>The other half of <see cref="AddTagPrompt"/>: the reply is the tag, for every title the prompt names.</summary>
public sealed partial class AddTagReplyHandler(
	ICoreApi api, Keyboards keyboards, TitleDetailsInList details, ILogger<AddTagReplyHandler> logger)
	: PromptReplyHandler(ReplyPrompt.AddTag)
{
	protected override bool AcceptsSeveral => true;

	protected override Task HandleAsync(Guid titleId, MessageContext context, CancellationToken ct) =>
		HandleAsync([titleId], context, ct);

	protected override async Task HandleAsync(IReadOnlyList<Guid> titleIds, MessageContext context, CancellationToken ct)
	{
		if (PickedTitle.Of(context.Message) is not null)
		{
			await context.Bot.SendMessage(context.ChatId, "Picked with %, which adds no tag; pick the title without % to tag with its name", cancellationToken: ct);
			return;
		}

		if (Normalize(context.Message.Text) is not { } tag)
		{
			await context.Bot.SendMessage(context.ChatId, "Tag should not be empty", cancellationToken: ct);
			return;
		}

		List<string> tagged = [];
		foreach (var titleId in titleIds)
		{
			var title = await api.GetTitle(titleId);
			await api.AddTitleTag(titleId, new TitleTagDto(tag));
			tagged.Add(title.DisplayName);
		}

		await DeletePromptAsync(context, logger, ct);

		if (titleIds is [var one] && ReplyPrompt.AddTag.OriginOf(context.Message) is { } origin)
		{
			var added = $"{Escape(tag)} added to <b>{Escape(tagged[0])}</b>";
			if (await details.TryRedrawAsync(context.Bot, context.ChatId, origin, one, $"<i>{Escape(tag)} added to {Escape(tagged[0])}</i>", ct))
			{
				await DetailsUpdated.SayAsync(context, origin, added, ct);
				return;
			}
		}

		// Numbered when there are several, as the buttons under it are.
		var text = tagged is [var only]
			? $"{tag} added to {only}"
			: $"{tag} added to:\n{string.Join("\n", tagged.Select((name, i) => $"{i + 1}. {name}"))}";
		await context.Bot.SendMessage(
			context.ChatId, text, replyMarkup: await keyboards.RowAsync(TitleDetailsButtons.Row(titleIds)), cancellationToken: ct);
	}

	/// <summary>
	/// A hashtag Telegram links whole: one leading '#', whitespace as '_'. A leading @mention is the
	/// bot's name, left in when the text was sent instead of a suggestion picked.
	/// </summary>
	public static string? Normalize(string? text)
	{
		var unmentioned = LeadingMention().Replace(text?.Trim() ?? "", "");
		var bare = Whitespace().Replace(unmentioned.TrimStart('#'), "_");
		return bare.Length == 0 ? null : $"#{bare}";
	}

	[GeneratedRegex(@"^@\w+\s*")]
	private static partial Regex LeadingMention();

	[GeneratedRegex(@"\s+")]
	private static partial Regex Whitespace();
}
