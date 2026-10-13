using System.Text.Json;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Features.DuplicateDetection;

namespace MediaTrackerCore.Tests.Infrastructure;

/// <summary>Titles written by tools/export_core_titles.py, as entities.</summary>
public sealed class ExportedTitles(Dictionary<Guid, Title> titles)
{
	public static ExportedTitles Load(string path)
	{
		var exported = JsonSerializer.Deserialize<List<ExportedTitle>>(File.ReadAllText(path), CoreFixture.Json)!;
		return new ExportedTitles(exported.Select(e => e.ToEntity()).ToDictionary(t => t.Id));
	}

	public MatchSubject Subject(string reference) => reference.Split(':', 2) switch
	{
		["title", var id] => MatchSubject.From(titles[Guid.Parse(id)]),
		["source", var id] => MatchSubject.From(Alone(Guid.Parse(id))),
		_ => throw new ArgumentException($"Unknown reference '{reference}'.")
	};

	/// <summary>A source as a title of its own: nothing resolved, nothing but what its post said.</summary>
	private Title Alone(Guid sourceId)
	{
		var source = titles.Values.SelectMany(t => t.Sources).Single(s => s.Id == sourceId);
		return new Title { Name = source.Names.FirstOrDefault() ?? "", Sources = [source] };
	}

	private sealed record ExportedTitle(
		Guid Id,
		string Name,
		List<string> AlternativeNames,
		ExportedIds ExternalIds,
		int? AiringYear,
		int? SequelDepth,
		List<ExportedSource> Sources)
	{
		public Title ToEntity() => new()
		{
			Id = Id,
			Name = Name,
			AlternativeNames = AlternativeNames,
			ExternalIds = new ExternalIds { AniListId = ExternalIds.AniListId, State = ExternalIds.State },
			AiringYear = AiringYear,
			SequelDepth = SequelDepth,
			Sources = [.. Sources.Select(s => new TitleSource
			{
				Id = s.Id,
				TitleId = Id,
				Names = s.Names,
				ParsedSeason = s.ParsedSeason,
				Year = s.Year,
				Tags = s.Tags,
				Link = s.Link,
				ReleaserName = s.ReleaserName,
				ChannelId = s.ChannelId,
				OriginalDate = s.OriginalDate
			})]
		};
	}

	private sealed record ExportedIds(int? AniListId, ResolutionState State);

	private sealed record ExportedSource(
		Guid Id,
		string Link,
		string ReleaserName,
		string ChannelId,
		DateTime OriginalDate,
		List<string> Names,
		int ParsedSeason,
		int? Year,
		List<string> Tags);
}
