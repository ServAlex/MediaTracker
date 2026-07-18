namespace MediaTrackerTelegramBot.Infrastructure;

public class Configuration
{
	public required TelegramSection Telegram { get; set; }
}

public class TelegramSection
{
	public required string AccessToken { get; set; }
	public required long[] UserIdWhitelist { get; set; }
}