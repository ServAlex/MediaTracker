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
		Assert.Equal(shown, TitleMapper.DisplayName("Пихкиця", season, year));
}
