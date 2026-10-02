using Telegram.Bot;

namespace MediaTrackerTelegramBot.Features.TelegramWorker.Messages;

public sealed class HelpHandler() : CommandHandler("/help")
{
	private const string HelpText = """
	                                /listAll

	                                /listWithStatus

	                                /search name

	                                /duplicates [name]

	                                /setChatRole

	                                /getChatRole
	                                
	                                /dbInfo
	                                
	                                /migrations

	                                /help
	                                """;

	public override async Task HandleAsync(MessageContext context, CancellationToken ct) =>
		await context.Bot.SendMessage(context.ChatId, HelpText, cancellationToken: ct);
}
