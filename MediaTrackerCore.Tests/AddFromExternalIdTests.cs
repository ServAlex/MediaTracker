using System.Net;
using System.Net.Http.Json;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Features.ExternalIdFeature.AniList;
using MediaTrackerCore.Features.ExternalIdFeature.ArmServer;
using MediaTrackerCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Tests;

[Collection(nameof(CoreCollection))]
public sealed class AddFromExternalIdTests(CoreFixture core)
{
	[Fact]
	public async Task Adds_an_approved_title_named_after_the_entry()
	{
		var entry = AddEntry("Neko to Ryuu", english: "The Cat and the Dragon");

		var added = await AddAsync(ExternalIdSource.AniList, entry);

		Assert.False(added.AlreadyTracked);
		await using var db = core.NewContext();
		var title = await db.Titles.Include(t => t.Sources).SingleAsync(t => t.Id == added.TitleId);
		Assert.Equal(("The Cat and the Dragon", TitleStatus.NotDecided), (title.Name, title.Status));
		Assert.Equal((entry, ResolutionState.Approved, "test"), (title.ExternalIds.AniListId, title.ExternalIds.State, title.ExternalIds.ApprovedBy));
		Assert.Equal((2026, AiringSeason.Summer), (title.AiringYear, title.AiringSeason));
		Assert.Equal(["Neko to Ryuu", "The Cat and the Dragon"], title.ExternalNames);
		Assert.Empty(title.Sources);
	}

	[Theory]
	[InlineData(ExternalIdSource.MyAnimeList)]
	[InlineData(ExternalIdSource.AniDb)]
	public async Task Finds_the_entry_of_a_mal_or_anidb_id_through_arm_server(ExternalIdSource source)
	{
		var entry = AddEntry("Yani Neko");
		var otherId = NewId();
		core.ArmServer.Mappings[otherId] = new ArmIds { AniList = entry, MyAnimeList = otherId, AniDb = otherId };

		var added = await AddAsync(source, otherId);

		await using var db = core.NewContext();
		Assert.Equal(entry, (await db.Titles.SingleAsync(t => t.Id == added.TitleId)).ExternalIds.AniListId);
	}

	[Fact]
	public async Task Answers_with_the_title_that_already_has_the_entry_approved()
	{
		var entry = AddEntry("Mairimashita! Iruma-kun 4");
		var holder = await AddTitleAsync(entry, ResolutionState.Approved);

		var added = await AddAsync(ExternalIdSource.AniList, entry);

		Assert.Equal(new AddedTitleDto(holder, AlreadyTracked: true), added);
		await using var db = core.NewContext();
		Assert.Equal(1, await db.Titles.CountAsync(t => t.ExternalIds.AniListId == entry));
	}

	[Fact]
	public async Task Adds_beside_a_title_that_holds_the_entry_only_provisionally()
	{
		var entry = AddEntry("Kusuriya no Hitorigoto");
		var guess = await AddTitleAsync(entry, ResolutionState.Provisional);

		var added = await AddAsync(ExternalIdSource.AniList, entry);

		Assert.False(added.AlreadyTracked);
		Assert.NotEqual(guess, added.TitleId);
		await using var db = core.NewContext();
		Assert.Equal(ResolutionState.Provisional, (await db.Titles.SingleAsync(t => t.Id == guess)).ExternalIds.State);
		Assert.Equal(ResolutionState.Approved, (await db.Titles.SingleAsync(t => t.Id == added.TitleId)).ExternalIds.State);
	}

	[Theory]
	[InlineData(ExternalIdSource.AniList)]
	[InlineData(ExternalIdSource.MyAnimeList)]
	public async Task Refuses_an_id_with_no_anilist_entry_and_adds_nothing(ExternalIdSource source)
	{
		var unknown = NewId();
		await using var before = core.NewContext();
		var count = await before.Titles.CountAsync();

		var response = await core.Client.PostAsJsonAsync("/titles/from-external-id", new AddTitleFromExternalIdDto(source, unknown, "test"));

		Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
		await using var db = core.NewContext();
		Assert.Equal(count, await db.Titles.CountAsync());
	}

	private static int NewId() => Random.Shared.Next(100_000, int.MaxValue);

	private int AddEntry(string romaji, string? english = null)
	{
		var id = NewId();
		core.AniList.Entries[id] = new AniListMedia
		{
			Id = id,
			Title = new AniListTitle { Romaji = romaji, English = english },
			Format = "TV",
			SeasonYear = 2026,
			Season = "SUMMER"
		};
		return id;
	}

	private async Task<AddedTitleDto> AddAsync(ExternalIdSource source, int id)
	{
		var response = await core.Client.PostAsJsonAsync("/titles/from-external-id", new AddTitleFromExternalIdDto(source, id, "test"));
		response.EnsureSuccessStatusCode();
		return (await response.Content.ReadFromJsonAsync<AddedTitleDto>(CoreFixture.Json))!;
	}

	private async Task<Guid> AddTitleAsync(int aniListId, ResolutionState state)
	{
		var title = new Title
		{
			Id = Guid.NewGuid(),
			Name = "Existing",
			ExternalIds = new ExternalIds { AniListId = aniListId, State = state },
			Sources = [new TitleSource { Id = Guid.NewGuid(), IsPrimary = true, Names = ["Existing"], RegisteredDate = DateTime.UtcNow, Link = "https://t.me/team/1", ReleaserName = "team", ChannelId = "team", OriginalDate = DateTime.UtcNow }]
		};

		await using var db = core.NewContext();
		db.Titles.Add(title);
		await db.SaveChangesAsync();
		return title.Id;
	}
}
