using MediaTrackerTelegramBot.DB;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MediaTrackerTelegramBot.Infrastructure;

public static class DatabaseMigration
{
	public static void ApplyDatabaseMigrations(IServiceProvider services)
	{
		for (var i = 0; i < 3; i++)
		{
			try
			{
				Console.WriteLine("Applying database migrations...");
				using var scope = services.CreateScope();
				var db = scope.ServiceProvider.GetRequiredService<BotContext>();
				db.Database.Migrate();
				Console.WriteLine("Database migrations applied:");
				var list = db.Database.GetAppliedMigrations();
				foreach (var item in list)
				{
					Console.WriteLine(item);
				}
				break;
			}
			catch (Exception ex)
			{
				Console.WriteLine($"Error migrating database: {ex.Message}");
				Console.WriteLine("Retrying...");
				Thread.Sleep(300);
			}
		}
	}
}