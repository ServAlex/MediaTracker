using MediaTracker.Ai.RequestQuota;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using MediaTrackerTelegramBot.Messaging.Commands;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.DevTools;

/// <summary>The free-model requests left today, which every forward spends one of.</summary>
public sealed class RequestLimitsHandler(IRequestQuota quota)
	: CommandHandler("/requestLimits", "Show OpenRouter's free requests left today")
{
	public override async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		string text;
		try
		{
			text = await quota.GetAsync(ct) is { } daily
				? $"free requests today: <b>{daily.Remaining}</b> of {daily.Limit} left, {daily.Used} used\n" +
				  $"resets at {daily.ResetsAt:HH:mm} UTC, in {Until(daily.ResetsAt - DateTimeOffset.UtcNow)}"
				: "OpenRouter reports no daily free-request quota for this key.";
		}
		catch (Exception e) when (e is not OperationCanceledException)
		{
			text = $"OpenRouter unreachable: {Escape(e.Message)}";
		}

		await context.Bot.SendMessage(context.ChatId, text, parseMode: ParseMode.Html, cancellationToken: ct);
	}

	private static string Until(TimeSpan left) =>
		left.TotalHours >= 1 ? $"{(int)left.TotalHours} h {left.Minutes} min" : $"{Math.Max(0, left.Minutes)} min";
}
