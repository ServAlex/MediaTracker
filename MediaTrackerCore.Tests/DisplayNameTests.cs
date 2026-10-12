using MediaTrackerCore.Features.TitleFeature;

namespace MediaTrackerCore.Tests;

public sealed class DisplayNameTests
{
	[Theory]
	[InlineData(4, 2026, "Пихкиця, s4 2026")]
	[InlineData(1, 2026, "Пихкиця, 2026")]
	[InlineData(4, null, "Пихкиця, s4")]
	[InlineData(1, null, "Пихкиця")]
	public void Adds_the_season_above_one_and_the_year(int season, int? year, string shown) =>
		Assert.Equal(shown, TitleMapper.DisplayName("Пихкиця", season, year, null, approved: false));

	[Theory]
	[InlineData(null, 2022, true, "Пихкиця, s2 2022")]
	[InlineData(null, 2022, false, "Пихкиця, s2 2022?")]
	[InlineData(2026, 2026, false, "Пихкиця, s2 2026")]
	[InlineData(2026, 2022, false, "Пихкиця, s2 2026 (AniList 2022?)")]
	[InlineData(2026, 2025, true, "Пихкиця, s2 2025")]
	public void Marks_an_unapproved_AniList_year(int? sourceYear, int aniListYear, bool approved, string shown) =>
		Assert.Equal(shown, TitleMapper.DisplayName("Пихкиця", 2, sourceYear, aniListYear, approved));
}
