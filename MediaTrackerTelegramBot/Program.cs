using MediaTrackerTelegramBot.Features.TelegramWorker;
using MediaTrackerTelegramBot.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Telegram.Bot;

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

var bot = new TelegramBotClient(settings.Telegram.AccessToken);
serviceCollection.AddSingleton(bot);

serviceCollection.AddHostedService<TelegramWorker>();

// add features
serviceCollection.AddTelegramWorkerFeature();

// start
using var host = builder.Build();
await host.RunAsync();
