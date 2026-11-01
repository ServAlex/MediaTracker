using Microsoft.Extensions.DependencyInjection;
using Telegram.Bot;
using Telegram.Bot.Types.ReplyMarkups;
using MediaTrackerTelegramBot.Features.ChatRoles;
using MediaTrackerTelegramBot.Features.DevTools;
using MediaTrackerTelegramBot.Features.Duplicates;
using MediaTrackerTelegramBot.Features.ExternalIds.Add;
using MediaTrackerTelegramBot.Features.Inline;
using MediaTrackerTelegramBot.Features.Titles.Lists;
using MediaTrackerTelegramBot.Features.Titles.StatusReview;

namespace MediaTrackerTelegramBot.Messaging.Commands;

/// <summary>
/// A menu entry standing for several commands, which answers with their list. Keeps the menu
/// short enough to see at once; the commands themselves still work typed or tapped.
/// </summary>
/// <param name="position">Where it sits in the menu.</param>
/// <param name="members">Its commands, in the order they are listed.</param>
public abstract class CommandGroupHandler(
	IServiceProvider services,
	string command,
	string description,
	int position,
	params Type[] members) : CommandHandler(command, description)
{
	public IReadOnlyList<Type> Members => members;

	public int Position => position;

	/// <summary>Buttons under the list, for what is quicker tapped than typed.</summary>
	protected virtual InlineKeyboardMarkup? Keyboard => null;

	public override bool Suggested => true;

	public override async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		// Resolved here rather than injected, as /help does: this handler is one of them.
		var commands = services.GetServices<IMessageHandler>().OfType<CommandHandler>().ToDictionary(c => c.GetType());

		var lines = members.Select(m => commands[m]).Select(c => $"{c.Usage} — {c.Description}");

		await context.Bot.SendMessage(context.ChatId, string.Join("\n\n", lines), replyMarkup: Keyboard, cancellationToken: ct);
	}
}

public sealed class ListGroupHandler(IServiceProvider services) : CommandGroupHandler(
	services, "/list", "List and search titles", 0,
	typeof(ListAllHandler), typeof(ListWithStatusHandler), typeof(SearchHandler))
{
	protected override InlineKeyboardMarkup Keyboard => SearchButton.Keyboard;
}

public sealed class RegisterGroupHandler(IServiceProvider services) : CommandGroupHandler(
	services, "/register", "Add titles, sort out their statuses, ids and duplicates", 1,
	typeof(AddHandler), typeof(StatusReviewHandler), typeof(ListPendingIdHandler), typeof(DuplicatesHandler), typeof(ListNoIdHandler), typeof(ListMultipleSourcesHandler));

public sealed class AdminGroupHandler(IServiceProvider services) : CommandGroupHandler(
	services, "/admin", "Chat role, diagnostics and help", 2,
	typeof(GetChatRoleHandler), typeof(SetChatRoleHandler), typeof(SystemHandler), typeof(RequestLimitsHandler), typeof(DbInfoHandler), typeof(MigrationsHandler),
	typeof(HelpHandler));
