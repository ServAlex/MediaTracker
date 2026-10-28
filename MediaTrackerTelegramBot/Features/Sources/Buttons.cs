using MediaTrackerTelegramBot.Messaging.Buttons;

namespace MediaTrackerTelegramBot.Features.Sources;

/// <summary>A message with a button per source of the title, each parsing its post again.</summary>
[ButtonTag("rsm")]
public record ReparseMenuData(Guid Id, DetailsOrigin? Origin = null) : ReplyData
{
	public override string[] Values => [ShortId.Write(Id), .. Origin?.Values ?? []];

	public static ReplyData? Parse(string rest) =>
		rest.Split(':', 2) is [var id, .. var origin]
		&& ShortId.Read(id) is { } titleId
		&& DetailsOrigin.ParseOptional(origin.FirstOrDefault()) is (true, var from)
			? new ReparseMenuData(titleId, from)
			: null;
}

/// <summary>Carries the source, not its title, as <see cref="SetPrimarySourceData"/> does.</summary>
[ButtonTag("rsp")]
public record ReparseSourceData(Guid SourceId, DetailsOrigin? Origin = null) : ReplyData
{
	public override string[] Values => [ShortId.Write(SourceId), .. Origin?.Values ?? []];

	public static ReplyData? Parse(string rest) =>
		rest.Split(':', 2) is [var source, .. var origin]
		&& ShortId.Read(source) is { } sourceId
		&& DetailsOrigin.ParseOptional(origin.FirstOrDefault()) is (true, var from)
			? new ReparseSourceData(sourceId, from)
			: null;
}

[ButtonTag("psm")]
public record PrimarySourceMenuData(Guid Id, ListPosition? In = null) : TitleInListReplyData(Id, In)
{
	public static ReplyData? Parse(string rest) => Read(rest) is var (id, at) ? new PrimarySourceMenuData(id, at) : null;
}

/// <summary>Carries the source, not its title: Core finds the title from it.</summary>
[ButtonTag("psp")]
public record SetPrimarySourceData(Guid SourceId, DetailsOrigin? Origin = null) : ReplyData
{
	public override string[] Values => [ShortId.Write(SourceId), .. Origin?.Values ?? []];

	public static ReplyData? Parse(string rest) =>
		rest.Split(':', 2) is [var source, .. var origin]
		&& ShortId.Read(source) is { } sourceId
		&& DetailsOrigin.ParseOptional(origin.FirstOrDefault()) is (true, var from)
			? new SetPrimarySourceData(sourceId, from)
			: null;
}

/// <summary>A message with a button per source of the title other than the main one, each splitting it off.</summary>
[ButtonTag("ssm")]
public record SplitSourceMenuData(Guid Id, DetailsOrigin? Origin = null) : ReplyData
{
	public override string[] Values => [ShortId.Write(Id), .. Origin?.Values ?? []];

	public static ReplyData? Parse(string rest) =>
		rest.Split(':', 2) is [var id, .. var origin]
		&& ShortId.Read(id) is { } titleId
		&& DetailsOrigin.ParseOptional(origin.FirstOrDefault()) is (true, var from)
			? new SplitSourceMenuData(titleId, from)
			: null;
}

/// <summary>Carries the source, not its title, as <see cref="SetPrimarySourceData"/> does.</summary>
[ButtonTag("ssp")]
public record SplitSourceData(Guid SourceId, DetailsOrigin? Origin = null) : ReplyData
{
	public override string[] Values => [ShortId.Write(SourceId), .. Origin?.Values ?? []];

	public static ReplyData? Parse(string rest) =>
		rest.Split(':', 2) is [var source, .. var origin]
		&& ShortId.Read(source) is { } sourceId
		&& DetailsOrigin.ParseOptional(origin.FirstOrDefault()) is (true, var from)
			? new SplitSourceData(sourceId, from)
			: null;
}

/// <summary>Asks for a link to add as a source of the title.</summary>
[ButtonTag("asr")]
public record AddSourceData(Guid Id, ListPosition? In = null) : TitleInListReplyData(Id, In)
{
	public static ReplyData? Parse(string rest) => Read(rest) is var (id, at) ? new AddSourceData(id, at) : null;
}
