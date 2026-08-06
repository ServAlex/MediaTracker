using System.ComponentModel.DataAnnotations;
using MediaTrackerContracts.Titles;

namespace MediaTrackerCore.DB.Entities;

public class Title
{
	public Guid Id { get; set; }
	[Required]
	[StringLength(maximumLength:255)]
	public required string Name { get; set; }
	public TitleStatus Status { get; set; }
	public List<string> AlternativeNames { get; set; } = [];
	public List<string> Tags { get; set; } = [];
	public List<string> ExternalLinks { get; set; } = [];
	public List<TitleSource> Sources { get; set; } = [];
	public DateTime? AiringStartDate { get; set; }
}