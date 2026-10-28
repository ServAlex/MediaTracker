using MediaTracker.Ai.ReleaseParsing;

namespace MediaTracker.Ai.Tests.ReleaseParsing;

public sealed class ParsedReleaseValidatorTests
{
	[Fact]
	public void A_tag_the_extractor_did_not_offer_is_dropped()
	{
		var outcome = Validate(["Фрірен"], "Фрірен #Фрірен", ["#Фрірен"], tags: ["#Фрірен", "#Вигаданий"]);

		Assert.Equal(["#Фрірен"], outcome.Value.Tags);
	}

	[Theory]
	[InlineData("Фрірен, 2 сезон")]
	[InlineData("Фрірен 2 сезон")]
	[InlineData("Фрірен сезон 2")]
	[InlineData("Frieren Season 2")]
	[InlineData("Frieren S2")]
	[InlineData("Frieren 2nd season")]
	[InlineData("Фрірен.")]
	[InlineData("Фрірен —")]
	public void Tidy_strips_a_season_marker_and_trailing_punctuation(string name) =>
		Assert.Contains(ParsedReleaseValidator.Tidy(name), new[] { "Фрірен", "Frieren" });

	[Fact]
	public void Tidy_keeps_punctuation_inside_a_name() =>
		Assert.Equal("Тасуукецу. Доля більшості", ParsedReleaseValidator.Tidy("Тасуукецу. Доля більшості"));

	[Fact]
	public void A_name_found_nowhere_is_dropped()
	{
		var outcome = Validate(["Фрірен", "Наруто"], "Фрірен, 2 сезон", []);

		Assert.Equal(["Фрірен"], outcome.Value.Names);
	}

	[Theory]
	[InlineData("Полум'яні вогнеборці (Сезон 3, частина 2)\n\nСерія 13", 2)]
	[InlineData("Чітосе у пляшці рамуне/Chitose-kun wa Ramune Bin no Naka Частина 2 [13,5 з XX]", 2)]
	[InlineData("Shingeki no Kyojin: The Final Season Part 3", 3)]
	[InlineData("Dr. Stone 2nd cour", 2)]
	[InlineData("Dr. Stone cour 2", 2)]
	[InlineData("Vinland Saga Part II", 2)]
	[InlineData("Монолог травниці, частина ІІ", 2)]
	[InlineData("Мушиші 2 частина [01 з 10]", 2)]
	[InlineData("Мушиші, 2-а частина", 2)]
	[InlineData("Мушиші (сезон 1, 3-я частина)", 3)]
	[InlineData("Мушиші. Друга частина\n\nСерія 1", 2)]
	[InlineData("Мушиші, частина третя", 3)]
	[InlineData("Мушиші (Сезон 3 частина 2)", 2)]
	[InlineData("Мушиші (сезон 3 частина 1)", null)]
	[InlineData("Чітосе у пляшці рамуне\n\nРекап першої частини з озвученням", null)]
	[InlineData("Світ, де здібності є частиною науки", null)]
	[InlineData("Серія 8: Спогади про друга", null)]
	[InlineData("Монолог травниці (сезон 3, частина 1, серія 1 з 12)", null)]
	[InlineData("Монолог травниці (Сезон 3)\n\nСерія 2 — друга частина історії", null)]
	public void A_second_or_later_part_is_read_from_the_body(string body, int? part) =>
		Assert.Equal(part, ParsedReleaseValidator.Part(body));

	[Fact]
	public void A_name_grounded_in_a_tag_alone_is_kept() =>
		Assert.Equal(
			["Фрірен", "Sousou no Frieren"],
			Validate(["Фрірен", "Sousou no Frieren"], "Фрірен [01 з 12]\n#Sousou_no_Frieren", ["#Sousou_no_Frieren"]).Value.Names);

	[Theory]
	[InlineData("Neko to Ryuu MVO")]
	[InlineData("Neko To Ryuu MVO")]
	[InlineData("Neko to Ryuu (MVO)")]
	public void A_name_spelling_out_a_tag_loses_the_release_marker(string fromModel)
	{
		// The body holds the tag verbatim, so without the rule the marker would pass as grounded.
		var outcome = Validate(["Кіт і Дракон", fromModel],
			"Кіт і Дракон [01 з 12] [UKR MVO]\n\n#Кіт_і_Дракон_MVO #Neko_to_Ryuu_MVO", ["#Кіт_і_Дракон_MVO", "#Neko_to_Ryuu_MVO"]);

		Assert.Equal(["Кіт і Дракон", "Neko to Ryuu"], outcome.Value.Names);
	}

	[Fact]
	public void A_name_spelling_out_a_tag_loses_the_season_too()
	{
		const string tag = "#Gaikotsu_Kishi_sama_Tadaima_Isekai_e_Odekakechuu_2_MVO";
		var outcome = Validate(["Gaikotsu Kishi sama Tadaima Isekai e Odekakechuu 2 MVO"], $"Лицар-скелет в іншому світі, 2 сезон\n{tag}", [tag]);

		Assert.Equal(["Gaikotsu Kishi sama Tadaima Isekai e Odekakechuu"], outcome.Value.Names);
	}

	[Fact]
	public void A_name_a_letter_off_a_tag_takes_the_tags_spelling()
	{
		// "и" for "і": Russian orthography for a Ukrainian tag
		var outcome = Validate(["Провідна зирка"], "#Провідна_зірка", ["#Провідна_зірка"]);

		Assert.Equal(["Провідна зірка"], outcome.Value.Names);
	}

	[Fact]
	public void A_name_a_letter_off_the_body_takes_the_bodys_spelling()
	{
		var outcome = Validate(["Магічна битва"], "Новий сезон: Магiчна битва, серія 3", []);

		Assert.Equal(["Магiчна битва"], outcome.Value.Names);
	}

	[Fact]
	public void A_short_form_of_another_name_is_dropped() =>
		Assert.Equal(
			["Детективи в ці дні"],
			Validate(["Детективи", "Детективи в ці дні"], "Детективи в ці дні #Детективи", ["#Детективи"]).Value.Names);

	[Fact]
	public void Names_go_ukrainian_russian_then_latin()
	{
		var body = "Frieren / Провожающая в последний путь Фрирен / Фрірен, що проводжає в останню путь";
		var outcome = Validate(
			["Frieren", "Провожающая в последний путь Фрирен", "Фрірен, що проводжає в останню путь"], body, []);

		Assert.Equal(
			["Фрірен, що проводжає в останню путь", "Провожающая в последний путь Фрирен", "Frieren"],
			outcome.Value.Names);
	}

	[Fact]
	public void A_dropped_tag_that_abbreviates_a_name_is_recovered()
	{
		var outcome = Validate(["Wizard Barristers Benmashi Cecil"], "Wizard Barristers: Benmashi Cecil #WizardBarristers",
			["#WizardBarristers"], tags: []);

		Assert.Equal(["#WizardBarristers"], outcome.Value.Tags);
	}

	[Fact]
	public void A_short_tag_is_not_recovered() =>
		Assert.Empty(Validate(["Oshi no Ko"], "Oshi no Ko #Ko", ["#Ko"], tags: []).Value.Tags);

	[Theory]
	[InlineData(0, 1)]
	[InlineData(-2, 1)]
	[InlineData(3, 3)]
	public void A_season_below_one_is_one(int parsed, int expected) =>
		Assert.Equal(expected, Validate(["Фрірен"], "Фрірен", [], season: parsed).Value.Season);

	[Theory]
	[InlineData("2026", 2026)]
	[InlineData("26", null)]
	[InlineData("1850", null)]
	[InlineData("рік", null)]
	[InlineData(null, null)]
	public void Only_a_plausible_four_digit_year_is_kept(string? year, int? expected) =>
		Assert.Equal(expected, Validate(["Фрірен"], "Фрірен", [], year: year).Value.Year);

	[Fact]
	public void An_empty_name_is_dropped() =>
		Assert.Equal(["Фрірен"], Validate(["", "  ", "Фрірен"], "Фрірен", []).Value.Names);

	[Theory]
	[InlineData("#Gaikotsu_Kishi_sama_Tadaima_Isekai_e_Odekakechuu_2_MVO", "Gaikotsu Kishi sama Tadaima Isekai e Odekakechuu")]
	[InlineData("#WizardBarristersBenmashiCecil", "Wizard Barristers Benmashi Cecil")]
	[InlineData("#Frieren@fanvoxua_re", "Frieren")]
	[InlineData("#Кіт_і_Дракон_даб", "Кіт і Дракон")]
	[InlineData("#MVO", "MVO")]
	public void TagToTitle_spells_a_tag_out(string tag, string title) =>
		Assert.Equal(title, ParsedReleaseValidator.TagToTitle(tag));

	[Fact]
	public void The_channels_name_and_tag_are_not_the_titles()
	{
		string[] tags = ["#Влапках", "#KillAo", "#УбитиАо"];
		var outcome = Validate(["В лапках", "Убити Ао", "Kill Ao"],
			"Навіть кілери іноді опиняються «В лапках»\n🔫Убити Ао! (Kill Ao)\n#Влапках #KillAo #УбитиАо", tags, channel: "В Лапках");

		Assert.Equal(["Убити Ао", "Kill Ao"], outcome.Value.Names);
		Assert.Equal(["#KillAo", "#УбитиАо"], outcome.Value.Tags);
	}

	[Fact]
	public void A_channel_named_after_its_only_title_keeps_the_name() =>
		Assert.Equal(["Фрірен"], Validate(["Фрірен"], "Фрірен #Фрірен", ["#Фрірен"], channel: "Фрірен").Value.Names);

	private static ValidationOutcome Validate(
		string[] names, string body, string[] candidateTags, string[]? tags = null, int season = 1, string? year = null,
		string channel = "Команда") =>
		ParsedReleaseValidator.Validate(
			new ReleaseParseResponse { Names = names, Season = season, Year = year, Tags = tags ?? candidateTags },
			body,
			candidateTags,
			channel);
}
