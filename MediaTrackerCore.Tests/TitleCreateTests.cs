using System.Net;
using System.Net.Http.Json;
using System.Text;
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
		var source = new CreateTitleSourceDto("https://t.me/team/1", "team", "team", 2, 2026, DateTime.UtcNow,
			["Name"], ["https://example.com/episode"], ["#tag"], "post");

		var response = await core.Client.PostAsJsonAsync("/titles",
			new CreateTitleDto("Created", TitleStatus.NotDecided, [], [], [], [source]), CoreFixture.Json);
		var created = (await response.Content.ReadFromJsonAsync<TitleDto>(CoreFixture.Json))!;

		await using var db = core.NewContext();
		var stored = await db.TitleSources.SingleAsync(s => s.TitleId == created.Id);
		Assert.True(stored.IsPrimary);
		Assert.Equal(["https://example.com/episode"], stored.Links);
		Assert.Equal(["#tag"], stored.Tags);
		Assert.Equal("post", stored.PostText);
	}

	[Theory]
	[InlineData("""{"name":"Created","status":"NotDecided","alternativeNames":[],"tags":null,"externalLinks":[],"sources":[]}""")]
	[InlineData("""{"name":"Created","status":"NotDecided","alternativeNames":[],"externalLinks":[],"sources":[]}""")]
	public async Task Rejects_a_list_left_null_or_out(string body)
	{
		var response = await core.Client.PostAsync("/titles", new StringContent(body, Encoding.UTF8, "application/json"));

		Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
	}
}
