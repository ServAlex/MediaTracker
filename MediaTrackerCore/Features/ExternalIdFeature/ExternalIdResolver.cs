using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Features.ExternalIdFeature.AniList;
using MediaTrackerCore.Features.ExternalIdFeature.ArmServer;
using MediaTrackerCore.Infrastructure.Matching;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MediaTrackerCore.Features.ExternalIdFeature;

/// <inheritdoc cref="IExternalIdResolver"/>
public sealed class ExternalIdResolver(
	CoreContext context,
	IAniListClient aniList,
	IArmServerApi armServer,
	IOptions<ExternalIdOptions> options,
	ILogger<ExternalIdResolver> logger) : IExternalIdResolver
{
	private readonly ExternalIdOptions _options = options.Value;

	public async Task ResolveAsync(Guid titleId, CancellationToken cancellationToken = default)
	{
		var title = await context.Titles
			.Include(t => t.Sources)
			.Include(title => title.ExternalIds)
			.Include(title => title.ResolutionCandidates)
			.FirstOrDefaultAsync(t => t.Id == titleId, cancellationToken);

		if (title is null)
		{
			logger.LogWarning("Title {TitleId} no longer exists; skipping resolution.", titleId);
			return;
		}

		// A human decision outranks anything we can infer. Re-resolving would either confirm what
		// is already known or quietly overwrite it.
		if (title.ExternalIds.State == ResolutionState.Approved)
		{
			logger.LogDebug("Title {TitleId} is already approved; skipping resolution.", titleId);
			return;
		}

		var input = BuildInput(title);
		if (input.Names.Count == 0)
		{
			logger.LogWarning("Title {TitleId} has no names to search with.", titleId);
			return;
		}

		var (candidates, found) = await GatherCandidatesAsync(input, cancellationToken);

		title.ResolutionCandidates = candidates
			.OrderByDescending(c => c.Score)
			.Take(_options.ResultsPerSearch)
			.ToList();

		var winner = title.ResolutionCandidates.FirstOrDefault();

		// A tie would be settled by the order AniList listed them in; a human picks instead.
		if (winner is null || winner.Score < _options.MinimumScoreToWrite || IsTie(title.ResolutionCandidates))
		{
			// Candidates are still stored: a human reviewing this title should not have to trigger
			// a re-query just to see what was considered and rejected.
			title.ExternalIds.State = ResolutionState.NoMatch;
			title.ExternalIds.ResolvedAt = DateTime.UtcNow;
			ForgetPreviousMatch(title);

			logger.LogInformation(
				"No confident AniList match for title {TitleId}; best score {Score}, tied {Tied}.",
				titleId, winner?.Score ?? 0, IsTie(title.ResolutionCandidates));
		}
		else
		{
			await ApplyWinnerAsync(title, winner, found[winner.AniListId].IdMal, cancellationToken);
		}

		await context.SaveChangesAsync(cancellationToken);
	}

	/// <summary>Whether the best two candidates scored the same.</summary>
	public static bool IsTie(IEnumerable<ExternalIdCandidate> candidates) =>
		candidates.OrderByDescending(c => c.Score).Take(2).ToList() is [var first, var second] && first.Score == second.Score;

	public async Task<bool> SetAsync(Guid titleId, int aniListId, CancellationToken cancellationToken = default)
	{
		var title = await context.Titles
			.Include(t => t.ExternalIds)
			.FirstOrDefaultAsync(t => t.Id == titleId, cancellationToken);
		if (title is null) return false;

		var media = await aniList.GetWithRelationsAsync(aniListId, cancellationToken);
		if (media is null) return false;

		await ApplyWinnerAsync(title, ChosenByHand(media), media.IdMal, cancellationToken);

		await context.SaveChangesAsync(cancellationToken);
		return true;
	}

	public async Task<Guid?> AddAsync(int aniListId, CancellationToken cancellationToken = default)
	{
		var media = await aniList.GetWithRelationsAsync(aniListId, cancellationToken);
		if (media is null) return null;

		var title = new Title
		{
			Id = Guid.NewGuid(),
			// English reads best of what AniList has; it holds no Ukrainian names.
			Name = media.Title?.English ?? media.Title?.Romaji ?? media.Title?.Native ?? $"AniList {media.Id}",
			Status = TitleStatus.NotDecided,
			CreatedAt = DateTime.UtcNow
		};
		context.Titles.Add(title);

		await ApplyWinnerAsync(title, ChosenByHand(media), media.IdMal, cancellationToken);

		await context.SaveChangesAsync(cancellationToken);
		return title.Id;
	}

	private static ExternalIdCandidate ChosenByHand(AniListMedia media) => new()
	{
		AniListId = media.Id,
		RomajiTitle = media.Title?.Romaji,
		EnglishTitle = media.Title?.English,
		SeasonYear = media.SeasonYear ?? media.StartDate?.Year,
		Season = ParseSeason(media.Season),
		StartDate = media.StartDate?.ToDateTime(),
		Episodes = media.Episodes,
		Score = 100,
		Evidence = ["Chosen by hand."]
	};

	private static ResolutionInput BuildInput(Title title) => new()
	{
		// Name leads: it is what a human last asserted this title is, so a hand-corrected name
		// should drive the search rather than sit unused behind machine-derived ones. It carries
		// a season suffix ("Пихкиця, 2 сезон") — NameNormalizer strips that before comparison,
		// and AniList's own fuzzy search tolerates it in the query string.
		//
		// Then the rest of the corpus, without ExternalNames: those came from the previous match,
		// and searching with them would only find that match again, wrong or not.
		Names = new[] { title.Name }
			.Concat(title.AlternativeNames)
			.Concat(title.Sources.SelectMany(s => s.Names))
			.Where(n => !string.IsNullOrWhiteSpace(n))
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.ToList(),

		// Max across sources, because 1 means "unspecified" — one well-labelled source should
		// rescue the comparison rather than being averaged away by silent ones.
		ParsedSeason = title.Season,

		TagNames = TagNames(title),

		PostYear = title.Sources.Select(s => (int?)s.OriginalDate.Year).Min(),

		// Earliest, not first. FirstOrDefault over an unordered set is whichever row EF happened
		// to return. Earliest is also the better answer on the merits: AniList reports the
		// original airing year, so a later re-release or a back-catalogue repost should not
		// outvote the source that recorded the original.
		Year = title.Sources
			.Where(s => s.Year is not null)
			.Select(s => s.Year)
			.DefaultIfEmpty(null)
			.Min()
	};

	/// <summary>Source names that start one of the sources' tags, which add release markers and seasons after them.</summary>
	private static List<string> TagNames(Title title)
	{
		var tags = title.Sources
			.SelectMany(s => s.Tags)
			.Select(t => NameNormalizer.NormalizeCompact(t.TrimStart('#').Split('@')[0]))
			.ToList();

		return [.. title.Sources
			.SelectMany(s => s.Names)
			.Where(n => NameNormalizer.NormalizeCompact(n) is { Length: > 0 } form && tags.Any(t => t.StartsWith(form, StringComparison.Ordinal)))
			.Distinct(StringComparer.OrdinalIgnoreCase)];
	}

	/// <summary>
	/// Searches, then scores in two passes: cheaply for everything, then again with sequel depth
	/// for the leaders only.
	/// </summary>
	/// <remarks>
	/// Depth costs one AniList query per hop per candidate, so computing it for a full page of
	/// results is wasteful. The earlier version avoided that by only computing depth when the
	/// release text stated a season — which meant a first-season entry could never earn season
	/// evidence, while a season-3 rival could. Restricting depth to the leaders instead gives
	/// every finalist the same evidence available to it, and issues fewer queries than before.
	/// </remarks>
	private async Task<(List<ExternalIdCandidate> Candidates, Dictionary<int, AniListMedia> Found)> GatherCandidatesAsync(
		ResolutionInput input,
		CancellationToken cancellationToken)
	{
		var found = new Dictionary<int, AniListMedia>();

		// A clean hit on the first name is the common case; stop rather than burning queries on the
		// remaining names to rediscover the same entry. Compared against the pre-depth score, since
		// depth has not been computed yet.
		bool GoodEnough() => found.Values.Any(m => ResolutionScorer.Score(input, m, null).Score >= _options.GoodEnoughScore);

		foreach (var name in input.Names.Where(IsSearchable).Take(_options.MaxSearchNames))
		{
			// "Jidou Hanbaiki 3" finds the one season the bare name shares with two others.
			if (input.ParsedSeason > 1 && !NameNormalizer.Normalize(name).EndsWith($" {input.ParsedSeason}", StringComparison.Ordinal))
			{
				foreach (var media in await aniList.SearchAsync($"{name} {input.ParsedSeason}", cancellationToken))
					found.TryAdd(media.Id, media);
				if (GoodEnough()) break;
			}

			foreach (var media in await SearchWithFallbackAsync(name, cancellationToken))
				found.TryAdd(media.Id, media);

			if (GoodEnough())
				break;
		}

		// One past the season we are testing is all the walk ever needs to reach.
		var depthCap = Math.Max(input.ParsedSeason, 1);

		var ranked = found.Values
			.Select(media => (Media: media, Scored: ResolutionScorer.Score(input, media, sequelDepth: null)))
			.OrderByDescending(x => x.Scored.Score)
			.ToList();

		var finalists = ranked
			.Take(_options.DepthCandidates)
			.Select(x => x.Media.Id)
			.ToHashSet();

		var candidates = new List<ExternalIdCandidate>();

		foreach (var (media, firstPass) in ranked)
		{
			SequelDepth? depth = null;
			var scored = firstPass;

			if (finalists.Contains(media.Id))
			{
				// Capped: scoring only asks whether the depth equals the parsed season, so the
				// walk can stop as soon as it passes that number. Mismatches — the majority —
				// terminate after a hop or two instead of climbing the whole chain.
				depth = await aniList.GetSequelDepthAsync(media.Id, depthCap, cancellationToken);
				scored = ResolutionScorer.Score(input, media, depth);
			}

			candidates.Add(new ExternalIdCandidate
			{
				AniListId = media.Id,
				RomajiTitle = media.Title?.Romaji,
				EnglishTitle = media.Title?.English,
				SeasonYear = media.SeasonYear ?? media.StartDate?.Year,
				Season = ParseSeason(media.Season),
				StartDate = media.StartDate?.ToDateTime(),
				// Null when the walk stopped early: an inexact bound is enough to reject a
				// candidate, but not something to persist as a number. The winner is re-walked
				// without a cap below, because its depth is compared against other titles later.
				SequelDepth = depth is { IsExact: true } exact ? exact.Value : null,
				Episodes = media.Episodes,
				Score = scored.Score,
				Evidence = scored.Evidence
			});
		}

		return (candidates, found);
	}

	/// <summary>AniList holds no Cyrillic titles, so such a name only spends a query.</summary>
	private static bool IsSearchable(string name) => !name.Any(c => c is >= '\u0400' and <= '\u04FF');

	/// <summary>
	/// Searches with progressively shorter forms of a name until something comes back.
	/// </summary>
	/// <remarks>
	/// AniList's search tolerates fuzziness poorly on long strings: "Futsutsuka na Akujo dewa
	/// Gozaimasu ga: Suuguu Chouso Torikae Den" returns nothing, because AniList spells it
	/// "…de wa Gozaimasu ga" and that single space is enough. A prefix avoids the problem, since
	/// the discrepancy is usually somewhere later in the string. Scoring still runs on the full
	/// name, so a loose query cannot produce a confident wrong answer — it only widens what gets
	/// considered.
	/// </remarks>
	private async Task<IReadOnlyList<AniListMedia>> SearchWithFallbackAsync(
		string name,
		CancellationToken cancellationToken)
	{
		foreach (var variant in SearchVariants(name))
		{
			var results = await aniList.SearchAsync(variant, cancellationToken);
			if (results.Count == 0) continue;

			if (!ReferenceEquals(variant, name))
				logger.LogDebug("AniList found nothing for '{Name}'; '{Variant}' returned {Count}.", name, variant, results.Count);

			return results;
		}

		return [];
	}

	private static IEnumerable<string> SearchVariants(string name)
	{
		yield return name;

		// A subtitle after a colon or dash is frequently punctuated differently, or absent from
		// AniList's romaji title entirely.
		var head = name.Split(':', '—', '–', '|')[0].Trim();
		if (head.Length > 0 && !string.Equals(head, name, StringComparison.Ordinal))
			yield return head;

		// Last resort: the first few words. Short enough that a word-boundary or vowel-length
		// difference further along cannot suppress the match.
		var words = head.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		if (words.Length > 3)
			yield return string.Join(' ', words.Take(3));
	}

	/// <param name="aniListMalId">The MAL id AniList itself gives the entry, for when arm-server has none.</param>
	private async Task ApplyWinnerAsync(Title title, ExternalIdCandidate winner, int? aniListMalId, CancellationToken cancellationToken)
	{
		// Written even when another title holds the same id: only approved ids are unique, and a
		// shared provisional id is the strongest duplicate evidence there is.
		title.ExternalIds.AniListId = winner.AniListId;
		// Belonged to whatever entry was there before; cross-mapping fills them for this one.
		title.ExternalIds.MalId = null;
		title.ExternalIds.AniDbId = null;
		title.ExternalIds.State = ResolutionState.Provisional;
		title.ExternalIds.ResolvedAt = DateTime.UtcNow;

		title.AiringYear = winner.SeasonYear;
		title.AiringSeason = winner.Season;
		title.AiringStartDate = winner.StartDate;

		// The winner's depth is persisted and later compared against other titles during duplicate
		// detection, so it has to be a number rather than a bound. One uncapped walk, only for the
		// candidate that actually won.
		if (winner.SequelDepth is null)
		{
			var exact = await aniList.GetSequelDepthAsync(winner.AniListId, countCap: null, cancellationToken);
			winner.SequelDepth = exact is { IsExact: true } resolved ? resolved.Value : null;
		}

		title.SequelDepth = winner.SequelDepth;

		await CrossMapAsync(title, winner.AniListId, aniListMalId, cancellationToken);

		title.ExternalNames = [.. new[] { winner.RomajiTitle, winner.EnglishTitle }
			.Where(n => !string.IsNullOrWhiteSpace(n))
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.Cast<string>()];

		logger.LogInformation(
			"Resolved title {TitleId} to AniList {AniListId} provisionally (score {Score}).",
			title.Id, winner.AniListId, winner.Score);
	}

	private async Task CrossMapAsync(Title title, int aniListId, int? aniListMalId, CancellationToken cancellationToken)
	{
		// arm-server misses entries AniList itself links to MAL, such as some Korean films; its MAL
		// link also opens where AniList hides an adult entry from a visitor not logged in.
		title.ExternalIds.MalId = aniListMalId;
		try
		{
			// Null body, not 404, when arm-server has no mapping for this id.
			var ids = await armServer.GetIdsAsync("anilist", aniListId, cancellationToken);
			if (ids is null)
			{
				logger.LogDebug("arm-server has no mapping for AniList {AniListId}.", aniListId);
				return;
			}

			title.ExternalIds.MalId = ids.MyAnimeList ?? aniListMalId;
			title.ExternalIds.AniDbId = ids.AniDb;
		}
		catch (Exception ex)
		{
			// Cross-mapping is enrichment. Losing the AniDB link is a cosmetic failure;
			// failing the whole job would discard a good AniList resolution over it.
			logger.LogWarning(ex, "arm-server lookup failed for AniList {AniListId}; ids left unset.", aniListId);
		}
	}

	/// <summary>Everything read from the entry the title was matched to before.</summary>
	private static void ForgetPreviousMatch(Title title)
	{
		title.ExternalIds.AniListId = null;
		title.ExternalIds.MalId = null;
		title.ExternalIds.AniDbId = null;
		title.AiringYear = null;
		title.AiringSeason = null;
		title.AiringStartDate = null;
		title.SequelDepth = null;
		title.ExternalNames = [];
	}

	private static AiringSeason? ParseSeason(string? season) =>
		Enum.TryParse<AiringSeason>(season, ignoreCase: true, out var parsed) ? parsed : null;
}
