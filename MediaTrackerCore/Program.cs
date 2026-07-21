using MediaTrackerCore.DB;
using MediaTrackerCore.Infrastructure;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi

var settings = builder.Configuration.Get<Configuration>();
if (settings is null)
{
	throw new Exception("Configuration is null");
}

builder.Services.AddDbContext<CoreContext>(options =>
{
	options.UseNpgsql(settings.ConnectionStrings.CoreContext, b => b.MigrationsAssembly("MediaTrackerCore.DB"));
});

builder.Services.AddOpenApi();

var app = builder.Build();

DatabaseMigration.ApplyDatabaseMigrations(app.Services);

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
	app.MapOpenApi();
}


app.UseHttpsRedirection();










var summaries = new[]
{
	"Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
};

app.MapGet("/weatherforecast", () =>
	{
		var forecast = Enumerable.Range(1, 5).Select(index =>
				new WeatherForecast
				(
					DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
					Random.Shared.Next(-20, 55),
					summaries[Random.Shared.Next(summaries.Length)]
				))
			.ToArray();
		return forecast;
	})
	.WithName("GetWeatherForecast");

app.Run();

record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
	public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}