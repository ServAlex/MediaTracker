using MediaTrackerContracts.Titles;
using MediaTrackerContracts.TitleSources;
using Refit;

namespace MediaTrackerContracts;

public interface ICoreApi
{
	// Titles
	[Get("/titles")]
	Task<List<TitleDto>> GetTitles([Query] string? query = null, [Query] TitleStatus? status = null);

	[Get("/titles/{id}")]
	Task<TitleDto> GetTitle(Guid id);

	[Post("/titles")]
	Task<TitleDto> CreateTitle([Body] CreateTitleDto dto);

	[Put("/titles/{id}")]
	Task UpdateTitle(Guid id, [Body] UpdateTitleDto dto);

	[Delete("/titles/{id}")]
	Task DeleteTitle(Guid id);

	// TitleSources
	[Get("/titles/{titleId}/sources")]
	Task<List<TitleSourceDto>> GetSourcesForTitle(Guid titleId);

	[Post("/titles/{titleId}/sources")]
	Task<TitleSourceDto> CreateSource(Guid titleId, [Body] CreateTitleSourceDto dto);

	[Get("/title-sources/{sourceId}")]
	Task<TitleSourceDto> GetSource(Guid sourceId);

	[Put("/title-sources/{sourceId}")]
	Task UpdateSource(Guid sourceId, [Body] UpdateTitleSourceDto dto);

	[Delete("/title-sources/{sourceId}")]
	Task DeleteSource(Guid sourceId);

	[Post("/title-sources/{sourceId}/promote")]
	Task<TitleSourceDto> PromoteSource(Guid sourceId);
}