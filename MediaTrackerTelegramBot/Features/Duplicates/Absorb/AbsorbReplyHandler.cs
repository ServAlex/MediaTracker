using System.Text;
using MediaTrackerContracts;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using MediaTrackerTelegramBot.Features.Inline;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Commands;

namespace MediaTrackerTelegramBot.Features.Duplicates.Absorb;

/// <summary>
/// The other half of <see cref="AbsorbPromptHandler"/>: the reply must be a title picked
/// from the suggestions. Nothing merges yet; it asks which way.
/// </summary>
public sealed class AbsorbReplyHandler(ICoreApi api, Keyboards keyboards, BotIdentity identity)
	: PromptReplyHandler(ReplyPrompt.Absorb)
{
	protected override async Task HandleAsync(Guid titleId, MessageContext context, CancellationToken ct)
	{
		if (PickedTitle.Of(context.Message) is not { } picked)
		{
			// Most likely a title picked without the '%', which posts its name alone.
			var me = await identity.GetAsync(context.Bot, ct);
			await context.Bot.SendMessage(
				context.ChatId,
				$"Type @{me.Username} % and the start of title name, then pick the title",
				cancellationToken: ct);
			return;
		}

		if (picked == titleId)
		{
			await context.Bot.SendMessage(context.ChatId, "That is the same title", cancellationToken: ct);
			return;
		}

		var pair = new TitlePair(await api.GetTitle(titleId), await api.GetTitle(picked));

		var text = new StringBuilder("<b>Merge these titles?</b>\n\n");
		pair.AppendTo(text);
		text.AppendLine();
		text.Append("The arrow points at the title that stays.");

		await context.Bot.SendMessage(
			context.ChatId,
			text.ToString(),
			parseMode: ParseMode.Html,
			replyMarkup: await keyboards.KeyboardAsync(MergeButtons.Confirmation(pair, context.Message.ReplyToMessage!.MessageId)),
			cancellationToken: ct);
	}
}
