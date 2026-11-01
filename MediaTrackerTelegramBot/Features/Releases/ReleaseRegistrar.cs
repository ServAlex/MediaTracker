using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using MediaTrackerContracts.TitleSources;
using Telegram.Bot;
using MediaTrackerTelegramBot.Features.Titles;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.Releases;

/// <summary>
/// Puts a forwarded release on its title — joining an existing one or registering a new one — sets
/// the chat's status, and answers with the title's card.
/// </summary>
public sealed class ReleaseRegistrar(ICoreApi api, TitleMessageSender titleMessages)
{
	/// <param name="titleId">The title the release belongs to; null for a new one.</param>
	/// <param name="name">What a new title is called.</param>
	/// <param name="status">What the chat's role sets; null for the default role, which leaves the status alone.</param>
	/// <param name="note">An HTML line heading the reply.</param>
	public async Task RegisterAsync(
		ITelegramBotClient bot,
		long chatId,
		Guid? titleId,
		string name,
		CreateTitleSourceDto source,
		TitleStatus? status,
		CancellationToken ct,
		string? note = null)
	{
		List<string> notes = note is null ? [] : [note];
		Guid id;

		if (titleId is { } existing)
		{
			id = existing;

			// A later episode from a channel already a source moves that source to it: the post
			// forwarded last is where watching resumes. What was parsed stays the first post's.
			var sources = await api.GetSourcesForTitle(existing);
			if (sources.FirstOrDefault(s => s.ChannelId == source.ChannelId) is { } known)
			{
				if (known.Link == source.Link &&
					(ReleaseSource.LinksPost(source) || known.OriginalDate == source.OriginalDate))
				{
					notes.Add("<i>Already has this post.</i>");
				}
				else
				{
					await api.SetSourcePost(known.Id, new SourcePostDto(
						source.Link,
						source.ReleaserName,
						source.OriginalDate));
					notes.Add("<i>Updated the post from this channel.</i>");
				}
			}
			else
			{
				await api.CreateSource(existing, source);
				notes.Add("<i>Added as a source to an existing title.</i>");
			}
		}
		else
		{
			var created = await api.CreateTitle(
				new CreateTitleDto(name, status ?? TitleStatus.NotDecided, [], [], [], [source]));
			id = created.Id;
			notes.Add("<i>Registered as a new title.</i>");
		}

		var title = await api.GetTitle(id);
		if (titleId is not null && status is { } wanted && title.Status != wanted)
		{
			await api.SetTitleStatus(id, new SetTitleStatusDto(wanted));
			notes.Add($"{title.Status} -> <b>{wanted}</b>");
			title = title with { Status = wanted };
		}

		if (status is null && source.Names.Count > 0) notes.Add(Parsed(source));

		await titleMessages.SendAsync(bot, chatId, title, ct, string.Join("\n", notes));
	}

	/// <summary>What the model read from the post, for a chat that only registers.</summary>
	private static string Parsed(CreateTitleSourceDto source) =>
		(source.Names.Count > 1 ? $"names:\n{Escape(string.Join("\n", source.Names))}\n" : "") +
		$"season: {source.ParsedSeason}, year: {source.Year?.ToString() ?? "not stated"}";
}
