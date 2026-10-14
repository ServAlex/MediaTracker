using System.Text.Json;
using MediaTrackerContracts.TitleSources;
using MediaTrackerContracts.Titles;
using MediaTrackerTelegramBot.Messaging.Buttons;

namespace MediaTrackerTelegramBot.Features.Releases;

/// <summary>
/// Puts a forwarded release on the title picked for it, or on a new one called <see cref="Name"/>
/// when <see cref="TitleId"/> is null. Carries the whole release, so it always travels through the
/// callback cache.
/// </summary>
[ButtonTag("rr")]
public record RegisterReleaseData(Guid? TitleId, TitleStatus? Status, string Name, CreateTitleSourceDto Source) : ReplyData
{
	private sealed record Release(string Name, CreateTitleSourceDto Source);

	// The name and the release are free text, so they go last, as one value.
	public override string[] Values =>
		[TitleId?.ToString("N") ?? "", Status?.ToString() ?? "", JsonSerializer.Serialize(new Release(Name, Source))];

	public static ReplyData? Parse(string rest)
	{
		if (rest.Split(':', 3) is not [var id, var status, var json]) return null;
		if (Value.OptionalEnum<TitleStatus>(status) is not (true, var parsed)) return null;

		Guid? titleId = id.Length == 0 ? null : Value.Id(id);
		if (id.Length > 0 && titleId is null) return null;

		try
		{
			return JsonSerializer.Deserialize<Release>(json) is { } release
				? new RegisterReleaseData(titleId, parsed, release.Name, release.Source)
				: null;
		}
		catch (JsonException)
		{
			return null;
		}
	}
}
