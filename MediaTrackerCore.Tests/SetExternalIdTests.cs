using System.Net;
using System.Net.Http.Json;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Features.ExternalIdFeature;
using MediaTrackerCore.Features.ExternalIdFeature.AniList;
using MediaTrackerCore.Features.ExternalIdFeature.ArmServer;
using MediaTrackerCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MediaTrackerCore.Tests;

[Collection(nameof(CoreCollection))]
public sealed class SetExternalIdTests(CoreFixture core)
{
	[Fact]
	public async Task Replaces_a_wrong_guess_with_the_chosen_entry_approved()
	{
		var chosen = AddEntry("Neko to Ryuu", 2026);
		var title = await AddTitleAsync(ResolutionState.Provisional, aniListId: NewId(), malId: 5,
			alternativeNames: ["Typed by hand"], externalNames: ["Wrong Guess"]);

		var response = await SetAsync(title.Id, chosen);

		Assert.Equal(new ApproveExternalIdsResultDto(title.Id, null),
			await response.Content.ReadFromJsonAsync<ApproveExternalIdsResultDto>(CoreFixture.Json));
		await using var db = core.NewContext();
		var set = await db.Titles.SingleAsync(t => t.Id == title.Id);
		Assert.Equal((chosen, ResolutionState.Approved, "test"), (set.ExternalIds.AniListId, set.ExternalIds.State, set.ExternalIds.ApprovedBy));
		// arm-server has no mapping for it, so the previous entry's MAL id must not survive
		Assert.Null(set.ExternalIds.MalId);
		Assert.Equal(2026, set.AiringYear);
		Assert.Equal(new DateTime(2026, 7, 4, 0, 0, 0, DateTimeKind.Utc), set.AiringStartDate);
		Assert.Equal(["Neko to Ryuu"], set.ExternalNames);
		Assert.Equal(["Typed by hand"], set.AlternativeNames);
	}

	[Fact]
	public async Task Finding_no_match_forgets_everything_the_previous_match_brought()
	{
		var title = await AddTitleAsync(ResolutionState.Provisional, aniListId: NewId(), malId: 5,
			alternativeNames: ["Typed by hand"], externalNames: ["Wrong Guess"]);
		await using (var seed = core.NewContext())
		{
			var stored = await seed.Titles.SingleAsync(t => t.Id == title.Id);
			(stored.AiringYear, stored.AiringSeason, stored.SequelDepth, stored.AiringStartDate) = (2020, AiringSeason.Fall, 3, DateTime.UtcNow);
			await seed.SaveChangesAsync();
		}

		await using (var scope = core.Services.CreateAsyncScope())
			await scope.ServiceProvider.GetRequiredService<IExternalIdResolver>().ResolveAsync(title.Id);

		await using var db = core.NewContext();
		var resolved = await db.Titles.SingleAsync(t => t.Id == title.Id);
		Assert.Equal(ResolutionState.NoMatch, resolved.ExternalIds.State);
		Assert.Equal(
			(null, null, null, null, null, null, (DateTime?)null),
			(resolved.ExternalIds.AniListId, resolved.ExternalIds.MalId, resolved.ExternalIds.AniDbId,
				resolved.AiringYear, resolved.AiringSeason, resolved.SequelDepth, resolved.AiringStartDate));
		Assert.Empty(resolved.ExternalNames);
		Assert.Equal(["Typed by hand"], resolved.AlternativeNames);
	}

	[Fact]
	public async Task The_title_is_shown_with_its_season_and_airing_year()
	{
		var chosen = AddEntry("Neko to Ryuu", 2026);
		var title = await AddTitleAsync(ResolutionState.NoMatch, parsedSeason: 2);

		await SetAsync(title.Id, chosen);

		var shown = await core.Client.GetFromJsonAsync<TitleDto>($"/titles/{title.Id}", CoreFixture.Json);
		Assert.Equal(("Chosen", "Chosen, s2 2026", AiringSeason.Summer, 2026),
			(shown!.Name, shown.DisplayName, shown.AiringSeason, shown.AiringYear));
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

	[Theory]
	[InlineData(ExternalIdSource.MyAnimeList)]
	[InlineData(ExternalIdSource.AniDb)]
	public async Task Finds_the_entry_of_a_mal_or_anidb_id_through_arm_server(ExternalIdSource source)
	{
		var chosen = AddEntry("Kusuriya no Hitorigoto", 2026);
		var otherId = NewId();
		core.ArmServer.Mappings[otherId] = new ArmIds { AniList = chosen, MyAnimeList = otherId, AniDb = otherId };
		var title = await AddTitleAsync(ResolutionState.NoMatch);

		var response = await SetAsync(title.Id, otherId, source);

		response.EnsureSuccessStatusCode();
		await using var db = core.NewContext();
		var set = await db.Titles.SingleAsync(t => t.Id == title.Id);
		Assert.Equal((chosen, ResolutionState.Approved), (set.ExternalIds.AniListId, set.ExternalIds.State));
	}

	[Fact]
	public async Task Refuses_a_mal_id_arm_server_cannot_map()
	{
		var title = await AddTitleAsync(ResolutionState.NoMatch);

		Assert.Equal(HttpStatusCode.BadRequest, (await SetAsync(title.Id, NewId(), ExternalIdSource.MyAnimeList)).StatusCode);

		await using var db = core.NewContext();
		Assert.Equal(ResolutionState.NoMatch, (await db.Titles.SingleAsync(t => t.Id == title.Id)).ExternalIds.State);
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
			Season = "SUMMER",
			StartDate = new AniListDate { Year = year, Month = 7, Day = 4 }
		};
		return id;
	}

	private Task<HttpResponseMessage> SetAsync(Guid titleId, int id, ExternalIdSource source = ExternalIdSource.AniList) =>
		core.Client.PostAsJsonAsync($"/titles/{titleId}/external-id", new SetExternalIdDto(source, id, "test"));

	private async Task<Title> AddTitleAsync(
		ResolutionState state,
		int? aniListId = null,
		int? malId = null,
		List<string>? alternativeNames = null,
		List<string>? externalNames = null,
		int parsedSeason = 1)
	{
		var title = new Title
		{
			Id = Guid.NewGuid(),
			Name = "Chosen",
			AlternativeNames = alternativeNames ?? [],
			ExternalNames = externalNames ?? [],
			ExternalIds = new ExternalIds { AniListId = aniListId, MalId = malId, State = state },
			Sources = [new TitleSource
			{
				Id = Guid.NewGuid(), IsPrimary = true, Names = ["Chosen"], ParsedSeason = parsedSeason, RegisteredDate = DateTime.UtcNow
			}]
		};

		await using var db = core.NewContext();
		db.Titles.Add(title);
		await db.SaveChangesAsync();
		return title;
	}
}
