using System.Text.Json.Serialization;
using MediaTrackerCore.DB;
using MediaTrackerCore.Features.StatusFeature;
using MediaTrackerCore.Features.DevToolsFeature;
using MediaTrackerCore.Features.DuplicateDetection;
using MediaTrackerCore.Features.ExternalIdFeature;
using MediaTrackerCore.Features.MergeFeature;
using MediaTrackerCore.Features.NotificationFeature;
using MediaTrackerCore.Features.TitleFeature;
using MediaTrackerCore.Features.TitleSourceFeature;
using MediaTrackerCore.Infrastructure;
using MediaTrackerCore.Infrastructure.BackgroundJobs;
using MediaTrackerCore.Infrastructure.Telemetry;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.AddTelemetry();

var settings = builder.Configuration.Get<Configuration>();
if (settings is null)
{
	throw new Exception("Configuration is null");
}

builder.Services.AddDbContext<CoreContext>(options =>
{
	options.UseNpgsql(settings.ConnectionStrings.CoreContext, b => b.MigrationsAssembly("MediaTrackerCore.DB"));
});
builder.Services.AddHealthChecks().AddNpgSql(settings.ConnectionStrings.CoreContext);

builder.Services.ConfigureHttpJsonOptions(opts =>
{
	opts.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
	// a request can only leave out what its contract marks nullable or defaulted; anything else is a 400
	opts.SerializerOptions.RespectNullableAnnotations = true;
	opts.SerializerOptions.RespectRequiredConstructorParameters = true;
});

builder.Services.AddTitleServices();
builder.Services.AddTitleSourceServices();
builder.Services.AddMergeServices();

builder.Services.AddBackgroundJobs(builder.Configuration.GetSection(BackgroundJobOptions.SectionName));
builder.Services.AddExternalIds(builder.Configuration.GetSection(ExternalIdOptions.SectionName));
builder.Services.AddDuplicateDetection();

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

DatabaseMigration.ApplyDatabaseMigrations(app.Services);

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
	// available at /openapi/v1.json
	app.MapOpenApi();
}

app.UseHttpsRedirection();

app.MapGroup("/titles").WithTags("Titles").MapTitleEndpoints();
app.MapGroup("/titles").WithTags("Merge").MapMergeEndpoints();
app.MapGroup("/anilist").WithTags("AniList").MapAniListSearchEndpoints();

app.MapGroup("/titles/{titleId:guid}/sources").WithTags("TitleSources").MapTitleSourceListEndpoints();
app.MapGroup("/title-sources").WithTags("TitleSources").MapTitleSourceItemEndpoints();

app.MapGroup("/duplicates").WithTags("Duplicates").MapDuplicateEndpoints();
app.MapGroup("/notifications").WithTags("Notifications").MapNotificationEndpoints();

app.MapGroup("/status").WithTags("Status").MapStatusEndpoints();
app.MapGroup("/dev").WithTags("DevTools").MapDevToolsEndpoints();

app.MapHealthChecks("/health");

app.Run();
public partial class Program;
