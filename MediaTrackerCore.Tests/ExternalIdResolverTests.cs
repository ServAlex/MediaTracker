using System.Net.Http.Json;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Features.ExternalIdFeature;
using MediaTrackerCore.Features.ExternalIdFeature.AniList;
using MediaTrackerCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MediaTrackerCore.Tests;

/// <summary>The resolution job's own decisions; scoring itself is weighed in DuplicateScorerTests' labelled pairs.</summary>
[Collection(nameof(CoreCollection))]
public sealed class ExternalIdResolverTests(CoreFixture core)
{
	[Fact]
	public async Task Writes_the_entry_found_provisionally_and_keeps_what_it_considered()
	{
		var name = $"Hikaru ga Shinda Natsu {Guid.NewGuid():N}"[..32];
		var entry = AddEntry(name, 2025);
		var title = await AddTitleAsync(ResolutionState.Unresolved, sourceNames: [name]);

		await ResolveAsync(title.Id);

		var resolved = await ReadAsync(title.Id);
		Assert.Equal((ResolutionState.Provisional, entry), (resolved.ExternalIds.State, resolved.ExternalIds.AniListId));
		Assert.Equal((2025, AiringSeason.Summer), (resolved.AiringYear, resolved.AiringSeason));
		Assert.Equal(entry, Assert.Single(resolved.ResolutionCandidates).AniListId);
	}

	[Fact]
	public async Task Finding_no_match_forgets_everything_the_previous_match_brought()
	{
		var title = await AddTitleAsync(ResolutionState.Provisional, aniListId: 1, malId: 5,
			alternativeNames: ["Typed by hand"], externalNames: ["Wrong Guess"]);
		await using (var seed = core.NewContext())
		{
			var stored = await seed.Titles.SingleAsync(t => t.Id == title.Id);
			(stored.AiringYear, stored.AiringSeason, stored.SequelDepth, stored.AiringStartDate) = (2020, AiringSeason.Fall, 3, DateTime.UtcNow);
			await seed.SaveChangesAsync();
		}

		await ResolveAsync(title.Id);

		var resolved = await ReadAsync(title.Id);
		Assert.Equal(ResolutionState.NoMatch, resolved.ExternalIds.State);
		Assert.Equal(
			(null, null, null, null, null, null, null),
			(resolved.ExternalIds.AniListId, resolved.ExternalIds.MalId, resolved.ExternalIds.AniDbId,
				resolved.AiringYear, resolved.AiringSeason, resolved.SequelDepth, resolved.AiringStartDate));
		Assert.Empty(resolved.ExternalNames);
		Assert.Equal(["Typed by hand"], resolved.AlternativeNames);
	}

	[Fact]
	public async Task Leaves_an_approved_id_alone()
	{
		var name = $"Kaoru Hana wa Rin to Saku {Guid.NewGuid():N}"[..36];
		AddEntry(name, 2025);
		var title = await AddTitleAsync(ResolutionState.Approved, aniListId: 7, sourceNames: [name]);

		await ResolveAsync(title.Id);

		var after = await ReadAsync(title.Id);
		Assert.Equal((ResolutionState.Approved, 7), (after.ExternalIds.State, after.ExternalIds.AniListId));
	}

	[Fact]
	public async Task Searches_only_with_names_AniList_can_hold()
	{
		var name = $"Jidou Hanbaiki {Guid.NewGuid():N}"[..30];
		var title = await AddTitleAsync(ResolutionState.Unresolved, sourceNames: ["Я переродився в торговий автомат", name]);

		await ResolveAsync(title.Id);

		Assert.Contains(name, core.AniList.Searches);
		Assert.DoesNotContain(core.AniList.Searches, s => s.StartsWith("Я переродився"));
	}

	[Fact]
	public async Task Searches_with_the_season_the_release_states()
	{
		var name = $"Kaiju Story {Guid.NewGuid():N}"[..28];
		AddEntry(name, 2023);
		var third = AddEntry($"{name} 3", 2026, english: $"{name} Season 3");
		var title = await AddTitleAsync(ResolutionState.Unresolved, sourceNames: [name], parsedSeason: 3);

		await ResolveAsync(title.Id);

		Assert.Contains($"{name} 3", core.AniList.Searches);
		Assert.Equal(third, (await ReadAsync(title.Id)).ExternalIds.AniListId);
	}

	[Fact]
	public async Task A_tie_for_first_is_left_for_a_human_with_its_candidates()
	{
		var name = $"Date A Bullet {Guid.NewGuid():N}"[..28];
		var first = AddEntry(name, 2020);
		var second = AddEntry(name, 2020);
		var title = await AddTitleAsync(ResolutionState.Unresolved, sourceNames: [name]);

		await ResolveAsync(title.Id);

		var dto = (await core.Client.GetFromJsonAsync<TitleDto>($"/titles/{title.Id}", CoreFixture.Json))!;
		Assert.Equal((ResolutionState.NoMatch, true), (dto.ExternalIds.State, dto.ExternalIds.Tied));

		var candidates = (await core.Client.GetFromJsonAsync<List<ExternalIdCandidateDto>>(
			$"/titles/{title.Id}/external-id-candidates", CoreFixture.Json))!;
		Assert.Equal(new[] { first, second }.Order(), candidates.Select(c => c.AniListId).Order());
		Assert.Equal(candidates[0].Score, candidates[1].Score);
	}

	private async Task ResolveAsync(Guid titleId)
	{
		await using var scope = core.Services.CreateAsyncScope();
		await scope.ServiceProvider.GetRequiredService<IExternalIdResolver>().ResolveAsync(titleId);
	}

	private async Task<Title> ReadAsync(Guid id)
	{
		await using var db = core.NewContext();
		return await db.Titles.AsNoTracking().SingleAsync(t => t.Id == id);
	}

	private int AddEntry(string romaji, int year, string? english = null)
	{
		var id = Random.Shared.Next(100_000, int.MaxValue);
		core.AniList.Entries[id] = new AniListMedia
		{
			Id = id,
			Title = new AniListTitle { Romaji = romaji, English = english },
			Format = "TV",
			SeasonYear = year,
			Season = "SUMMER",
			StartDate = new AniListDate { Year = year, Month = 7, Day = 5 }
		};
		return id;
	}

	private async Task<Title> AddTitleAsync(
		ResolutionState state,
		int? aniListId = null,
		int? malId = null,
		List<string>? alternativeNames = null,
		List<string>? externalNames = null,
		List<string>? sourceNames = null,
		int parsedSeason = 1)
	{
		var title = new Title
		{
			Id = Guid.NewGuid(),
			Name = sourceNames?[0] ?? "Unfindable",
			AlternativeNames = alternativeNames ?? [],
			ExternalNames = externalNames ?? [],
			ExternalIds = new ExternalIds { AniListId = aniListId, MalId = malId, State = state },
			Sources = [new TitleSource
			{
				Id = Guid.NewGuid(), IsPrimary = true, Names = sourceNames ?? ["Unfindable"], ParsedSeason = parsedSeason,
				RegisteredDate = DateTime.UtcNow, Link = "https://t.me/team/1", ReleaserName = "team", ChannelId = "team", OriginalDate = DateTime.UtcNow
			}]
		};

		await using var db = core.NewContext();
		db.Titles.Add(title);
		await db.SaveChangesAsync();
		return title;
	}
}
