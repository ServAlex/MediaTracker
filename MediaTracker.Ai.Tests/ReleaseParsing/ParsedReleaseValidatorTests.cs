using MediaTracker.Ai.ReleaseParsing;

namespace MediaTracker.Ai.Tests.ReleaseParsing;

public sealed class ParsedReleaseValidatorTests
{
	private const string Body = "Кіт і Дракон [01 з 12] [UKR MVO]\n\n#Кіт_і_Дракон_MVO #Neko_to_Ryuu_MVO";

	private static readonly string[] Tags = ["#Кіт_і_Дракон_MVO", "#Neko_to_Ryuu_MVO"];

	[Theory]
	[InlineData("Neko to Ryuu MVO")]
	[InlineData("Neko To Ryuu MVO")]
	[InlineData("Neko to Ryuu (MVO)")]
	public void A_name_spelling_out_a_tag_loses_the_release_marker(string fromModel) =>
		Assert.Equal(["Кіт і Дракон", "Neko to Ryuu"], Names("Кіт і Дракон", fromModel));

	[Fact]
	public void A_name_spelling_out_a_tag_loses_the_season_too()
	{
		var outcome = ParsedReleaseValidator.Validate(
			Response("Gaikotsu Kishi sama Tadaima Isekai e Odekakechuu 2 MVO"),
			"Лицар-скелет в іншому світі, 2 сезон\n#Gaikotsu_Kishi_sama_Tadaima_Isekai_e_Odekakechuu_2_MVO",
			["#Gaikotsu_Kishi_sama_Tadaima_Isekai_e_Odekakechuu_2_MVO"]);

		Assert.Equal(["Gaikotsu Kishi sama Tadaima Isekai e Odekakechuu"], outcome.Value.Names);
	}

	[Fact]
	public void A_name_already_stripped_is_kept() =>
		Assert.Equal(["Кіт і Дракон", "Neko to Ryuu"], Names("Кіт і Дракон", "Neko to Ryuu"));

	private static IReadOnlyList<string> Names(params string[] fromModel) =>
		ParsedReleaseValidator.Validate(Response(fromModel), Body, Tags).Value.Names;

	private static ReleaseParseResponse Response(params string[] names) =>
		new() { Names = names, Season = 1, Year = null, Tags = Tags };
}
