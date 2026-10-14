using MediaTrackerContracts;
using Telegram.Bot;
using Telegram.Bot.Types;
using MediaTrackerTelegramBot.Features.Inline;
using MediaTrackerTelegramBot.Messaging.Commands;

namespace MediaTrackerTelegramBot.Features.Titles.Lists;

/// <summary>
/// Searches for what was picked from the bot's suggestions, or typed after "@bot" and sent as is.
/// A reply to a prompt is the prompt's, so this sits after them.
/// </summary>
public sealed class ViaBotSearchHandler(
	TitleListPresenter presenter, BotIdentity identity, ICoreApi api, TitleMessageSender cards) : IMessageHandler
{
	public int Order => 2;

	// Whose bot or mention it is needs Telegram, so that is settled in HandleAsync.
	public bool Matches(Message message) =>
		message.Text is { } text && (message.ViaBot is not null || text.StartsWith('@'));

	public async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		var me = await identity.GetAsync(context.Bot, ct);
		var text = context.Message.Text!;
		var mention = $"@{me.Username}";

		string query;
		if (context.Message.ViaBot?.Id == me.Id)
			query = text.Trim();
		else if (text.StartsWith(mention, StringComparison.OrdinalIgnoreCase))
			query = text[mention.Length..].Trim();
		else
			return;

		if (PickedTitle.Of(context.Message) is { } picked)
		{
			await cards.SendAsync(context.Bot, context.ChatId, await api.GetTitle(picked), ct);
			return;
		}

		if (query.Length == 0)
		{
			await context.Bot.SendMessage(context.ChatId, "Type a name or #tag after the bot's name",
				replyMarkup: SearchButton.Keyboard, cancellationToken: ct);
			return;
		}

		var list = await presenter.RenderAsync(query, status: null, page: 0);

		await list.SendAsync(context.Bot, context.ChatId, ct);
	}
}
