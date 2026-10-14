using MediaTrackerTelegramBot.Messaging.Buttons;

namespace MediaTrackerTelegramBot.Features.Duplicates.Absorb;

[ButtonTag("abp")]
public record AbsorbPromptData(Guid Id) : TitleIdReplyData<AbsorbPromptData>(Id);

/// <summary>Merges one title into another, both picked by hand rather than proposed by detection.</summary>
/// <param name="PromptId">The "find a duplicate" prompt the pick answered, deleted once this is decided.</param>
[ButtonTag("tm")]
public record TitleMergeData(Guid LoserId, Guid WinnerId, int PromptId) : ReplyData
{
	public override string[] Values => [ShortId.Write(LoserId), ShortId.Write(WinnerId), PromptId.ToString()];

	public static ReplyData? Parse(string rest) =>
		rest.Split(':') is [var loser, var winner, var prompt]
		&& (ShortId.Read(loser), ShortId.Read(winner)) is ({ } l, { } w)
		&& int.TryParse(prompt, out var promptId)
			? new TitleMergeData(l, w, promptId)
			: null;
}

/// <summary>Drops a merge confirmation, keeping the way to both titles' details.</summary>
/// <param name="PromptId">As <see cref="TitleMergeData.PromptId"/>.</param>
[ButtonTag("tmc")]
public record TitleMergeCancelData(Guid FirstId, Guid SecondId, int PromptId) : ReplyData
{
	public override string[] Values => [ShortId.Write(FirstId), ShortId.Write(SecondId), PromptId.ToString()];

	public static ReplyData? Parse(string rest) =>
		rest.Split(':') is [var first, var second, var prompt]
		&& (ShortId.Read(first), ShortId.Read(second)) is ({ } f, { } s)
		&& int.TryParse(prompt, out var promptId)
			? new TitleMergeCancelData(f, s, promptId)
			: null;
}
