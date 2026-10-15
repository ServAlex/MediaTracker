using MediaTrackerContracts.Titles;
using Telegram.Bot;
using Telegram.Bot.Types;
using MediaTrackerTelegramBot.Features.Titles.Lists;
using MediaTrackerTelegramBot.Messaging.Buttons;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;
using MediaTrackerTelegramBot.Features.Titles.Details;
using MediaTrackerTelegramBot.Features.Titles.Status;

namespace MediaTrackerTelegramBot.Features.Titles;

/// <summary>One title, as the bot shows it in a list or after a change.</summary>
public sealed class TitleMessageSender(Keyboards keyboards)
{
	/// <param name="note">An HTML line above the card, saying why it is shown.</param>
	public async Task SendAsync(ITelegramBotClient botClient, long chatId, TitleDto title, CancellationToken ct, string? note = null) =>
		await (await MessageAsync(title, note)).SendAsync(botClient, chatId, ct);

	/// <inheritdoc cref="SendAsync"/>
	public async Task<TitleListMessage> MessageAsync(TitleDto title, string? note = null) =>
		new(
			(note is null ? "" : $"{note}\n\n") +
			$"<b>{Escape(title.DisplayName)}</b> (<b>{title.Status}</b>)\n" +
			$"{Unlinked(title.MainSourceName)}\n" +
			$"{Escape(title.MainSourceLink)}",
			await keyboards.RowAsync([
				("Show details", new TitleDetailsData(title.Id)),
				("Set status ...", new TitleSetStatusShowMenuData(title.Id))
			]),
			new LinkPreviewOptions { IsDisabled = true });
}
