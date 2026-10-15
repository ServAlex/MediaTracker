using System.Net;
using MediaTrackerContracts;
using MediaTrackerContracts.Titles;
using Refit;
using MediaTrackerTelegramBot.Features.Titles;
using MediaTrackerTelegramBot.Features.Titles.Details;
using MediaTrackerTelegramBot.Features.Titles.Lists;
using MediaTrackerTelegramBot.Messaging.Buttons;

namespace MediaTrackerTelegramBot.Features.ExternalIds.Add;

/// <summary>Adds a title for an entry, or finds the entries a name could mean.</summary>
public sealed class TitleAdder(ICoreApi api, TitleDetailsView view, TitleMessageSender titleMessages, Keyboards keyboards)
{
	/// <summary>
	/// The new title's details; a title already tracked gets its short card, with details a button
	/// away. Null when AniList has no entry for the id.
	/// </summary>
	public async Task<TitleListMessage?> AddAsync(ExternalIdSource source, int id, string addedBy)
	{
		AddedTitleDto added;
		try
		{
			added = await api.AddTitleFromExternalId(new AddTitleFromExternalIdDto(source, id, addedBy));
		}
		catch (ApiException e) when (e.StatusCode == HttpStatusCode.BadRequest)
		{
			return null;
		}

		return added.AlreadyTracked
			? await titleMessages.MessageAsync(
				await api.GetTitle(added.TitleId),
				"<i>Already tracked: this title has the same AniList id approved.</i>")
			: await view.MessageAsync(added.TitleId, "<i>Added.</i>");
	}

	/// <summary>
	/// The one entry AniList finds for the name, added; when it finds several, the best of them to
	/// pick from. Null when it finds none.
	/// </summary>
	public async Task<TitleListMessage?> SearchAsync(string query, string addedBy) =>
		await api.SearchAniList(query) switch
		{
			[] => null,
			[var only] => await AddAsync(ExternalIdSource.AniList, only.AniListId, addedBy),
			var found => await AddPrompt.MessageAsync(query, found, keyboards)
		};
}
