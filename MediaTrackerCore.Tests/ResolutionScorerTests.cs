using MediaTrackerCore.Features.ExternalIdFeature;
using MediaTrackerCore.Features.ExternalIdFeature.AniList;

namespace MediaTrackerCore.Tests;

/// <summary>Scoring one AniList entry against a release; the entries are AniList's, trimmed.</summary>
public sealed class ResolutionScorerTests
{
	private static readonly AniListMedia JidouHanbaiki3 = Entry(198939, "TV", 2026,
		"Jidou Hanbaiki ni Umarekawatta Ore wa Meikyuu wo Samayou 3rd Season",
		"Reborn as a Vending Machine, I Now Wander the Dungeon Season 3",
		"自動販売機に生まれ変わった俺は迷宮を彷徨う 3rd Season", "Jihanki 3", "自販機 3");

	private static readonly AniListMedia QuanzhiFashi = Entry(99200, "ONA", 2016, "Quanzhi Fashi", "Full-Time Magister", "全职法师");

	private static readonly AniListMedia QuanzhiFashi6 = Entry(137726, "ONA", 2023, "Quanzhi Fashi 6", null, "全职法师 第6季",
		"Full-Time Magister 6", "全职法师 第六季", "Full-Time Magister Ⅵ");

	private static readonly AniListMedia QuanzhiFashi7 = Entry(206354, "ONA", 2026, "Quanzhi Fashi 7", "Versatile Mage Season 7",
		"全职法师 第7季", "Full-Time Magister 7th Season");

	private static readonly AniListMedia TenseiShitaraKenDeshita = Entry(139587, "ONA", 2022, "Tensei Shitara Ken Deshita",
		"Reincarnated as a Sword", "転生したら剣でした");

	private static readonly AniListMedia TenseiShitaraKenDeshita2 = Entry(159042, "ONA", 2026,
		"Tensei Shitara Ken Deshita 2nd Season", "Reincarnated as a Sword Season 2", "転生したら剣でした 第2期", "TenKen 2");

	public static TheoryData<AniListMedia, int?> Stated => new()
	{
		{ JidouHanbaiki3, 3 },
		{ QuanzhiFashi6, 6 },
		{ QuanzhiFashi7, 7 },
		{ TenseiShitaraKenDeshita2, 2 },
		{ QuanzhiFashi, null },
		{ Entry(1, "TV", 2022, "Shingeki no Kyojin: The Final Season Part 2", "Attack on Titan Final Season Part 2"), null },
		{ Entry(2, "TV", 2016, "Mob Psycho 100"), null },
		{ Entry(3, "TV", 2020, "Show 2nd Season", "Show Season 3"), null }
	};

	[Theory]
	[MemberData(nameof(Stated))]
	public void Reads_the_season_an_entry_states(AniListMedia entry, int? season) =>
		Assert.Equal(season, ResolutionScorer.StatedSeason(entry));

	[Fact]
	public void A_chain_of_ONAs_is_told_apart_by_the_season_each_entry_states()
	{
		var release = Release(7, "Quanzhi Fashi");

		Assert.True(Score(release, QuanzhiFashi7) > Score(release, QuanzhiFashi));
		Assert.True(Score(release, QuanzhiFashi7) > Score(release, QuanzhiFashi6));
	}

	[Fact]
	public void A_second_season_beats_the_first_with_the_same_name()
	{
		var release = Release(2, "Tensei shitara Ken deshita");

		Assert.True(Score(release, TenseiShitaraKenDeshita2) > Score(release, TenseiShitaraKenDeshita));
	}

	[Fact]
	public void A_release_tag_naming_the_start_of_the_title_is_near_exact()
	{
		var release = Release(3, "Я переродився в торговий автомат", "Jidou Hanbaiki") with { TagNames = ["Jidou Hanbaiki"] };

		var (score, evidence) = ResolutionScorer.Score(release, JidouHanbaiki3, null);

		Assert.StartsWith("Name from the release's tag", evidence[0]);
		Assert.True(score >= 50, $"{score}: {string.Join(" ", evidence)}");
	}

	[Fact]
	public void A_one_word_tag_is_no_more_than_a_truncation()
	{
		var release = Release(1, "Frieren") with { TagNames = ["Frieren"] };

		var (_, evidence) = ResolutionScorer.Score(release, Entry(4, "TV", 2023, "Frieren wa Mada Kaeranai"), null);

		Assert.DoesNotContain(evidence, e => e.StartsWith("Name from the release's tag"));
	}

	[Fact]
	public void The_main_title_before_a_subtitle_is_near_exact()
	{
		var entry = Entry(169582, "TV", 2026,
			"Saikyou Degarashi Ouji no Anyaku Teii Arasoi: Munou wo Enjiru SS Rank Ouji wa Koui Keishou-sen wo Kage kara Shihai suru");

		var (score, evidence) = ResolutionScorer.Score(Release(1, "Saikyou Degarashi Ouji no Anyaku Teii Arasoi"), entry, null);

		Assert.StartsWith("Name is the main title", evidence[0]);
		Assert.True(score >= 50, $"{score}: {string.Join(" ", evidence)}");
	}

	[Theory]
	[InlineData(2026, 2026, 10)]
	[InlineData(2027, 2026, 10)]
	[InlineData(2026, 2016, 0)]
	[InlineData(2026, 2027, 0)]
	[InlineData(2026, 2028, -20)]
	public void The_post_year_weighs_when_no_year_is_stated(int posted, int aired, int weight)
	{
		var release = Release(1, "Quanzhi Fashi");
		var entry = QuanzhiFashi with { SeasonYear = aired };

		Assert.Equal(weight, Score(release with { PostYear = posted }, entry) - Score(release, entry));
	}

	[Fact]
	public void A_stated_year_outranks_the_post_year()
	{
		var release = Release(1, "Quanzhi Fashi") with { Year = 2016 };

		Assert.Equal(Score(release, QuanzhiFashi), Score(release with { PostYear = 2026 }, QuanzhiFashi));
	}

	private static int Score(ResolutionInput release, AniListMedia entry) => ResolutionScorer.Score(release, entry, null).Score;

	private static ResolutionInput Release(int season, params string[] names) =>
		new() { Names = names, ParsedSeason = season, Year = null };

	private static AniListMedia Entry(int id, string format, int year, string romaji, string? english = null, string? native = null,
		params string[] synonyms) => new()
		{
			Id = id,
			Format = format,
			SeasonYear = year,
			Title = new AniListTitle { Romaji = romaji, English = english, Native = native },
			Synonyms = synonyms
		};
}
