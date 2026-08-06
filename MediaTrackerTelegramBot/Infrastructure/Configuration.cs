namespace MediaTrackerTelegramBot.Infrastructure;

public class Configuration
{
	public required TelegramSection Telegram { get; set; }
	public required ConnectionStringsSection ConnectionStrings { get; set; }
	public required CoreApiSection CoreApi { get; set; }
}

public class CoreApiSection
{
	public required string BaseUrl { get; set; }
}

public class TelegramSection
{
	public required string AccessToken { get; set; }
	public required long[] UserIdWhitelist { get; set; }
}

public sealed class ConnectionStringsSection
{
	public required string BotContext { get; set; }
}