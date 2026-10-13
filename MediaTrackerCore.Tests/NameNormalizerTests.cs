using MediaTrackerCore.Infrastructure.Matching;

namespace MediaTrackerCore.Tests;

public sealed class NameNormalizerTests
{
	[Theory]
	[InlineData("Monogatari Series: Off & Monster Season", "Monogatari Series Off and Monster Season")]
	[InlineData("Jidou Hanbaiki 3rd Season", "Jidou Hanbaiki Season 3")]
	[InlineData("Odekakechū", "Odekakechuu")]
	public void Two_spellings_of_one_title_match(string left, string right) =>
		Assert.True(NameNormalizer.Matches(left, right), $"{NameNormalizer.Normalize(left)} vs {NameNormalizer.Normalize(right)}");
}
