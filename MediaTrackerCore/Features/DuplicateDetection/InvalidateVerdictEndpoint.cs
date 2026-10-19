using FastEndpoints;
using MediaTrackerCore.DB;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Infrastructure.BackgroundJobs;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.DuplicateDetection;

public sealed record InvalidateVerdictRequest
{
	public Guid Id { get; init; }
}

/// <summary>
/// Undoes a verdict given by mistake. Detection runs again for both titles, so the pair is
/// proposed by the normal route if it still scores.
/// </summary>
public sealed class InvalidateVerdictEndpoint(CoreContext db, IBackgroundJobQueue queue)
	: Endpoint<InvalidateVerdictRequest, Results<NoContent, NotFound>>
{
	public override void Configure()
	{
		Delete("verdicts/{id:guid}");
		Group<DuplicatesGroup>();
	}

	public override async Task<Results<NoContent, NotFound>> ExecuteAsync(InvalidateVerdictRequest req, CancellationToken ct)
	{
		var verdict = await db.TitleMatchVerdicts.FirstOrDefaultAsync(v => v.Id == req.Id, ct);
		if (verdict is null) return TypedResults.NotFound();

		db.TitleMatchVerdicts.Remove(verdict);
		await db.SaveChangesAsync(ct);

		var titles = await db.Titles
			.Where(t => t.Id == verdict.TitleAId || t.Id == verdict.TitleBId)
			.Select(t => t.Id)
			.ToListAsync(ct);
		foreach (var titleId in titles)
			await queue.EnqueueAsync(BackgroundJobKind.DetectDuplicates, titleId, ct);

		return TypedResults.NoContent();
	}
}
