using System.Net;
using System.Net.Http.Json;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Tests;

/// <summary>Renaming and tagging write their own column, leaving what a job wrote meanwhile.</summary>
[Collection(nameof(CoreCollection))]
public sealed class TitleEditTests(CoreFixture core)
{
	[Fact]
	public async Task Renaming_keeps_names_added_since_the_title_was_read()
	{
		var id = await AddTitleAsync();
		await AddAlternativeNameAsync(id, "Found by a job");

		await core.Client.PostAsJsonAsync($"/titles/{id}/name", new RenameTitleDto("Renamed"), CoreFixture.Json);

		var title = await ReadAsync(id);
		Assert.Equal("Renamed", title.Name);
		Assert.Equal(["Found by a job"], title.AlternativeNames);
	}

	[Fact]
	public async Task Tagging_keeps_names_added_since_the_title_was_read()
	{
		var id = await AddTitleAsync("#one");
		await AddAlternativeNameAsync(id, "Found by a job");

		await core.Client.PostAsJsonAsync($"/titles/{id}/tags", new TitleTagDto("#two"), CoreFixture.Json);
		await core.Client.DeleteAsync($"/titles/{id}/tags?tag={Uri.EscapeDataString("#one")}");

		var title = await ReadAsync(id);
		Assert.Equal(["#two"], title.Tags);
		Assert.Equal(["Found by a job"], title.AlternativeNames);
	}

	[Fact]
	public async Task A_tag_the_title_has_in_another_case_is_not_added_again()
	{
		var id = await AddTitleAsync("#Clevatess");

		var response = await core.Client.PostAsJsonAsync($"/titles/{id}/tags", new TitleTagDto("#clevatess"), CoreFixture.Json);

		Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
		Assert.Equal(["#Clevatess"], (await ReadAsync(id)).Tags);
	}

	[Fact]
	public async Task Removing_a_tag_the_title_lacks_changes_nothing()
	{
		var id = await AddTitleAsync("#one");

		var response = await core.Client.DeleteAsync($"/titles/{id}/tags?tag={Uri.EscapeDataString("#two")}");

		Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
		Assert.Equal(["#one"], (await ReadAsync(id)).Tags);
	}

	[Fact]
	public async Task An_unknown_title_is_not_found()
	{
		var id = Guid.NewGuid();

		var responses = await Task.WhenAll(
			core.Client.PostAsJsonAsync($"/titles/{id}/name", new RenameTitleDto("Renamed"), CoreFixture.Json),
			core.Client.PostAsJsonAsync($"/titles/{id}/tags", new TitleTagDto("#one"), CoreFixture.Json),
			core.Client.DeleteAsync($"/titles/{id}/tags?tag=one"));

		Assert.All(responses, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
	}

	private async Task<Guid> AddTitleAsync(params List<string> tags)
	{
		var id = Guid.NewGuid();
		await using var db = core.NewContext();
		db.Titles.Add(new Title { Id = id, Name = "Original", Tags = tags });
		await db.SaveChangesAsync();
		return id;
	}

	private async Task AddAlternativeNameAsync(Guid id, string name)
	{
		await using var db = core.NewContext();
		var title = await db.Titles.SingleAsync(t => t.Id == id);
		title.AlternativeNames.Add(name);
		await db.SaveChangesAsync();
	}

	private async Task<Title> ReadAsync(Guid id)
	{
		await using var db = core.NewContext();
		return await db.Titles.AsNoTracking().SingleAsync(t => t.Id == id);
	}
}
