using System.Net.Http.Json;
using MediaTrackerContracts.Titles;
using MediaTrackerContracts.TitleSources;
using MediaTrackerCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Tests;

[Collection(nameof(CoreCollection))]
public sealed class TitleCreateTests(CoreFixture core)
{
	[Fact]
	public async Task Keeps_what_the_nested_sources_carry()
	{
		var source = new CreateTitleSourceDto("https://t.me/team/1", "team", "team", 2, 2026, null,
			["Name"], ["https://example.com/episode"], ["#tag"], "post");

		var response = await core.Client.PostAsJsonAsync("/titles",
			new CreateTitleDto("Created", TitleStatus.NotDecided, [], [], [], null, [source]), CoreFixture.Json);
		var created = (await response.Content.ReadFromJsonAsync<TitleDto>(CoreFixture.Json))!;

		await using var db = core.NewContext();
		var stored = await db.TitleSources.SingleAsync(s => s.TitleId == created.Id);
		Assert.True(stored.IsPrimary);
		Assert.Equal(["https://example.com/episode"], stored.Links);
		Assert.Equal(["#tag"], stored.Tags);
		Assert.Equal("post", stored.PostText);
	}
}
