using MediaTrackerCore.DB.Enums;

namespace MediaTrackerCore.DB.Entities;

public class TitleSource
{
	public Guid Id { get; set; }
	public required Title Title { get; set; }
	public SourcePrimality Primality { get; set; }
	public string PostLink { get; set; }
	public string ChannelName { get; set; }
	public string ChannelId { get; set; }
	public DateTime ForwardedDate { get; set; }
	public DateTime OriginalDate { get; set; }
	public List<string> Links { get; set; } = [];
	public List<string> Tags { get; set; } = [];
}