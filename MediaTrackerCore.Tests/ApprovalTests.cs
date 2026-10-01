using System.Net;
using System.Net.Http.Json;
using MediaTrackerContracts.Titles;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Tests;

[Collection(nameof(CoreCollection))]
public sealed class ApprovalTests(CoreFixture core)
{
	[Fact]
	public async Task Approves_a_provisional_id_and_says_nothing_was_merged()
	{
		var title = await AddTitleAsync(ResolutionState.Provisional);

		var response = await ApproveAsync(title.Id);

		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		Assert.Equal(new ApproveExternalIdsResultDto(title.Id, null),
			await response.Content.ReadFromJsonAsync<ApproveExternalIdsResultDto>(CoreFixture.Json));

		await using var db = core.NewContext();
		var approved = await db.Titles.SingleAsync(t => t.Id == title.Id);
		Assert.Equal(ResolutionState.Approved, approved.ExternalIds.State);
		Assert.Equal("test", approved.ExternalIds.ApprovedBy);
	}

	[Fact]
	public async Task Answers_the_same_when_approved_again()
	{
		var title = await AddTitleAsync(ResolutionState.Approved);

		var response = await ApproveAsync(title.Id);

		Assert.Equal(new ApproveExternalIdsResultDto(title.Id, null),
			await response.Content.ReadFromJsonAsync<ApproveExternalIdsResultDto>(CoreFixture.Json));
	}

	[Fact]
	public async Task Conflicts_when_there_is_nothing_to_approve()
	{
		var title = await AddTitleAsync(ResolutionState.NoMatch);

		Assert.Equal(HttpStatusCode.Conflict, (await ApproveAsync(title.Id)).StatusCode);
	}

	private Task<HttpResponseMessage> ApproveAsync(Guid id) =>
		core.Client.PostAsJsonAsync($"/titles/{id}/approve-external-id-resolution", new ApproveExternalIdsDto("test"));

	private async Task<Title> AddTitleAsync(ResolutionState state)
	{
		var title = new Title
		{
			Id = Guid.NewGuid(),
			Name = "Approval",
			ExternalIds = new ExternalIds
			{
				AniListId = state == ResolutionState.NoMatch ? null : Random.Shared.Next(100_000, int.MaxValue),
				State = state
			}
		};

		await using var db = core.NewContext();
		db.Titles.Add(title);
		await db.SaveChangesAsync();
		return title;
	}
}
