using System.Net;
using System.Net.Http.Json;
using MediaTrackerContracts.Notifications;
using MediaTrackerCore.DB.Entities;
using MediaTrackerCore.Tests.Infrastructure;

namespace MediaTrackerCore.Tests;

[Collection(nameof(CoreCollection))]
public sealed class NotificationEndpointTests(CoreFixture core)
{
	[Fact]
	public async Task A_dismissed_notification_is_neither_listed_nor_counted()
	{
		var kept = await AddNotificationAsync();
		var dismissed = await AddNotificationAsync();

		Assert.Equal(HttpStatusCode.NoContent, (await core.Client.PostAsync($"/notifications/{dismissed.Id}/dismiss", null)).StatusCode);

		var listed = (await core.Client.GetFromJsonAsync<List<NotificationDto>>("/notifications", CoreFixture.Json))!;
		var count = (await core.Client.GetFromJsonAsync<NotificationCountDto>("/notifications/count", CoreFixture.Json))!;

		Assert.Contains(listed, n => n.Id == kept.Id);
		Assert.DoesNotContain(listed, n => n.Id == dismissed.Id);
		Assert.Equal(listed.Count, count.Count);
	}

	[Fact]
	public async Task Lists_the_newest_first_with_its_payload()
	{
		var older = await AddNotificationAsync(DateTime.UtcNow.AddMinutes(-5));
		var newer = await AddNotificationAsync(DateTime.UtcNow);

		var listed = (await core.Client.GetFromJsonAsync<List<NotificationDto>>("/notifications", CoreFixture.Json))!;

		var ours = listed.Where(n => n.Id == older.Id || n.Id == newer.Id).ToList();
		Assert.Equal([newer.Id, older.Id], ours.Select(n => n.Id));
		Assert.Equal(42, ours[0].Payload!.Value.GetProperty("score").GetInt32());
		Assert.Equal(NotificationKind.DuplicatesDetected, ours[0].Kind);
	}

	[Fact]
	public async Task Dismissing_again_is_harmless_and_an_unknown_id_is_not_found()
	{
		var notification = await AddNotificationAsync();

		await core.Client.PostAsync($"/notifications/{notification.Id}/dismiss", null);
		var again = await core.Client.PostAsync($"/notifications/{notification.Id}/dismiss", null);
		var unknown = await core.Client.PostAsync($"/notifications/{Guid.NewGuid()}/dismiss", null);

		Assert.Equal(HttpStatusCode.NoContent, again.StatusCode);
		Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
	}

	private async Task<Notification> AddNotificationAsync(DateTime? createdAt = null)
	{
		var notification = new Notification
		{
			Id = Guid.NewGuid(),
			Kind = NotificationKind.DuplicatesDetected,
			Summary = "Possible duplicate",
			Payload = """{"score": 42}""",
			CreatedAt = createdAt ?? DateTime.UtcNow
		};

		await using var db = core.NewContext();
		db.Notifications.Add(notification);
		await db.SaveChangesAsync();
		return notification;
	}
}
