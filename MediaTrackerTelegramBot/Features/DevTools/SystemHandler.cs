using System.Diagnostics;
using System.Reflection;
using MediaTracker.Ai;
using MediaTrackerContracts;
using MediaTrackerContracts.Status;
using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using MediaTrackerTelegramBot.Messaging.Commands;
using static MediaTrackerTelegramBot.Messaging.TelegramHtml;

namespace MediaTrackerTelegramBot.Features.DevTools;

/// <summary>What is running: the build and environment of the bot and of Core, and the models parsing forwards.</summary>
public sealed class SystemHandler(ICoreApi api, IOptions<AiModuleOptions> ai) : CommandHandler("/system", "Show versions, environment and models")
{
	public override async Task HandleAsync(MessageContext context, CancellationToken ct)
	{
		var bot = new SystemInfoDto(
			typeof(SystemHandler).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown",
			// As Program.cs reads it: the tests build no host to ask.
			Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production",
			Process.GetCurrentProcess().StartTime);

		string core;
		try
		{
			core = Describe(await api.GetSystemInfo());
		}
		catch (Exception e) when (e is not OperationCanceledException)
		{
			core = $"unreachable: {Escape(e.Message)}";
		}

		var options = ai.Value;
		List<string> lines =
		[
			"<b>Telegram bot</b>",
			Describe(bot),
			"",
			"<b>Core</b>",
			core,
			"",
			"<b>Release parsing</b>",
			$"model: {Escape(options.Model)}",
			$"fallbacks: {(options.FallbackModels.Count > 0 ? Escape(string.Join(", ", options.FallbackModels)) : "none")}",
			$"rate limit: {options.RequestsPerMinute} a minute"
		];

		await context.Bot.SendMessage(context.ChatId, string.Join("\n", lines), parseMode: ParseMode.Html, cancellationToken: ct);
	}

	private static string Describe(SystemInfoDto info) =>
		$"version: {Escape(info.Version)}\n" +
		$"environment: {Escape(info.Environment)}\n" +
		$"started: {info.StartedAt.ToUniversalTime():yyyy-MM-dd HH:mm} UTC";
}
