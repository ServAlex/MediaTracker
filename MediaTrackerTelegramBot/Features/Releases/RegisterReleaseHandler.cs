using System.Net;
using Refit;
using Telegram.Bot;
using MediaTrackerTelegramBot.Messaging.Buttons;
using MediaTrackerTelegramBot.Messaging.Callbacks;

namespace MediaTrackerTelegramBot.Features.Releases;

/// <summary>The title picked for a forward that matched several, or a new one.</summary>
public sealed class RegisterReleaseHandler(ReleaseRegistrar registrar) : CallbackHandler<RegisterReleaseData>
{
	protected override async Task HandleAsync(RegisterReleaseData data, CallbackContext context, CancellationToken ct)
	{
		// One pick per prompt: a second press of "new title" would register it twice.
		await context.Bot.EditMessageReplyMarkup(context.ChatId, context.MessageId, replyMarkup: null, cancellationToken: ct);

		try
		{
			await registrar.RegisterAsync(context.Bot, context.ChatId, data.TitleId, data.Name, data.Source, data.Status, ct);
		}
		catch (ApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
		{
			await context.Bot.SendMessage(context.ChatId, "That title no longer exists", cancellationToken: ct);
		}
	}
}
