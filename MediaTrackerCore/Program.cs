using System.Text.Json.Serialization;
using FastEndpoints;
using FastEndpoints.OpenApi;
using MediaTrackerCore.DB;
using MediaTrackerCore.Features.DuplicateDetection;
using MediaTrackerCore.Features.ExternalIdFeature;
using MediaTrackerCore.Features.MergeFeature;
using MediaTrackerCore.Features.TitleFeature;
using MediaTrackerCore.Features.TitleSourceFeature;
using MediaTrackerCore.Infrastructure;
using MediaTrackerCore.Infrastructure.BackgroundJobs;
using MediaTrackerCore.Infrastructure.Telemetry;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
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

// FastEndpoints reads request bodies with these options, and typed results write with them
builder.Services.ConfigureHttpJsonOptions(opts =>
{
	opts.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
	// a request can only leave out what its contract marks nullable or defaulted; anything else is a 400
	opts.SerializerOptions.RespectNullableAnnotations = true;
	opts.SerializerOptions.RespectRequiredConstructorParameters = true;
});

builder.Services.AddFastEndpoints();

builder.Services.AddTitleServices();
builder.Services.AddTitleSourceServices();
builder.Services.AddMergeServices();

builder.Services.AddBackgroundJobs(builder.Configuration.GetSection(BackgroundJobOptions.SectionName));
builder.Services.AddExternalIds(builder.Configuration.GetSection(ExternalIdOptions.SectionName));
builder.Services.AddDuplicateDetection();

// tags come from each feature's group, not from the path
builder.Services.OpenApiDocument(o => o.AutoTagPathSegmentIndex = 0);

var app = builder.Build();

DatabaseMigration.ApplyDatabaseMigrations(app.Services);

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
	// available at /openapi/v1.json
	app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseFastEndpoints(c =>
{
	// Core has no authentication, and FastEndpoints otherwise requires it on every endpoint
	c.Endpoints.Configurator = ep => ep.AllowAnonymous();
	c.Errors.UseProblemDetails();
});

app.MapHealthChecks("/health");
// Liveness: the process answers, whatever the state of its database.
app.MapHealthChecks("/alive", new HealthCheckOptions { Predicate = _ => false });

app.Run();
public partial class Program;
