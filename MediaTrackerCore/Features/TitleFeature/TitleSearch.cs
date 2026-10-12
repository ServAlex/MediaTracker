using System.Linq.Expressions;
using MediaTrackerCore.DB.Entities;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.TitleFeature;

/// <summary>What "a title matching this text" means, wherever titles are searched.</summary>
public static class TitleSearch
{
	private const string Escape = "\\";

	/// <summary>
	/// Case-insensitive substring of the name, alternative names, sources' names, or any tag. The
	/// query is literal text: ILIKE would read its '%' and '_' as wildcards, and '_' is in every hashtag.
	/// </summary>
	public static Expression<Func<Title, bool>> Matching(string query)
	{
		var pattern = $"%{Literal(query)}%";
		return t =>
			EF.Functions.ILike(t.Name, pattern, Escape) ||
			t.AlternativeNames.Any(name => EF.Functions.ILike(name, pattern, Escape)) ||
			t.ExternalNames.Any(name => EF.Functions.ILike(name, pattern, Escape)) ||
			t.Sources.Any(s => s.Names.Any(name => EF.Functions.ILike(name, pattern, Escape))) ||
			t.Tags.Any(tag => EF.Functions.ILike(tag, pattern, Escape)) ||
			t.Sources.Any(s => s.Tags.Any(tag => EF.Functions.ILike(tag, pattern, Escape)));
	}

	private static string Literal(string text) =>
		text.Replace(Escape, Escape + Escape).Replace("%", Escape + "%").Replace("_", Escape + "_");
}
