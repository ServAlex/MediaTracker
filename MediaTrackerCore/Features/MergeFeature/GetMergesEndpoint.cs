using FastEndpoints;
using MediaTrackerContracts.Titles;
using Microsoft.AspNetCore.Http.HttpResults;

namespace MediaTrackerCore.Features.MergeFeature;

public sealed record GetMergesRequest
{
	public Guid Id { get; init; }
}

/// <summary>The titles merged into this one that can be taken back out, newest first.</summary>
public sealed class GetMergesEndpoint(TitleMergeUndoer undoer) : Endpoint<GetMergesRequest, Ok<List<MergeRecordDto>>>
{
	public override void Configure()
	{
		Get("/titles/{id:guid}/merges");
		Description(d => d.WithTags("Merge"));
	}

	public override async Task<Ok<List<MergeRecordDto>>> ExecuteAsync(GetMergesRequest req, CancellationToken ct) =>
		TypedResults.Ok((await undoer.UndoableAsync(req.Id, ct))
			.Select(m => new MergeRecordDto(
				m.Record.Id,
				m.Record.LoserTitleId,
				m.Loser.Name,
				m.SourcesLeft.Count,
				m.Record.MergedAt,
				m.Record.MergedBy))
			.ToList());
}
