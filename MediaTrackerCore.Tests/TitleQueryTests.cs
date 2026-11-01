using System.Net;
using System.Net.Http.Json;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Tests.Infrastructure;

namespace MediaTrackerCore.Tests;

/// <summary>
/// The reads the bot builds on: search and lists, the forward's same-release check, tag suggestions,
/// status. Titles are shared across the run, so each test looks for its own by a token in its names.
/// </summary>
[Collection(nameof(CoreCollection))]
public sealed class TitleQueryTests(CoreFixture core)
{
	[Theory]
	[InlineData("name")]
	[InlineData("alternative")]
	[InlineData("external")]
	[InlineData("source name")]
	[InlineData("tag")]
	[InlineData("source tag")]
	public async Task Search_finds_a_title_by_any_of_its_names_and_tags(string where)
	{
		var token = Token();
		var title = Title("Plain");
		var source = Source(["Plain"]);
		switch (where)
		{
			case "name": title.Name = $"Plain {token}"; break;
			case "alternative": title.AlternativeNames = [$"Alt {token}"]; break;
			case "external": title.ExternalNames = [$"Ext {token}"]; break;
			case "source name": source.Names = [$"Posted {token}"]; break;
			case "tag": title.Tags = [$"#{token}"]; break;
			case "source tag": source.Tags = [$"#{token}_MVO"]; break;
		}
		title.Sources = [source];
		await SaveAsync(title);

		Assert.Equal([title.Id], (await SearchAsync($"?query={token.ToUpperInvariant()}")).Select(t => t.Id));
	}

	[Theory]
	[InlineData("#кіт_і_дракон", "#кіт_і_дракон_MVO", "#кітXіXдракон")]
	[InlineData("50%", "50% off", "500 off")]
	[InlineData("a\\b", "a\\b", "ab")]
	public async Task Search_takes_the_query_literally(string query, string matching, string lookalike)
	{
		var token = Token();
		var wanted = Title($"{matching} {token}");
		await SaveAsync(wanted, Title($"{lookalike} {token}"));

		var found = await SearchAsync($"?query={Uri.EscapeDataString($"{query}")}");

		Assert.Equal([wanted.Id], found.Where(t => t.Name.EndsWith(token)).Select(t => t.Id));
	}

	[Fact]
	public async Task Search_narrows_by_status_and_id_state()
	{
		var token = Token();
		var wanted = Title($"Wanted {token}", TitleStatus.Watching, ResolutionState.NoMatch);
		await SaveAsync(
			wanted,
			Title($"Other status {token}", TitleStatus.Completed, ResolutionState.NoMatch),
			Title($"Other state {token}", TitleStatus.Watching, ResolutionState.Provisional));

		var found = await SearchAsync($"?query={token}&status=Watching&externalIdState=NoMatch");

		Assert.Equal([wanted.Id], found.Select(t => t.Id));
	}

	[Fact]
	public async Task Search_narrows_to_titles_with_at_least_so_many_sources()
	{
		var token = Token();
		var joined = Title($"Joined {token}");
		joined.Sources = [Source([$"Joined {token}"]), Source([$"Joined {token}"])];
		var single = Title($"Single {token}");
		single.Sources = [Source([$"Single {token}"])];
		await SaveAsync(joined, single);

		var found = await SearchAsync($"?query={token}&minSources=2");

		Assert.Equal([(joined.Id, 2)], found.Select(t => (t.Id, t.SourceCount)));
	}

	[Theory]
	[InlineData("Kusuriya no Hitorigoto", 2, true)]
	[InlineData("KUSURIYA-NO  hitorigoto!", 2, true)]
	[InlineData("Kusuriya no Hitorigoto", 1, false)]
	[InlineData("Kusuriya", 2, false)]
	public async Task Same_release_is_a_name_equal_after_normalizing_and_the_same_highest_season(
		string posted, int season, bool found)
	{
		var token = Token();
		var title = Title("Аптекарка");
		title.Sources = [Source([$"Kusuriya no Hitorigoto {token}"], parsedSeason: 1), Source(["Аптекарка"], parsedSeason: 2)];
		await SaveAsync(title);

		var matches = await core.Client.GetFromJsonAsync<List<TitleDto>>(
			$"/titles/same-release?names={Uri.EscapeDataString($"{posted} {token}")}&names=unrelated&season={season}", CoreFixture.Json);

		Assert.Equal(found, matches!.Any(t => t.Id == title.Id));
	}

	[Fact]
	public async Task Same_release_keeps_a_name_with_a_comma_whole()
	{
		var token = Token();
		var name = $"Відплата святої, покритої рубцями {token}";
		var title = Title(name);
		title.Sources = [Source([name])];
		await SaveAsync(title);

		var matches = await core.Client.GetFromJsonAsync<List<TitleDto>>(
			$"/titles/same-release?names={Uri.EscapeDataString(name)}&season=1", CoreFixture.Json);

		Assert.Contains(matches!, t => t.Id == title.Id);
	}

	[Fact]
	public async Task Tags_suggest_curated_ones_first_then_the_sources_once_ignoring_case()
	{
		var token = Token();
		var title = Title("Tagged");
		title.Tags = [$"#b_{token}", $"#a_{token}"];
		title.Sources = [Source(["Tagged"], tags: [$"#A_{token}", $"#c_{token}"])];
		await SaveAsync(title);

		var tags = await core.Client.GetFromJsonAsync<List<string>>($"/titles/tags?query={token}", CoreFixture.Json);

		Assert.Equal([$"#a_{token}", $"#b_{token}", $"#c_{token}"], tags);
	}

	[Fact]
	public async Task Setting_a_status_moves_the_title_between_counts()
	{
		var title = Title($"Counted {Token()}", TitleStatus.ToWatch);
		await SaveAsync(title);
		var before = await CountsAsync();

		var response = await core.Client.PostAsJsonAsync($"/titles/{title.Id}/status",
			new SetTitleStatusDto(TitleStatus.Dropped), CoreFixture.Json);
		var after = await CountsAsync();

		Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
		Assert.Equal(Enum.GetValues<TitleStatus>(), after.Keys);
		Assert.Equal((-1, 1), (after[TitleStatus.ToWatch] - before[TitleStatus.ToWatch], after[TitleStatus.Dropped] - before[TitleStatus.Dropped]));
	}

	[Fact]
	public async Task Setting_the_status_of_an_unknown_title_is_not_found()
	{
		var response = await core.Client.PostAsJsonAsync($"/titles/{Guid.NewGuid()}/status",
			new SetTitleStatusDto(TitleStatus.Dropped), CoreFixture.Json);

		Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
	}

	private static string Token() => $"q{Guid.NewGuid():N}"[..12];

	private static Title Title(string name, TitleStatus status = TitleStatus.NotDecided, ResolutionState state = ResolutionState.Unresolved) =>
		new() { Id = Guid.NewGuid(), Name = name, Status = status, ExternalIds = new ExternalIds { State = state } };

	private static TitleSource Source(List<string> names, int parsedSeason = 1, List<string>? tags = null) =>
		new()
		{
			Id = Guid.NewGuid(),
			Names = names,
			ParsedSeason = parsedSeason,
			Tags = tags ?? [],
			RegisteredDate = DateTime.UtcNow,
			Link = "https://t.me/team/1",
			ReleaserName = "team",
			ChannelId = "team",
			OriginalDate = DateTime.UtcNow
		};

	private async Task SaveAsync(params Title[] titles)
	{
		await using var db = core.NewContext();
		db.Titles.AddRange(titles);
		await db.SaveChangesAsync();
	}

	private async Task<List<TitleDto>> SearchAsync(string filter) =>
		(await core.Client.GetFromJsonAsync<List<TitleDto>>($"/titles{filter}", CoreFixture.Json))!;

	private async Task<Dictionary<TitleStatus, int>> CountsAsync() =>
		(await core.Client.GetFromJsonAsync<List<TitleStatusCountDto>>("/titles/status-counts", CoreFixture.Json))!
		.ToDictionary(c => c.Status, c => c.Count);
}
