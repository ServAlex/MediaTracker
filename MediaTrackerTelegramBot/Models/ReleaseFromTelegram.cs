namespace MediaTrackerTelegramBot.Models;

public class ReleaseFromTelegram
{
	//public string Summary { get; set; }
	public required string Title { get; set; }
	public List<string> AlternativeNames { get; set; } = [];
	public int SeasonNumber { get; set; }
	public List<string> Tags { get; set; } = [];
	public required string PostLink { get; set; }
	public required string ChannelName { get; set; }
	public required string ChannelId { get; set; }
	public List<string> Links { get; set; } = [];
	public DateTime ForwardedDate { get; set; }
	public DateTime OriginalDate { get; set; }
}