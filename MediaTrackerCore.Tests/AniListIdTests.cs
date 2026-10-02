using System.Net;
using System.Net.Http.Json;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Features.ExternalIds.AniList;
using MediaTrackerCore.Features.ExternalIds.ArmServer;
using MediaTrackerCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Tests;

[Collection(nameof(CoreCollection))]
public sealed class AniListIdTests(CoreFixture core)
{
	[Fact]
	public async Task Replaces_a_wrong_guess_with_the_chosen_entry_approved()
	{
		var chosen = AddEntry("Neko to Ryuu", 2026);
		var title = await AddTitleAsync(ResolutionState.Provisional, aniListId: NewId(), malId: 5);

		var response = await SetAsync(title.Id, chosen);

		Assert.Equal(new ApproveExternalIdsResultDto(title.Id, null),
			await response.Content.ReadFromJsonAsync<ApproveExternalIdsResultDto>(CoreFixture.Json));
		await using var db = core.NewContext();
		var set = await db.Titles.SingleAsync(t => t.Id == title.Id);
		Assert.Equal((chosen, ResolutionState.Approved, "test"), (set.ExternalIds.AniListId, set.ExternalIds.State, set.ExternalIds.ApprovedBy));
		// arm-server has no mapping for it, so the previous entry's MAL id must not survive
		Assert.Null(set.ExternalIds.MalId);
		Assert.Equal(2026, set.AiringYear);
		Assert.Contains("Neko to Ryuu", set.AlternativeNames);
	}

	[Fact]
	public async Task Takes_the_cross_mapped_ids_of_the_chosen_entry()
	{
		var chosen = AddEntry("Yani Neko", 2026);
		core.ArmServer.Mappings[chosen] = new ArmIds { AniList = chosen, MyAnimeList = 777, AniDb = 888 };
		var title = await AddTitleAsync(ResolutionState.NoMatch);

		await SetAsync(title.Id, chosen);

		await using var db = core.NewContext();
		var set = await db.Titles.SingleAsync(t => t.Id == title.Id);
		Assert.Equal((777, 888), (set.ExternalIds.MalId, set.ExternalIds.AniDbId));
	}

	[Fact]
	public async Task Merges_into_the_title_that_already_has_the_entry_approved()
	{
		var chosen = AddEntry("Mairimashita! Iruma-kun 4", 2026);
		var holder = await AddTitleAsync(ResolutionState.Approved, aniListId: chosen);
		var title = await AddTitleAsync(ResolutionState.NoMatch);

		var response = await SetAsync(title.Id, chosen);

		Assert.Equal(new ApproveExternalIdsResultDto(title.Id, holder.Id),
			await response.Content.ReadFromJsonAsync<ApproveExternalIdsResultDto>(CoreFixture.Json));
		await using var db = core.NewContext();
		Assert.False(await db.Titles.AnyAsync(t => t.Id == title.Id));
	}

	[Fact]
	public async Task Refuses_an_approved_title_an_unknown_entry_and_a_missing_title()
	{
		var approved = await AddTitleAsync(ResolutionState.Approved, aniListId: NewId());
		var unresolved = await AddTitleAsync(ResolutionState.NoMatch);

		Assert.Equal(HttpStatusCode.Conflict, (await SetAsync(approved.Id, AddEntry("Any", 2026))).StatusCode);
		Assert.Equal(HttpStatusCode.BadRequest, (await SetAsync(unresolved.Id, NewId())).StatusCode);
		Assert.Equal(HttpStatusCode.NotFound, (await SetAsync(Guid.NewGuid(), AddEntry("Any", 2026))).StatusCode);

		await using var db = core.NewContext();
		Assert.Equal(ResolutionState.NoMatch, (await db.Titles.SingleAsync(t => t.Id == unresolved.Id)).ExternalIds.State);
	}

	private static int NewId() => Random.Shared.Next(100_000, int.MaxValue);

	private int AddEntry(string romaji, int year)
	{
		var id = NewId();
		core.AniList.Entries[id] = new AniListMedia
		{
			Id = id,
			Title = new AniListTitle { Romaji = romaji },
			Format = "TV",
			SeasonYear = year,
			Season = "SUMMER"
		};
		return id;
	}

	private Task<HttpResponseMessage> SetAsync(Guid titleId, int aniListId) =>
		core.Client.PostAsJsonAsync($"/titles/{titleId}/anilist-id", new SetAniListIdDto(aniListId, "test"));

	private async Task<Title> AddTitleAsync(ResolutionState state, int? aniListId = null, int? malId = null)
	{
		var title = new Title
		{
			Id = Guid.NewGuid(),
			Name = "Chosen",
			ExternalIds = new ExternalIds { AniListId = aniListId, MalId = malId, State = state },
			Sources = [new TitleSource { Id = Guid.NewGuid(), IsPrimary = true, Names = ["Chosen"], RegisteredDate = DateTime.UtcNow }]
		};

		await using var db = core.NewContext();
		db.Titles.Add(title);
		await db.SaveChangesAsync();
		return title;
	}
}
