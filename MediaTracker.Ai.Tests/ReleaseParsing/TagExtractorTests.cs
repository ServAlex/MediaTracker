using MediaTracker.Ai.ReleaseParsing;

namespace MediaTracker.Ai.Tests.ReleaseParsing;

public sealed class TagExtractorTests
{
	[Fact]
	public void Takes_every_tag_once_in_document_order() =>
		Assert.Equal(
			["#Кіт_і_Дракон_MVO", "#Neko_to_Ryuu_MVO", "#Озвучення"],
			TagExtractor.Extract("#Кіт_і_Дракон_MVO #Neko_to_Ryuu_MVO\n#Озвучення #Кіт_і_Дракон_MVO"));

	[Fact]
	public void Leaves_trailing_punctuation_out() =>
		Assert.Equal(["#Засніжена_земля", "#Frieren"], TagExtractor.Extract("Дивіться #Засніжена_земля. Або #Frieren!"));

	[Theory]
	[InlineData("Дивитися: https://example.com/page#section #Frieren", "#Frieren")]
	[InlineData("https://t.me/c/123/45#comments (#Frieren)", "#Frieren")]
	[InlineData("C#Sharp #Frieren", "#Frieren")]
	public void Takes_no_tag_from_a_link_or_the_middle_of_a_word(string text, string tag) =>
		Assert.Equal([tag], TagExtractor.Extract(text));

	[Fact]
	public void Keeps_the_bare_tag_when_a_channel_variant_repeats_it() =>
		Assert.Equal(["#Frieren"], TagExtractor.Extract("#Frieren@fanvoxua_re #Frieren"));

	[Fact]
	public void Keeps_a_channel_variant_that_is_alone() =>
		Assert.Equal(["#Frieren@fanvoxua_re"], TagExtractor.Extract("#Frieren@fanvoxua_re"));

	[Theory]
	[InlineData("#Frieren_MVO #Frieren_SUB", "#Frieren_MVO")]
	[InlineData("#Фрірен_саб #Фрірен_даб", "#Фрірен_даб")]
	[InlineData("#Frieren_SUB #Frieren", "#Frieren")]
	public void Drops_the_subtitled_twin_of_a_dubbed_tag(string text, string kept) =>
		Assert.Equal([kept], TagExtractor.Extract(text));

	[Fact]
	public void Keeps_a_subtitled_tag_with_no_twin() =>
		Assert.Equal(["#Frieren_SUB"], TagExtractor.Extract("#Frieren_SUB"));

	[Fact]
	public void Keeps_both_dubbed_forms() =>
		Assert.Equal(["#Frieren_MVO", "#Frieren_DUB"], TagExtractor.Extract("#Frieren_MVO #Frieren_DUB"));

	[Fact]
	public void A_marker_word_inside_a_title_is_not_a_marker() =>
		Assert.Equal(["#Sub_Rosa", "#Rosa"], TagExtractor.Extract("#Sub_Rosa #Rosa"));
}
