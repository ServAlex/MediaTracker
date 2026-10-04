using System.Linq.Expressions;
using MediaTrackerCore.DB.Entities;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Features.TitleFeature;

/// <summary>What "a title matching this text" means, wherever titles are searched.</summary>
public static class TitleSearch
{
	/// <summary>Case-insensitive substring of the name, alternative names, sources' names, or any tag.</summary>
	public static Expression<Func<Title, bool>> Matching(string query)
	{
		var pattern = $"%{query}%";
		return t =>
			EF.Functions.ILike(t.Name, pattern) ||
			t.AlternativeNames.Any(name => EF.Functions.ILike(name, pattern)) ||
			t.ExternalNames.Any(name => EF.Functions.ILike(name, pattern)) ||
			t.Sources.Any(s => s.Names.Any(name => EF.Functions.ILike(name, pattern))) ||
			t.Tags.Any(tag => EF.Functions.ILike(tag, pattern)) ||
			t.Sources.Any(s => s.Tags.Any(tag => EF.Functions.ILike(tag, pattern)));
	}
}
