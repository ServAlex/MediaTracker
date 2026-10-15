using MediaTrackerTelegramBot.Messaging.Commands;

namespace MediaTrackerTelegramBot.Features.ExternalIds.Add;

/// <summary>
/// Adds a title from an AniList, MyAnimeList or AniDB link, or from a name searched on AniList.
/// </summary>
public sealed class AddHandler(TitleAdder adder)
	: CommandHandler("/add", "Add a title by name, or from an AniList, MyAnimeList or AniDB link", "name or link")
{
	public override async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		var text = Arguments(context.Message);
		var addedBy = $"telegram:{context.Message.From?.Id}";

		var answer = text.Length == 0
			? AddPrompt.Usage
			: ExternalIdLinkParser.Parse(text) is var (source, id)
				? await adder.AddAsync(source, id, addedBy) ?? AddPrompt.NoEntry(source)
				: await adder.SearchAsync(text, addedBy) ?? AddPrompt.NothingFound(text);

		await answer.SendAsync(context.Bot, context.ChatId, ct);
	}
}
