using MediaTrackerContracts.Duplicates;
using MediaTrackerContracts.Notifications;
using MediaTrackerContracts.Status;
using MediaTrackerContracts.Titles;
using MediaTrackerContracts.TitleSources;
using Refit;

namespace MediaTrackerContracts;

public interface ICoreApi
{
	// Titles
	[Get("/titles")]
	Task<List<TitleDto>> GetTitles(
		[Query] string? query = null,
		[Query] TitleStatus? status = null,
		[Query] ResolutionState? externalIdState = null,
		[Query] int? minSources = null);

	[Get("/titles/{id}")]
	Task<TitleDto> GetTitle(Guid id);

	[Get("/titles/{id}/external-id-candidates")]
	Task<List<ExternalIdCandidateDto>> GetExternalIdCandidates(Guid id);

	[Post("/titles")]
	Task<TitleDto> CreateTitle([Body] CreateTitleDto dto);

	[Post("/titles/from-external-id")]
	Task<AddedTitleDto> AddTitleFromExternalId([Body] AddTitleFromExternalIdDto dto);

	[Post("/titles/{id}/name")]
	Task RenameTitle(Guid id, [Body] RenameTitleDto dto);

	[Post("/titles/{id}/tags")]
	Task AddTitleTag(Guid id, [Body] TitleTagDto dto);

	[Delete("/titles/{id}/tags")]
	Task RemoveTitleTag(Guid id, [Query] string tag);

	[Get("/titles/same-release")]
	Task<List<TitleDto>> FindSameRelease([Query(CollectionFormat.Multi)] IEnumerable<string> names, int season);

	[Get("/titles/status-counts")]
	Task<List<TitleStatusCountDto>> GetTitleStatusCounts();

	[Get("/titles/tags")]
	Task<List<string>> GetTags([Query] string? query = null);

	[Post("/titles/{id}/status")]
	Task SetTitleStatus(Guid id, [Body] SetTitleStatusDto dto);

	[Delete("/titles/{id}")]
	Task DeleteTitle(Guid id);

	[Post("/titles/{id}/retry-external-id-resolution")]
	Task RetryTitleExternalIdResolution(Guid id);

	[Post("/titles/{id}/merge-into/{targetId}")]
	Task<TitleDto> MergeTitle(Guid id, Guid targetId, [Body] MergeTitlesDto dto);

	[Get("/titles/{id}/merges")]
	Task<List<MergeRecordDto>> GetMerges(Guid id);

	[Post("/merges/{id}/undo")]
	Task<TitleDto> UndoMerge(Guid id, [Body] UndoMergeDto dto);

	[Post("/titles/{id}/external-id")]
	Task<ApproveExternalIdsResultDto> SetExternalId(Guid id, [Body] SetExternalIdDto dto);

	[Post("/titles/{id}/approve-external-id-resolution")]
	Task<ApproveExternalIdsResultDto> ApproveTitleExternalIdResolution(Guid id, [Body] ApproveExternalIdsDto dto);

	// AniList
	[Get("/anilist/search")]
	Task<List<AniListEntryDto>> SearchAniList([Query] string query);

	// TitleSources
	[Get("/titles/{titleId}/sources")]
	Task<List<TitleSourceDto>> GetSourcesForTitle(Guid titleId);

	[Post("/titles/{titleId}/sources")]
	Task<TitleSourceDto> CreateSource(Guid titleId, [Body] CreateTitleSourceDto dto);

	[Get("/title-sources/{sourceId}")]
	Task<TitleSourceDto> GetSource(Guid sourceId);

	[Post("/title-sources/{sourceId}/post")]
	Task SetSourcePost(Guid sourceId, [Body] SourcePostDto dto);

	[Delete("/title-sources/{sourceId}")]
	Task DeleteSource(Guid sourceId);

	[Post("/title-sources/{sourceId}/promote")]
	Task<TitleSourceDto> PromoteSource(Guid sourceId);

	[Post("/title-sources/{sourceId}/split")]
	Task<TitleDto> SplitSource(Guid sourceId, [Body] SplitSourceDto dto);

	[Post("/title-sources/{sourceId}/parsed")]
	Task SetSourceParsed(Guid sourceId, [Body] ParsedSourceDto dto);

	// Duplicates
	[Get("/duplicates")]
	Task<List<DuplicateCandidateDto>> GetDuplicates(
		[Query] MatchCandidateState? state = null,
		[Query] Guid? titleId = null,
		[Query] string? query = null);

	[Post("/duplicates/{id}/merge")]
	Task MergeDuplicate(Guid id, [Body] MergeCandidateDto dto);

	[Post("/duplicates/{id}/not-duplicate")]
	Task MarkNotDuplicate(Guid id, [Body] NotDuplicateDto dto);

	[Get("/duplicates/verdicts")]
	Task<List<VerdictDto>> GetVerdicts([Query] Guid? titleId = null);

	[Delete("/duplicates/verdicts/{id}")]
	Task InvalidateVerdict(Guid id);

	[Post("/duplicates/sweep")]
	Task<SweepResultDto> SweepDuplicates();

	// Notifications
	[Get("/notifications")]
	Task<List<NotificationDto>> GetNotifications();

	[Get("/notifications/count")]
	Task<NotificationCountDto> GetNotificationCount();

	[Post("/notifications/{id}/dismiss")]
	Task DismissNotification(Guid id);

	// Status
	[Get("/status")]
	Task<CoreStatusDto> GetStatus();

	[Get("/system")]
	Task<SystemInfoDto> GetSystemInfo();

	// DevTools
	[Post("/dev/reset")]
	Task ResetDatabase();

	[Get("/dev/db-info")]
	Task<string> GetDbInfo();

	[Get("/dev/migrations")]
	Task<string> GetMigrationStatus();
}