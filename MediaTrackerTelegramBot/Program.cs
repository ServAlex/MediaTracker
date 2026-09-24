using MediaTracker.Ai;
using MediaTrackerContracts;
using MediaTrackerTelegramBot.DB;
using MediaTrackerTelegramBot.Features.TelegramWorker;
using MediaTrackerTelegramBot.Infrastructure;
using MediaTrackerTelegramBot.Infrastructure.Capture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Telegram.Bot;
using Refit;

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

var bot = new TelegramBotClient(settings.Telegram.AccessToken);
serviceCollection.AddSingleton(bot);

serviceCollection.AddHostedService<TelegramWorker>();

serviceCollection.AddAiModule(builder.Configuration.GetSection(AiModuleOptions.SectionName));

// add features
serviceCollection.AddTelegramWorkerFeature();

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
