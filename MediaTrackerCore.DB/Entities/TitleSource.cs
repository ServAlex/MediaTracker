using MediaTrackerCore.DB.Enums;

namespace MediaTrackerCore.DB.Entities;

public class TitleSource
{
	public Guid Id { get; set; }
	public Title? Title { get; set; }
	public Guid TitleId { get; set; }
	public bool IsPrimary { get; set; }
	public string? Link { get; set; }
	public string? ReleaserName { get; set; }
	public string? ChannelId { get; set; }
	public DateTime RegisteredDate { get; set; }
	public DateTime? OriginalDate { get; set; }
	public List<string> Links { get; set; } = [];
	public List<string> Tags { get; set; } = [];
}