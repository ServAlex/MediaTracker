using System.Net.Http.Json;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Features.ExternalIdFeature.AniList;
using MediaTrackerCore.Tests.Infrastructure;

namespace MediaTrackerCore.Tests;

[Collection(nameof(CoreCollection))]
public sealed class AniListSearchTests(CoreFixture core)
{
	[Fact]
	public async Task Ranks_a_name_the_query_begins_above_one_only_spelled_close_to_it()
	{
		var close = AddEntry("Fire Force");
		var sequel = AddEntry("Sousou no Frieren 2nd Season", english: "Frieren: Beyond Journey's End Season 2");
		var first = AddEntry("Sousou no Frieren", english: "Frieren: Beyond Journey's End");
		core.AniList.SearchResults["Frieren"] = [close, sequel, first];

		var found = await SearchAsync("Frieren");

		Assert.Equal([first, sequel, close], found.Select(e => e.AniListId));
	}

	[Fact]
	public async Task Keeps_aniList_order_between_equal_scores_and_shows_five()
	{
		var ids = Enumerable.Range(0, 7).Select(_ => AddEntry("Same Name")).ToList();
		core.AniList.SearchResults["Same Name"] = ids;

		var found = await SearchAsync("Same Name");

		Assert.Equal(ids.Take(5), found.Select(e => e.AniListId));
	}

	[Fact]
	public async Task Names_the_title_that_has_an_entry_approved_and_not_one_holding_it_provisionally()
	{
		var approved = AddEntry("Kusuriya no Hitorigoto");
		var provisional = AddEntry("Kusuriya no Hitorigoto 2nd Season");
		var holder = await AddTitleAsync(approved, ResolutionState.Approved);
		await AddTitleAsync(provisional, ResolutionState.Provisional);
		core.AniList.SearchResults["Kusuriya"] = [approved, provisional];

		var found = await SearchAsync("Kusuriya");

		Assert.Equal(
			[new AniListEntryDto(approved, "Kusuriya no Hitorigoto", 2026, "TV", holder), new AniListEntryDto(provisional, "Kusuriya no Hitorigoto 2nd Season", 2026, "TV", null)],
			found);
	}

	private async Task<List<AniListEntryDto>> SearchAsync(string query) =>
		(await core.Client.GetFromJsonAsync<List<AniListEntryDto>>($"/anilist/search?query={Uri.EscapeDataString(query)}", CoreFixture.Json))!;

	private int AddEntry(string romaji, string? english = null)
	{
		var id = Random.Shared.Next(100_000, int.MaxValue);
		core.AniList.Entries[id] = new AniListMedia
		{
			Id = id,
			Title = new AniListTitle { Romaji = romaji, English = english },
			Format = "TV",
			SeasonYear = 2026
		};
		return id;
	}

	private async Task<Guid> AddTitleAsync(int aniListId, ResolutionState state)
	{
		var title = new Title
		{
			Id = Guid.NewGuid(),
			Name = "Existing",
			ExternalIds = new ExternalIds { AniListId = aniListId, State = state }
		};

		await using var db = core.NewContext();
		db.Titles.Add(title);
		await db.SaveChangesAsync();
		return title.Id;
	}
}
