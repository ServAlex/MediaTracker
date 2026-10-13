using System.Net;
using System.Net.Http.Json;
using MediaTrackerContracts.TitleSources;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Tests;

/// <summary>A source's kept post can be read back and parsed again; the parse replaces only what parsing gives.</summary>
[Collection(nameof(CoreCollection))]
public sealed class ReparseSourceTests(CoreFixture core)
{
	[Fact]
	public async Task A_single_source_read_carries_its_post_and_a_list_does_not()
	{
		var source = await AddSourceAsync();

		var one = await core.Client.GetFromJsonAsync<TitleSourceDto>($"/title-sources/{source.Id}", CoreFixture.Json);
		var all = await core.Client.GetFromJsonAsync<List<TitleSourceDto>>($"/titles/{source.TitleId}/sources", CoreFixture.Json);

		Assert.Equal("#Neko_to_Ryuu_MVO the post", one!.PostText);
		Assert.Null(Assert.Single(all!).PostText);
	}

	[Fact]
	public async Task A_parse_replaces_names_season_year_and_tags_only()
	{
		var source = await AddSourceAsync();

		var response = await core.Client.PostAsJsonAsync($"/title-sources/{source.Id}/parsed",
			new ParsedSourceDto(["Кіт і Дракон", "Neko to Ryuu"], 2, 2026, ["#Neko_to_Ryuu_MVO"]), CoreFixture.Json);

		Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
		await using var db = core.NewContext();
		var after = await db.TitleSources.AsNoTracking().SingleAsync(s => s.Id == source.Id);
		Assert.Equal(["Кіт і Дракон", "Neko to Ryuu"], after.Names);
		Assert.Equal((2, 2026), (after.ParsedSeason, after.Year));
		Assert.Equal(["#Neko_to_Ryuu_MVO"], after.Tags);
		Assert.Equal(("Рідний Голос", "https://t.me/ridnyiholos/10803", "#Neko_to_Ryuu_MVO the post"), (after.ReleaserName, after.Link, after.PostText));
	}

	[Fact]
	public async Task An_unknown_source_is_not_found()
	{
		var response = await core.Client.PostAsJsonAsync($"/title-sources/{Guid.NewGuid()}/parsed",
			new ParsedSourceDto(["Name"], 1, null, []), CoreFixture.Json);

		Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
	}

	private async Task<TitleSource> AddSourceAsync()
	{
		var source = new TitleSource
		{
			Id = Guid.NewGuid(),
			IsPrimary = true,
			ReleaserName = "Рідний Голос",
			Link = "https://t.me/ridnyiholos/10803",
			ChannelId = "ridnyiholos",
			OriginalDate = DateTime.UtcNow,
			Names = ["Кіт і Дракон", "Neko to Ryuu MVO"],
			ParsedSeason = 1,
			Tags = ["#Кіт_і_Дракон_MVO"],
			RegisteredDate = DateTime.UtcNow,
			PostText = "#Neko_to_Ryuu_MVO the post"
		};
		await using var db = core.NewContext();
		db.Titles.Add(new Title { Id = Guid.NewGuid(), Name = "Котодракон", Sources = [source] });
		await db.SaveChangesAsync();
		return source;
	}
}
