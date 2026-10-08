using MediaTrackerContracts.Duplicates;
using System.Text.Json;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Features.DuplicateDetection;
using MediaTrackerCore.Tests.Infrastructure;

namespace MediaTrackerCore.Tests;

public sealed class DuplicateScorerTests
{
	private static readonly ExportedTitles Data = ExportedTitles.Load("Data/titles-2026-10-01.json");

	public static TheoryData<LabelledPair> Pairs() => [.. LabelledPair.Load("Data/pairs-2026-10-01.json")];

	/// <summary>Review starts at Probable, so a duplicate must reach it and anything else stay below.</summary>
	[Theory]
	[MemberData(nameof(Pairs))]
	public void Labelled_pair_lands_on_the_right_side_of_review(LabelledPair pair)
	{
		var score = DuplicateScorer.Score(Data.Subject(pair.A), Data.Subject(pair.B));

		var evidence = string.Join("; ", score.Evidence.Select(e => $"{e.Weight:+#;-#;0} {e.Detail}"));
		if (pair.Duplicate)
			Assert.True(score.Score >= 40, $"{pair.Note}: {score.Score} ({score.Tier}) — {evidence}");
		else
			Assert.True(score.Score < 40, $"{pair.Note}: {score.Score} ({score.Tier}) — {evidence}");
	}

	[Theory]
	[InlineData(ResolutionState.Provisional, ResolutionState.Provisional, 7, 7, 45)]
	[InlineData(ResolutionState.Approved, ResolutionState.Provisional, 7, 7, 45)]
	[InlineData(ResolutionState.Approved, ResolutionState.Approved, 7, 8, -40)]
	[InlineData(ResolutionState.Approved, ResolutionState.Provisional, 7, 8, -15)]
	public void Weighs_ids_by_how_far_they_are_confirmed(
		ResolutionState leftState, ResolutionState rightState, int leftId, int rightId, int weight)
	{
		var score = DuplicateScorer.Score(Subject(leftId, leftState), Subject(rightId, rightState));

		Assert.Equal(weight, Assert.Single(score.Evidence).Weight);
	}

	[Fact]
	public void Surfaces_a_translation_that_is_the_start_of_another()
	{
		// Seen 2026-10-02: Далі Буде's post gave only this name, so it never resolved; the other
		// teams' titles had resolved to one AniList entry and found each other.
		var alone = new MatchSubject(["Перекур за супермаркетом"], null, ResolutionState.NoMatch, null, 1, null, []);
		var other = new MatchSubject(
			["Перекур за супермаркетом з тобою", "Super no Ura de Yani Suu Futari"], 196187, ResolutionState.Approved, 1, 1, 2026, []);

		var score = DuplicateScorer.Score(alone, other);
		var reversed = DuplicateScorer.Score(other, alone);

		Assert.Equal(MatchTier.Weak, score.Tier);
		var evidence = Assert.Single(score.Evidence);
		Assert.Equal("NameContained", evidence.Code);
		Assert.Contains("'Перекур за супермаркетом' in 'Перекур за супермаркетом з тобою'", evidence.Detail);
		Assert.Equal(evidence.Detail, Assert.Single(reversed.Evidence).Detail);
	}

	[Fact]
	public void Takes_the_stronger_of_similarity_and_containment_not_both()
	{
		var score = DuplicateScorer.Score(
			new MatchSubject(["Clevatess"], null, ResolutionState.NoMatch, null, 1, null, []),
			new MatchSubject(["Clevatess"], null, ResolutionState.NoMatch, null, 1, null, []));

		Assert.Equal(40, Assert.Single(score.Evidence).Weight);
	}

	[Theory]
	[InlineData(2, 2)] // depth against depth
	[InlineData(2, null)] // depth against the other's stated season
	public void Two_posts_of_one_season_count_it_once(int depth, int? otherDepth)
	{
		var score = DuplicateScorer.Score(
			new MatchSubject(["One show"], null, ResolutionState.NoMatch, depth, 2, null, []),
			new MatchSubject(["Another show"], null, ResolutionState.NoMatch, otherDepth, 2, null, []));

		var season = Assert.Single(score.Evidence);
		Assert.Equal("ParsedSeason", season.Code);
		Assert.Equal(10, season.Weight);
		Assert.Equal(MatchTier.Discarded, score.Tier);
	}

	[Fact]
	public void Depth_matching_a_stated_season_counts_when_the_other_states_none()
	{
		var score = DuplicateScorer.Score(
			new MatchSubject(["One show"], null, ResolutionState.NoMatch, 2, 1, null, []),
			new MatchSubject(["Another show"], null, ResolutionState.NoMatch, null, 2, null, []));

		var depth = Assert.Single(score.Evidence);
		Assert.Equal("DepthVsStatedSeason", depth.Code);
		Assert.Equal(8, depth.Weight);
	}

	[Fact]
	public void Never_proposes_certain()
	{
		var score = DuplicateScorer.Score(
			Subject(7, ResolutionState.Approved, "Same name"),
			Subject(7, ResolutionState.Approved, "Same name"));

		Assert.Equal(MatchTier.Strong, score.Tier);
	}

	private static MatchSubject Subject(int aniListId, ResolutionState state, string? name = null) =>
		new(name is null ? [] : [name], aniListId, state, null, 1, null, []);
}

/// <param name="A">"title:&lt;id&gt;" for a whole exported title, "source:&lt;id&gt;" for one of its
/// sources standing alone, as it would have before the ingest check joined it.</param>
public sealed record LabelledPair(string A, string B, bool Duplicate, string Note)
{
	public static List<LabelledPair> Load(string path) =>
		JsonSerializer.Deserialize<List<LabelledPair>>(File.ReadAllText(path), CoreFixture.Json)!;

	public override string ToString() => Note;
}
