using MediaTrackerCore.DB;
using Microsoft.EntityFrameworkCore;

namespace MediaTrackerCore.Infrastructure;

public static class DatabaseMigration
{
	private const int Attempts = 3;

	/// <summary>
	/// Applies pending migrations, retrying briefly. The last failure is thrown: Core started on an
	/// old schema would pass its health check and fail on every request that reaches the change.
	/// </summary>
	public static void ApplyDatabaseMigrations(IServiceProvider services)
	{
		for (var attempt = 1; ; attempt++)
		{
			try
			{
				Console.WriteLine("Applying database migrations...");
				using var scope = services.CreateScope();
				var db = scope.ServiceProvider.GetRequiredService<CoreContext>();
				db.Database.Migrate();
				Console.WriteLine("Database migrations applied:");
				foreach (var item in db.Database.GetAppliedMigrations())
					Console.WriteLine(item);
				return;
			}
			catch (Exception ex) when (attempt < Attempts)
			{
				Console.WriteLine($"Error migrating database: {ex.Message}");
				Console.WriteLine("Retrying...");
				Thread.Sleep(300);
			}
		}
	}
}
