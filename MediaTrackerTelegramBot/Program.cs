using MediaTracker.Ai;
using MediaTrackerContracts;
using MediaTrackerTelegramBot;
using MediaTrackerTelegramBot.DB;
using MediaTrackerTelegramBot.Infrastructure;
using MediaTrackerTelegramBot.Infrastructure.Capture;
using MediaTrackerTelegramBot.Infrastructure.Liveness;
using MediaTrackerTelegramBot.Infrastructure.Telemetry;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Telegram.Bot;
using Refit;
using MediaTrackerTelegramBot.Messaging.Updates;

// load environment and configuration
var environmentName = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");

HostApplicationBuilderSettings builderSettings = new()
{
	Args = args,
	Configuration = new ConfigurationManager(),
	ContentRootPath = Directory.GetCurrentDirectory(),
};

builderSettings.Configuration.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
builderSettings.Configuration.AddJsonFile($"appsettings.{environmentName}.json", optional: true, reloadOnChange: true);
builderSettings.Configuration.AddEnvironmentVariables();

var builder = Host.CreateApplicationBuilder(builderSettings);
var settings = builder.Configuration.Get<Configuration>();
if (settings is null)
{
	throw new Exception("Configuration is null");
}

// add services
var serviceCollection = builder.Services;

var coreApiBuilder = serviceCollection
	.AddRefitGeneratedClient<ICoreApi>()
	.ConfigureHttpClient(c => c.BaseAddress = new Uri(settings.CoreApi.BaseUrl));

if (settings.Telegram.UserIdWhitelist is not { Length: > 0 })
{
	throw new Exception("Telegram:UserIdWhitelist is empty — the bot would answer nobody");
}

serviceCollection.AddSingleton(new UserWhitelist(settings.Telegram.UserIdWhitelist));

var bot = new TelegramBotClient(settings.Telegram.AccessToken);
bot.AddPollingHeartbeat();
serviceCollection.AddSingleton(bot);

serviceCollection.AddHostedService<TelegramWorker>();

serviceCollection.AddAiModule(builder.Configuration.GetSection(AiModuleOptions.SectionName));

// messaging and features
serviceCollection.AddBot();

serviceCollection.AddTelemetry(builder.Configuration);

// records real sessions as replayable fixtures; no-op unless Capture:Enabled
serviceCollection.AddCapture(builder.Configuration, coreApiBuilder);

// db
serviceCollection.AddDbContext<BotContext>(options =>
{
	options.UseNpgsql(settings.ConnectionStrings.BotContext, b => b.MigrationsAssembly("MediaTrackerTelegramBot.DB"));
});

// start
using var host = builder.Build();
DatabaseMigration.ApplyDatabaseMigrations(host.Services);
await host.RunAsync();
