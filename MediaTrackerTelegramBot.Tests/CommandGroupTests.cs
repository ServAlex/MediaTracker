using MediaTracker.Ai.ReleaseParsing;
using MediaTracker.Ai.ModelStatus;
using MediaTracker.Ai.RequestQuota;
using MediaTrackerContracts;
using MediaTrackerTelegramBot.DB;
using MediaTrackerTelegramBot.Tests.Replay;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Refit;
using MediaTrackerTelegramBot.Messaging.Commands;
using MediaTrackerTelegramBot.Messaging.Updates;

namespace MediaTrackerTelegramBot.Tests;

/// <summary>
/// The menu offers the groups and the few commands suggested on their own, so a command in none of
/// them is one nobody finds.
/// </summary>
public sealed class CommandGroupTests
{
	[Fact]
	public void Every_listed_command_is_in_exactly_one_group()
	{
		var commands = Commands();
		var groups = commands.OfType<CommandGroupHandler>().ToList();

		Assert.All(
			commands.Where(c => c.Listed && !c.Suggested),
			command => Assert.Single(groups, g => g.Members.Contains(command.GetType())));
	}

	[Fact]
	public void Every_group_member_is_a_command()
	{
		var types = Commands().Select(c => c.GetType()).ToHashSet();

		Assert.All(Commands().OfType<CommandGroupHandler>().SelectMany(g => g.Members), member => Assert.Contains(member, types));
	}

	private static List<CommandHandler> Commands()
	{
		var services = new ServiceCollection();
		services.AddLogging();
		services.AddSingleton(new UserWhitelist([1]));
		services.AddSingleton<IReleaseParser>(new RecordedReleaseParser([]));
		services.AddSingleton<IRequestQuota>(new UnusedRequestQuota());
		services.AddSingleton<IModelStatus>(new UnusedModelStatus());
		services.AddBot();
		// Constructed, never connected to.
		services.AddDbContext<BotContext>(o => o.UseNpgsql("Host=unused"));
		services.AddRefitGeneratedClient<ICoreApi>().ConfigureHttpClient(c => c.BaseAddress = new Uri("http://unused"));

		using var provider = services.BuildServiceProvider();
		using var scope = provider.CreateScope();
		return [.. scope.ServiceProvider.GetServices<IMessageHandler>().OfType<CommandHandler>()];
	}
}
