using System.Text.RegularExpressions;
using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using Telegram.Bot;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

/// <summary>The other half of <see cref="Callbacks.AddTagPromptHandler"/>: the reply is the tag.</summary>
public sealed partial class AddTagReplyHandler(ICoreApi api) : PromptReplyHandler(ReplyPrompt.AddTag)
{
	protected override async Task HandleAsync(Guid titleId, MessageContext context, CancellationToken ct)
	{
		if (Normalize(context.Message.Text) is not { } tag)
		{
			await context.Bot.SendMessage(context.ChatId, "Tag should not be empty", cancellationToken: ct);
			return;
		}

		var title = await api.GetTitle(titleId);
		if (!title.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
		{
			await api.UpdateTitle(titleId, new UpdateTitleDto(
				title.Name,
				title.Status,
				title.AlternativeNames,
				[.. title.Tags, tag],
				title.ExternalLinks,
				title.AiringStartDate));
		}

		await context.Bot.SendMessage(context.ChatId, $"{tag} added to {title.Shown()}", cancellationToken: ct);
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
