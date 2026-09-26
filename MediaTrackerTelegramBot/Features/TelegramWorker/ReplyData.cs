using System.Text.Json.Serialization;
using MediaTrackerContracts.Titles;
using MediaTrackerTelegramBot.DB.Enums;

namespace MediaTrackerTelegramBot.Features.TelegramWorker;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "t")]
[JsonDerivedType(typeof(SetRoleData), typeDiscriminator: "setRole")]
[JsonDerivedType(typeof(TitleDetailsData), typeDiscriminator: "td")]
[JsonDerivedType(typeof(TitleSetStatusShowMenuData), typeDiscriminator: "tssm")]
[JsonDerivedType(typeof(TitleSetStatusData), typeDiscriminator: "tss")]
[JsonDerivedType(typeof(ListTitlesWithStatusData), typeDiscriminator: "ls")]
[JsonDerivedType(typeof(TitleRenameData), typeDiscriminator: "tr")]
[JsonDerivedType(typeof(ApproveExternalIdsData), typeDiscriminator: "aei")]
[JsonDerivedType(typeof(TitleListPageData), typeDiscriminator: "tlp")]
[JsonDerivedType(typeof(TitleCardData), typeDiscriminator: "tc")]
[JsonDerivedType(typeof(NoopData), typeDiscriminator: "x")]
public abstract record ReplyData;

public record SetRoleData(ChatRole Role) : ReplyData;
public record TitleDetailsData(Guid Id) : ReplyData;
public record TitleSetStatusShowMenuData(Guid Id, string Name, TitleStatus Status) : ReplyData;
public record TitleSetStatusData(Guid Id, TitleStatus S, TitleStatus Was, string Name) : ReplyData;
public record ListTitlesWithStatusData(TitleStatus S): ReplyData;
public record TitleRenameData(Guid Id, string Name, string? Link) : ReplyData;
public record ApproveExternalIdsData(Guid Id) : ReplyData;

/// <summary>A page of the title list. The filter is the same pair GetTitles takes.</summary>
public record TitleListPageData(int Page, string? Query, TitleStatus? Status) : ReplyData;

public record TitleCardData(Guid Id) : ReplyData;

/// <summary>A button that only holds its place in the row, or shows the page count.</summary>
public record NoopData : ReplyData;