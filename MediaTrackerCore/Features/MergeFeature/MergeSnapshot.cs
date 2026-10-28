using System.Text.Json;
using System.Text.Json.Serialization;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB.Entities;

namespace MediaTrackerCore.Features.MergeFeature;

/// <summary>One side of a merge as it was just before it: its own fields, and which sources were its.</summary>
/// <remarks><see cref="CreatedAt"/> and <see cref="MergeSnapshotIds.ResolvedAt"/> are missing from older records.</remarks>
public sealed record MergeSnapshot(
	string Name,
	List<string> AlternativeNames,
	List<string> ExternalNames,
	TitleStatus Status,
	List<string> Tags,
	List<string> ExternalLinks,
	MergeSnapshotIds ExternalIds,
	AiringSeason? AiringSeason,
	int? AiringYear,
	int? SequelDepth,
	DateTime? AiringStartDate,
	DateTime? CreatedAt,
	Guid? PrimarySourceId,
	List<Guid> SourceIds)
{
	private static readonly JsonSerializerOptions Options = new()
	{
		Converters = { new JsonStringEnumConverter() }
	};

	public static MergeSnapshot Of(Title title) => new(
		title.Name,
		title.AlternativeNames,
		title.ExternalNames,
		title.Status,
		title.Tags,
		title.ExternalLinks,
		new MergeSnapshotIds(
			title.ExternalIds.AniListId,
			title.ExternalIds.MalId,
			title.ExternalIds.AniDbId,
			title.ExternalIds.State,
			title.ExternalIds.ResolvedAt,
			title.ExternalIds.ApprovedBy),
		title.AiringSeason,
		title.AiringYear,
		title.SequelDepth,
		title.AiringStartDate,
		title.CreatedAt,
		title.Sources.FirstOrDefault(s => s.IsPrimary)?.Id,
		[.. title.Sources.Select(s => s.Id)]);

	public string Serialize() => JsonSerializer.Serialize(this, Options);

	public static MergeSnapshot Read(string json) =>
		JsonSerializer.Deserialize<MergeSnapshot>(json, Options)
		?? throw new InvalidOperationException("A merge snapshot is empty.");
}

public sealed record MergeSnapshotIds(
	int? AniListId,
	int? MalId,
	int? AniDbId,
	ResolutionState State,
	DateTime? ResolvedAt,
	string? ApprovedBy);
