using Microsoft.Extensions.Logging;
using Telegram.Bot.Types;
using MediaTrackerTelegramBot.Messaging;
using MediaTrackerTelegramBot.Messaging.Commands;

namespace MediaTrackerTelegramBot.Features.ExternalIds.Add;

/// <summary>
/// A reply to the entries to pick from: a link adds its entry, anything else is another name to
/// search for. What it comes to replaces them.
/// </summary>
public sealed class AddReplyHandler(TitleAdder adder, ILogger<AddReplyHandler> logger) : IMessageHandler
{
	// matches on a reply rather than on a command, so it must not shadow them
	public int Order => 1;

	public bool Matches(Message message) => AddPrompt.IsAnswer(message);

	public async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		var text = context.Message.Text?.Trim() ?? "";
		var addedBy = $"telegram:{context.Message.From?.Id}";

		if (text.Length == 0)
		{
			await AddPrompt.Usage.SendAsync(context.Bot, context.ChatId, ct);
			return;
		}

		var link = ExternalIdLinkParser.Parse(text);
		var answer = link is var (source, id)
			? await adder.AddAsync(source, id, addedBy)
			: await adder.SearchAsync(text, addedBy);

		// The entries stay, to pick from still.
		if (answer is null)
		{
			await (link is { } found ? AddPrompt.NoEntry(found.Source) : AddPrompt.NothingFound(text)).SendAsync(context.Bot, context.ChatId, ct);
			return;
		}

		await MessageCleanup.TryDeleteAsync(context.Bot, context.ChatId, context.Message.ReplyToMessage!.MessageId, logger, ct);
		await answer.SendAsync(context.Bot, context.ChatId, ct);
	}
}
